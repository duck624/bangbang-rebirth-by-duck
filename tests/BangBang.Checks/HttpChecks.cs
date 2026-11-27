using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using BangBang.Contracts;

static class HttpChecks
{
    public static async Task Run(string baseUrl, Action<bool, string> check, string? projectRoot = null, string? isolatedDataRoot = null)
    {
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer() };
        using var guestHandler = new HttpClientHandler { CookieContainer = new CookieContainer() };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };
        using var guest = new HttpClient(guestHandler) { BaseAddress = new Uri(baseUrl) };
        string username = "check_" + Guid.NewGuid().ToString("N")[..10], guestname = username + "g";
        var credentials = new LoginRequest(username, "Test-only-password-419");
        check((await http.GetAsync("/health")).StatusCode == HttpStatusCode.OK, "HTTP health served by C#");
        var page = await http.GetAsync("/");
        check(page.IsSuccessStatusCode && (await page.Content.ReadAsStringAsync()).Contains("<title>Bang Bang Rebirth</title>", StringComparison.Ordinal), "original JavaScript page served by default");
        var script = await http.GetAsync("/html5/app.js");
        check(script.IsSuccessStatusCode && script.Headers.Contains("X-Content-Type-Options"), "static client and security headers served");
        var uiScript = await http.GetStringAsync("/html5/csharp_connection.js");
        check(uiScript.Contains("/api/auth/login", StringComparison.Ordinal) && !uiScript.Contains("new WebSocket", StringComparison.Ordinal), "original UI uses C# account adapter without Python bridge");
        check(page.Headers.GetValues("Content-Security-Policy").Single().Contains("sha256-", StringComparison.Ordinal), "original inline importmap has an exact CSP hash");
        check((await http.GetAsync("/dev-lab/")).IsSuccessStatusCode, "diagnostic lab retained under explicit URL");
        check((await http.GetAsync("/rez/server.cub")).StatusCode == HttpStatusCode.NotFound && (await http.GetAsync("/data/bangbang-csharp.sqlite3")).StatusCode == HttpStatusCode.NotFound, "source server config and account DB not served");
        var tanks = await http.GetFromJsonAsync<List<BangBang.Domain.TankDefinition>>("/api/catalog");
        string? icon = tanks!.First(t => t.Icon is not null).Icon;
        check((await http.GetAsync(icon)).IsSuccessStatusCode, "copied source image served independently");
        check((await http.GetAsync("/api/profile")).StatusCode == HttpStatusCode.Unauthorized, "HTTP profile requires auth");
        using (var authCfg = await http.GetFromJsonAsync<JsonDocument>("/api/auth/config"))
        {
            var props = authCfg!.RootElement.EnumerateObject().ToList();
            check(props.Count == 1 && props[0].Name == "allowRegistration" && props[0].Value.GetBoolean(),
                "HTTP /api/auth/config exposes only whitelisted allowRegistration field");
        }
        check((await http.PostAsJsonAsync("/api/auth/register", credentials)).IsSuccessStatusCode, "HTTP register");
        check((await http.PostAsJsonAsync("/api/auth/login", credentials)).IsSuccessStatusCode, "HTTP login sets session cookie");
        check((await guest.PostAsJsonAsync("/api/auth/register", credentials with { Username = guestname })).IsSuccessStatusCode, "HTTP register guest");
        check((await guest.PostAsJsonAsync("/api/auth/login", credentials with { Username = guestname })).IsSuccessStatusCode, "HTTP guest login");
        check((await http.PutAsJsonAsync("/api/profile/selection", new SelectionRequest(10000064))).IsSuccessStatusCode, "HTTP selection saved");
        var profile = (await http.GetFromJsonAsync<PlayerProfile>("/api/profile"))!;
        var guestProfile = (await guest.GetFromJsonAsync<PlayerProfile>("/api/profile"))!;
        check(profile.SelectedTankId == 10000064, "HTTP selection roundtrip");
        check(profile.AccountId > 0 && guestProfile.AccountId > 0 && profile.AccountId != guestProfile.AccountId, "C# UI identity is persisted and unique per account");
        var game = (await http.GetFromJsonAsync<BangBang.Application.PlayerProfileSnapshot>("/api/game/profile"))!;
        check(game.State.Tanks.Count == 91 && game.State.HelperStarterReceived && game.State.Bag(5).Count == 1, "HTTP authoritative profile includes source helper starter and persisted roster");
        using (var w = new NativeWriter())
        {
            w.U32(543); var command = new ProfileCommand(game.State.Revision, "http-flags", 79, Convert.ToBase64String(w.Bytes()));
            var first = await http.PostAsJsonAsync("/api/game/commands", command); first.EnsureSuccessStatusCode();
            var acknowledged = (await first.Content.ReadFromJsonAsync<BangBang.Application.ProfileCommandResult>())!;
            check(acknowledged.Profile.State.SettingFlag == 543 && acknowledged.Notifications.Single().MessageId == 1036, "HTTP native mutation acknowledged after persistence");
            var repeated = await http.PostAsJsonAsync("/api/game/commands", command);
            check((await repeated.Content.ReadFromJsonAsync<BangBang.Application.ProfileCommandResult>())!.Replayed, "HTTP duplicate operation has no second mutation");
            check((await http.PostAsJsonAsync("/api/game/commands", command with { OperationId = "stale-http-flags" })).StatusCode == HttpStatusCode.Conflict,
                "HTTP stale profile writes return conflict instead of overwriting");
            using var own = await http.GetFromJsonAsync<System.Text.Json.JsonDocument>("/api/game/operations/http-flags");
            using var other = await guest.GetFromJsonAsync<System.Text.Json.JsonDocument>("/api/game/operations/http-flags");
            check(own!.RootElement.GetProperty("committed").GetBoolean() && !other!.RootElement.GetProperty("committed").GetBoolean(), "HTTP lost-ack lookup scoped to authenticated owner");
        }
        var shopCatalog = await http.GetFromJsonAsync<System.Text.Json.Nodes.JsonObject>("/api/game/shop/catalog");
        string display = shopCatalog!.ToJsonString();
        check(((System.Text.Json.Nodes.JsonArray)shopCatalog["offers"]!).Count == 207 && !display.Any(c => c is >= '\u3400' and <= '\u9fff'), "HTTP source shop exposes 207 offers with Vietnamese display text");
        if (projectRoot is not null && isolatedDataRoot is not null)
        {
            string dataPath = Path.GetFullPath(isolatedDataRoot);
            string allowedPrefix = Path.Combine(Path.GetFullPath(projectRoot), ".run", "smoke-");
            if (!dataPath.StartsWith(allowedPrefix, StringComparison.OrdinalIgnoreCase) || Path.GetFileName(dataPath) != "data")
                throw new InvalidOperationException("HTTP grant fixture must use the isolated smoke data directory.");
            var content = new BangBang.Infrastructure.FileCatalog(Path.Combine(projectRoot, "content", "catalog.json"));
            var tables=new BangBang.Infrastructure.SourceTables(Path.Combine(projectRoot,"content","templates"));
            string? pg=Environment.GetEnvironmentVariable("BANGBANG_POSTGRES_CONNECTION");
            using var pgSource=pg is null?null:Npgsql.NpgsqlDataSource.Create(pg);
            if(pgSource is not null&&!new Npgsql.NpgsqlConnectionStringBuilder(pg!).Database!.StartsWith("bb_test_",StringComparison.Ordinal))
                throw new InvalidOperationException("PostgreSQL HTTP grants require disposable bb_test_ database.");
            BangBang.Infrastructure.TransactionalPlayerProfiles profiles=pgSource is null
                ? new BangBang.Infrastructure.SqlitePlayerProfiles(Path.Combine(dataPath,"bangbang-csharp.sqlite3"),content,tables)
                : new BangBang.Infrastructure.PostgresPlayerProfiles(pgSource,content,tables);
            profiles.GrantTestCurrency(username, "http-shop-fixture", 0, 10000, 10000);
            using var getLatest = await http.GetFromJsonAsync<System.Text.Json.JsonDocument>("/api/game/profile");
            long revision = getLatest!.RootElement.GetProperty("state").GetProperty("revision").GetInt64();
            var intent = new System.Text.Json.Nodes.JsonObject { ["kind"] = "buy", ["goods_id"] = 998005119, ["payment"] = "primary", ["quantity"] = 2 };
            async Task<System.Text.Json.Nodes.JsonObject> Shop(string action, System.Text.Json.Nodes.JsonNode? proof = null)
            {
                var request = new System.Text.Json.Nodes.JsonObject { ["v"] = 1, ["request_id"] = Guid.NewGuid().ToString("N"), ["operation_id"] = "http-shop-purchase", ["action"] = action };
                if (action != "status") request["intent"] = intent.DeepClone(); if (proof is not null) request["proof"] = proof.DeepClone();
                using var w = new NativeWriter(); w.String(request.ToJsonString());
                var result = await http.PostAsJsonAsync("/api/game/commands", new ProfileCommand(revision, Guid.NewGuid().ToString("N"), 60008, Convert.ToBase64String(w.Bytes())));
                result.EnsureSuccessStatusCode(); var reply = (await result.Content.ReadFromJsonAsync<BangBang.Application.ProfileCommandResult>())!;
                revision = reply.Profile.State.Revision; var notice = reply.Notifications.Single(n => n.MessageId == 60009);
                var reader = new NativeReader(Convert.FromBase64String(notice.Payload)); return (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(reader.String(60000))!;
            }
            var preview = await Shop("preview"); var bought = await Shop("apply", preview["proof"]); var status = await Shop("status");
            var owned = profiles.Get(username);
            check(bought["status"]!.GetValue<string>() == "committed" && owned.State.Currency[2] == 9800 && owned.State.Bag(3).Any(i => i.TemplateId == 3000148 && i.Count == 2),
                "HTTP source shop signs preview and commits exact debit/items");
            check(status["receipt"]!["operation_id"]!.GetValue<string>() == "http-shop-purchase", "HTTP shop status recovers native-format receipt");
        }
        using (var bad = new HttpRequestMessage(HttpMethod.Post, "/api/rooms") { Content = JsonContent.Create(new CreateRoomRequest(10000077)) })
        {
            bad.Headers.Add("Origin", "https://untrusted.invalid");
            check((await http.SendAsync(bad)).StatusCode == HttpStatusCode.Forbidden, "cross-origin room mutation rejected");
        }
        check((await http.PostAsJsonAsync("/api/rooms", new CreateRoomRequest(10000075))).StatusCode == HttpStatusCode.BadRequest, "HTTP lab rejects tanks outside its explicit training roster");
        var response = await http.PostAsJsonAsync("/api/rooms", new CreateRoomRequest(10000077)); response.EnsureSuccessStatusCode();
        var room = (await response.Content.ReadFromJsonAsync<RoomView>())!;
        check((await guest.GetAsync("/api/rooms/" + room.Id)).StatusCode == HttpStatusCode.Forbidden, "HTTP outsider room read denied");
        check((await guest.PostAsJsonAsync($"/api/rooms/{room.Id}/join", new JoinRoomRequest(10000064))).IsSuccessStatusCode, "HTTP friend joins room");
        check((await guest.PostAsync($"/api/rooms/{room.Id}/start", null)).StatusCode == HttpStatusCode.Forbidden, "HTTP guest start denied");
        check((await http.PostAsync($"/api/rooms/{room.Id}/start", null)).IsSuccessStatusCode, "HTTP host starts match");
        using var ws = new ClientWebSocket(); ws.Options.Cookies = handler.CookieContainer;
        var wsUrl = new UriBuilder(baseUrl) { Scheme = "ws", Path = $"/ws/rooms/{room.Id}" }.Uri;
        await ws.ConnectAsync(wsUrl, CancellationToken.None);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        using var senderStop = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var sender = Task.Run(async () =>
        {
            long seq = 0; using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(40));
            try
            {
                while (await timer.WaitForNextTickAsync(senderStop.Token))
                {
                    var input = new InputMessage(++seq, 0, 0, true, 470, 340);
                    await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(input, JsonSerializerOptions.Web), WebSocketMessageType.Text, true, senderStop.Token);
                }
            }
            catch (OperationCanceledException) when (senderStop.IsCancellationRequested) { }
        });
        bool finished = false, damaged = false, monotonic = true; long tick = 0; int maxActors = 0;
        try
        {
            byte[] buffer = new byte[64 * 1024];
            while (!finished)
            {
                int size = 0; ValueWebSocketReceiveResult part;
                do
                {
                    part = await ws.ReceiveAsync(buffer.AsMemory(size), timeout.Token);
                    if (part.MessageType == WebSocketMessageType.Close) throw new Exception("Socket closed before result.");
                    size += part.Count;
                } while (!part.EndOfMessage);
                var snapshot = JsonSerializer.Deserialize<MatchView>(buffer.AsSpan(0, size), JsonSerializerOptions.Web)!;
                monotonic &= snapshot.Tick >= tick; tick = snapshot.Tick;
                maxActors = Math.Max(maxActors, snapshot.Actors.Count);
                damaged |= snapshot.Actors.Any(a => a.Bot && a.Hp < a.MaxHp);
                finished = snapshot.Phase == "finished";
            }
        }
        finally { await senderStop.CancelAsync(); await sender; }
        check(monotonic, "WebSocket snapshot tick monotonic");
        check(maxActors == 3 && damaged && finished, "real two-member room finishes C# baseline combat");
        check((await http.PostAsync($"/api/rooms/{room.Id}/rematch", null)).IsSuccessStatusCode, "rematch returns to waiting room");
        check((await http.PostAsync($"/api/rooms/{room.Id}/start", null)).IsSuccessStatusCode, "second match starts without restarting server");
        check((await http.PostAsync($"/api/rooms/{room.Id}/leave", null)).IsSuccessStatusCode, "host can close room");
        check((await guest.GetAsync($"/api/rooms/{room.Id}")).StatusCode == HttpStatusCode.NotFound, "closed room removed for guest");
        check((await http.PostAsync("/api/auth/logout", null)).IsSuccessStatusCode, "HTTP logout");
        check((await http.GetAsync("/api/profile")).StatusCode == HttpStatusCode.Unauthorized, "logged-out cookie cannot access profile");
    }
}
