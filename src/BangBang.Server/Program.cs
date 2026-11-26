using System.Security.Claims;
using System.Threading.RateLimiting;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;
using BangBang.Server;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
string? configuredRoot = builder.Configuration["BangBang:ProjectRoot"];
var candidate = new DirectoryInfo(AppContext.BaseDirectory);
while (candidate is not null && !File.Exists(Path.Combine(candidate.FullName, "BangBang.sln")) &&
    !File.Exists(Path.Combine(candidate.FullName, "content", "catalog.json"))) candidate = candidate.Parent;
string root = Path.GetFullPath(configuredRoot ?? candidate?.FullName ?? throw new InvalidOperationException("Set BangBang:ProjectRoot to the project directory."));
string content = Path.GetFullPath(builder.Configuration["BangBang:ContentRoot"] ?? Path.Combine(root, "content"));
string data = Path.GetFullPath(builder.Configuration["BangBang:DataRoot"] ?? Path.Combine(root, "data"));
Directory.CreateDirectory(data);
builder.Configuration.AddJsonFile(Path.Combine(data, "postgres-local", "database.local.json"), optional: true, reloadOnChange: false)
    .AddEnvironmentVariables().AddCommandLine(args);
string storageProvider = builder.Configuration["BangBang:Storage:Provider"] ?? "Sqlite";
bool postgres = storageProvider.Equals("Postgres", StringComparison.OrdinalIgnoreCase);
if (!postgres && !storageProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("BangBang:Storage:Provider phải là Sqlite hoặc Postgres.");
if (postgres)
{
    string connection = builder.Configuration.GetConnectionString("BangBangDatabase")
        ?? throw new InvalidOperationException("Thiếu ConnectionStrings:BangBangDatabase cho PostgreSQL.");
    builder.Services.AddSingleton(_ => Npgsql.NpgsqlDataSource.Create(connection));
}
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://127.0.0.1:5091");
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32768);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(data, "keys"))).SetApplicationName("BangBang.CSharp.M1");
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "bb_cs_session"; options.Cookie.HttpOnly = true; options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("write", context => RateLimitPartition.GetFixedWindowLimiter(context.User.Identity?.Name ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddSingleton<IContentRepository>(_ => new FileCatalog(Path.Combine(content, "catalog.json")));
builder.Services.AddSingleton<IPasswordService, PasswordService>();
if (postgres) builder.Services.AddSingleton<IAccountRepository, PostgresAccounts>();
else
{
    builder.Services.AddSingleton<SqliteAccounts>(_ => new(Path.Combine(data, "bangbang-csharp.sqlite3")));
    builder.Services.AddSingleton<IAccountRepository>(sp => sp.GetRequiredService<SqliteAccounts>());
}
builder.Services.AddSingleton<AccountService>(); builder.Services.AddSingleton<RoomRegistry>();
if (postgres) builder.Services.AddSingleton<IBalanceOverrideStore, PostgresBalanceOverrideStore>();
else
{
    builder.Services.AddSingleton<SqliteBalanceOverrideStore>(_ => new(Path.Combine(data, "bangbang-csharp.sqlite3")));
    builder.Services.AddSingleton<IBalanceOverrideStore>(sp => sp.GetRequiredService<SqliteBalanceOverrideStore>());
}
builder.Services.AddSingleton<SourceTables>(sp => new SourceTables(Path.Combine(content, "templates"), sp.GetRequiredService<IBalanceOverrideStore>()));
builder.Services.AddSingleton<ISourceTables>(sp => sp.GetRequiredService<SourceTables>());
builder.Services.AddSingleton<IPresentationCatalog>(_ => new PresentationCatalog(Path.Combine(root, "client", "www", "html5"), Path.Combine(content, "skin-effects.json")));
builder.Services.AddSingleton<CrystalRules>();
builder.Services.AddSingleton<HelperRules>();
builder.Services.AddSingleton<IShopCatalog>(_ => new SourceShopCatalog(Path.Combine(root, "client", "reference", "normal-shop-source.json"),
    new SourceTables(Path.Combine(content, "templates")), Path.Combine(root, "client", "www", "html5", "m81331_locale_catalog.json")));
builder.Services.AddSingleton<ShopRules>();
builder.Services.AddSingleton<ShopTransactions>();
if (postgres) builder.Services.AddSingleton<IPlayerProfiles, PostgresPlayerProfiles>();
else
{
    builder.Services.AddSingleton<SqlitePlayerProfiles>(sp => new SqlitePlayerProfiles(Path.Combine(data, "bangbang-csharp.sqlite3"),
        sp.GetRequiredService<IContentRepository>(), sp.GetRequiredService<ISourceTables>()));
    builder.Services.AddSingleton<IPlayerProfiles>(sp => sp.GetRequiredService<SqlitePlayerProfiles>());
}
builder.Services.AddSingleton<PlayerProfileCommands>();
builder.Services.AddSingleton<NativeRooms>();
builder.Services.AddSingleton<SourceCombatData>();
builder.Services.AddSingleton<FrozenBuildRules>();
builder.Services.AddSingleton(new SourceMapInventory(Path.Combine(root,"content","maps","source-map-catalog.json")));
builder.Services.AddSingleton<ISourceMaps>(sp => new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), sp.GetRequiredService<ISourceTables>()));
builder.Services.AddHostedService<NativeBattleWorker>();
builder.Services.AddHostedService<MatchWorker>();
var app = builder.Build();
using var originalClient = new OriginalClientFiles(root);
if (postgres) PostgresDatabase.Initialize(app.Services.GetRequiredService<Npgsql.NpgsqlDataSource>());
else
{
    app.Services.GetRequiredService<SqliteAccounts>().Initialize();
    app.Services.GetRequiredService<SqlitePlayerProfiles>().Initialize();
    app.Services.GetRequiredService<SqliteBalanceOverrideStore>().Initialize();
}
app.Services.GetRequiredService<SourceTables>().Reload();
app.Services.GetRequiredService<SourceCombatData>().Preload();
_ = app.Services.GetRequiredService<IContentRepository>().Catalog; // Fail startup if content was not imported.
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.ContentSecurityPolicy = context.Request.Path.StartsWithSegments("/html5") ? originalClient.ContentSecurityPolicy : "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'";
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/ws") || context.Request.Path == "/html5/ws")
    {
        context.Response.Headers.CacheControl = "no-store";
        string origin = context.Request.Headers.Origin.ToString();
        if (origin.Length > 0 && (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, context.Request.Host.Value, StringComparison.OrdinalIgnoreCase) || uri.Scheme != context.Request.Scheme))
        { context.Response.StatusCode = 403; return; }
    }
    try { await next(context); }
    catch (Exception e) when (e is ArgumentException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException or StaleProfileException or OverflowException or FormatException or System.Text.Json.JsonException)
    {
        if (context.Response.HasStarted) throw;
        context.Response.StatusCode = e switch { UnauthorizedAccessException => 403, KeyNotFoundException => 404, StaleProfileException => 409, _ => 400 };
        await context.Response.WriteAsJsonAsync(new { error = e.Message });
    }
});
app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.UseWebSockets();
originalClient.Use(app);
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(Path.Combine(content, "public")), RequestPath = "/content" });
app.MapGet("/health", () => new { ok = true, game = GameBrand.Name, backend = "ASP.NET Core / C#", storage = postgres ? "Postgres" : "Sqlite", milestone = "M3-native-map101-trial-partial-port", pythonRuntime = false });
app.MapGet("/api/migration", (IContentRepository repo) => new
{
    catalogTanks = repo.Catalog.Tanks.Count,
    trainingTanks = repo.Catalog.Tanks.Where(t => t.TrainingEnabled).Select(t => t.Name),
    pending = repo.Catalog.PendingModules,
    nativeClientCompatible = false,
    originalJavaScriptUi = true,
    uiCapabilities = new[] { "register", "login", "lobby", "persisted-lv6-test-roster", "inventory", "garage-progression", "source-shop-207", "cosmetics", "crystals", "companions", "settings", "retry-receipts", "native-rooms", "native-selection", "map101-two-human-trial" },
    activeSkillsPorted = SourceKitRegistry.Capabilities.Sum(c => c.ActiveSkills),
    nativeBattleKits = SourceKitRegistry.Capabilities,
    battleScope = new { mapIds = NativeBattleSession.MapIds, tankIds = SourceKitRegistry.Capabilities.Select(c => c.TankId), humans = 10, bots = false,
        browserMapCandidates = NativeBattleSession.MapIds.Where(id=>id!=101), backendOnlyMapIds=new[]{101},
        browserPlayable = false, assetBlocker = "Map101 lacks verified battle art/dependency manifest in the original M6 renderer.",
        runtime = "SourceBattleArena", originalCommercialParity = false, allModesVerified = false, pixelQa = false }
});
app.MapGet("/api/maps",(SourceMapInventory inventory,ISourceMaps maps)=>inventory.Entries.Select(e=>new
{
    e.RequestId,e.LayoutId,e.Mode,e.Family,e.RoomType,e.Difficulty,e.Name,e.CityId,e.SourceLimitation,
    geometryImported=maps.Ids.Contains(e.LayoutId),
    backendCandidate=e.Difficulty==0&&NativeBattleSession.MapIds.Contains(e.LayoutId),
    browserVerified=false,
    status=e.LayoutId==101?"backend-test-only":e.Difficulty==0&&NativeBattleSession.MapIds.Contains(e.LayoutId)?"native-regression-in-progress":"pending-controller-acceptance"
}));
app.MapGet("/api/catalog", (IContentRepository repo) => repo.Catalog.Tanks);
app.MapPost("/api/auth/register", async (LoginRequest request, AccountService accounts, CancellationToken ct) =>
    await accounts.RegisterAsync(request.Username, request.Password, ct) ? Results.Ok(new { success = true }) : Results.Conflict(new { error = "Tên tài khoản đã tồn tại." }))
    .RequireRateLimiting("auth");
app.MapPost("/api/auth/login", async (HttpContext ctx, LoginRequest request, AccountService accounts, CancellationToken ct) =>
{
    if (!await accounts.LoginAsync(request.Username, request.Password, ct)) return Results.Unauthorized();
    var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, request.Username), new Claim("game_epoch", Guid.NewGuid().ToString("N"))], CookieAuthenticationDefaults.AuthenticationScheme));
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal); return Results.Ok(new { success = true, username = request.Username });
}).RequireRateLimiting("auth");
app.MapPost("/api/auth/logout", async (HttpContext ctx, NativeRooms rooms) =>
{ rooms.Logout(ctx.User.Identity!.Name!); await ctx.SignOutAsync(); return Results.Ok(new { success = true }); }).RequireAuthorization();
var api = app.MapGroup("/api").RequireAuthorization().RequireRateLimiting("write");
api.MapGet("/game/operations/{id}", (HttpContext ctx, string id, IPlayerProfiles profiles) =>
{
    if (id.Length is < 1 or > 64 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))) return Results.BadRequest();
    string user = ctx.User.Identity!.Name!;
    return Results.Ok(new { committed = profiles.Receipt(user, id) is not null, profile = profiles.Get(user) });
});
api.MapGet("/game/profile", (HttpContext ctx, PlayerProfileCommands commands) => commands.Get(ctx.User.Identity!.Name!));
api.MapPost("/game/commands", (HttpContext ctx, ProfileCommand command, PlayerProfileCommands commands, ShopTransactions shop, RoomRegistry rooms, NativeRooms nativeRooms) =>
{
    string username = ctx.User.Identity!.Name!;
    var presence = rooms.Presence(username);
    bool shopStatus = command.MessageId == 60008 && ShopTransactions.IsStatus(command);
    if (presence.Running && command.MessageId is not (79 or 88) && !shopStatus)
        throw new InvalidOperationException("Hãy về sảnh để thay đổi vật phẩm hoặc mua sắm.");
    if (presence.InRoom && command.MessageId == 60008 && !shopStatus)
        throw new InvalidOperationException("Hãy rời phòng và về sảnh để mua hoặc mở hộp.");
    return nativeRooms.Outside(username, command.MessageId == 60008 && !shopStatus, () =>
        command.MessageId == 60008 ? shop.Execute(username, ctx.User.FindFirstValue("game_epoch") ?? "legacy-session", command)
        : commands.Execute(username, command), harmless: shopStatus || command.MessageId is 79 or 88);
});
api.MapPost("/bots/get", (HttpContext ctx, IPlayerProfiles profiles) => new { success = true, setup = profiles.Get(ctx.User.Identity!.Name!).State.BotSetup });
api.MapPost("/bots/save", (HttpContext ctx, BotSetup setup, IPlayerProfiles profiles, NativeRooms rooms) =>
{
    setup.Validate(); string user = ctx.User.Identity!.Name!;
    return rooms.Outside(user, true, () =>
    {
        var profile = profiles.Get(user);
        string json = System.Text.Json.JsonSerializer.Serialize(setup, CatalogJson.Options);
        string fingerprint = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)));
        var result = profiles.Execute(user, new(profile.State.Revision, "bots-" + Guid.NewGuid().ToString("N"), 65534, ""), fingerprint,
            state => { state.BotSetup = setup; return []; });
        return new { success = true, setup = result.Profile.State.BotSetup };
    });
});
api.MapGet("/game/shop/catalog", (ShopTransactions shop) => shop.PublicCatalog());
api.MapGet("/profile", (HttpContext ctx, AccountService service, CancellationToken ct) => service.ProfileAsync(ctx.User.Identity!.Name!, ct));
api.MapPut("/profile/selection", async (HttpContext ctx, SelectionRequest request, AccountService service, CancellationToken ct) =>
{ await service.SelectAsync(ctx.User.Identity!.Name!, request.TankId, ct); return Results.NoContent(); });
api.MapPost("/rooms", (HttpContext ctx, CreateRoomRequest request, RoomRegistry rooms) => rooms.Create(ctx.User.Identity!.Name!, request.TankId));
api.MapPost("/rooms/{id}/join", (HttpContext ctx, string id, JoinRoomRequest request, RoomRegistry rooms) => rooms.Join(id, ctx.User.Identity!.Name!, request.TankId));
api.MapGet("/rooms/{id}", (HttpContext ctx, string id, RoomRegistry rooms) => rooms.Get(id, ctx.User.Identity!.Name!));
api.MapPost("/rooms/{id}/start", (HttpContext ctx, string id, RoomRegistry rooms) => rooms.Start(id, ctx.User.Identity!.Name!));
api.MapPost("/rooms/{id}/rematch", (HttpContext ctx, string id, RoomRegistry rooms) => rooms.Rematch(id, ctx.User.Identity!.Name!));
api.MapPost("/rooms/{id}/leave", (HttpContext ctx, string id, RoomRegistry rooms) => { rooms.Leave(id, ctx.User.Identity!.Name!); return Results.NoContent(); });
AdminBalanceEndpoints.Map(app);
app.MapGet("/ws/rooms/{id}", MatchSocket.Handle).RequireAuthorization();
app.MapGet("/html5/ws", NativeGameSocket.Handle).RequireAuthorization();
app.Run();
