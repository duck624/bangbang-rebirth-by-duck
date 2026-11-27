using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BetaOpsChecks
{
    private sealed class MutableMemoryProfiles(Dictionary<string, PlayerProfileSnapshot> rows) : IPlayerProfiles
    {
        public Func<string, PlayerProfileSnapshot>? OnGet { get; set; }
        public PlayerProfileSnapshot Get(string username) => OnGet is not null ? OnGet(username) : rows[username];
        public void Set(string username, PlayerProfileSnapshot snapshot) => rows[username] = snapshot;
        public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(string username, ProfileCommand request, string fingerprint,
            Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) =>
            throw new InvalidOperationException("No profile write expected in BetaOpsChecks.");
    }

    public static void Run(string root, Action<bool, string> check)
    {
        BetaTwoMatchCapacityChecks.Run(root, check);

        static bool Throws<T>(Action action) where T : Exception
        {
            try { action(); return false; }
            catch (T) { return true; }
        }

        // Validation checks
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { MaxActiveMatches = 0 }.Validate()),
            "beta ops: rejects MaxActiveMatches < 1");
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { MaxHumansPerRoom = 11 }.Validate()),
            "beta ops: rejects MaxHumansPerRoom > 10");
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { PostMatchRetentionSeconds = 1 }.Validate()),
            "beta ops: rejects PostMatchRetentionSeconds < 5");

        var catalog = new FileCatalog(Path.Combine(root, "content", "catalog.json"));
        var tables = new SourceTables(Path.Combine(root, "content", "templates"));
        var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);

        OwnedTank MakeTank(int tankId, string tag) => new()
        {
            Uuid = $"beta-{tag}-{tankId}",
            TankId = tankId,
            Level = 6,
            ExternalId = SourceKitRegistry.NormalizeDefaultExternalId(
                tankId, SourceRules.Require(tables, "TankUpTemplate_table", ("nTankId", tankId), ("nLevel", 6)).Int("nExternal"))
        };

        PlayerProfileSnapshot MakeProfile(long id, string user, long revision = 1, int selectedTankId = 10000077)
        {
            var zoro = MakeTank(10000077, user);
            var ichigo = MakeTank(10000064, user);
            var st = new PlayerState
            {
                Revision = revision,
                Name = user,
                SelectedTankId = selectedTankId,
                Tanks = [zoro, ichigo],
                BotSetup = new BotSetup { Mode = "pk_robo", Allies = [], Enemies = [6] }
            };
            st.Bag(10);
            return new(id, user, st);
        }

        var profileDict = new Dictionary<string, PlayerProfileSnapshot>
        {
            ["beta1"] = MakeProfile(70001, "beta1", revision: 1, selectedTankId: 10000077),
            ["beta2"] = MakeProfile(70002, "beta2", revision: 1, selectedTankId: 10000077),
            ["beta3"] = MakeProfile(70003, "beta3", revision: 1, selectedTankId: 10000077),
        };
        var profiles = new MutableMemoryProfiles(profileDict);

        var beta = new BetaRuntimeOptions
        {
            MaxActiveMatches = 1,
            MaxWaitingRooms = 1,
            MaxConnectedPlayers = 2,
            MaxHumansPerRoom = 2,
            PostMatchRetentionSeconds = 5,
            MaintenanceDrainTimeoutSeconds = 60
        };
        beta.Validate();
        var maintenance = new MaintenanceState();
        var metrics = new RuntimeMetrics();
        var rooms = new NativeRooms(profiles, catalog, tables, maps, data, builds, visuals: null, beta: beta, maintenance: maintenance, metrics: metrics);

        static SixcubeFrame CreateRoomFrame(string name)
        {
            using var w = new NativeWriter();
            return new(600, w.U8(3).U8(2).U32(0).U32(0).String(name).U32(0).Bytes());
        }
        static SixcubeFrame BeginFrame()
        {
            using var w = new NativeWriter();
            return new(610, w.U8(2).Bytes());
        }
        static SixcubeFrame LockFrame(int scene)
        {
            using var w = new NativeWriter();
            return new(614, w.U32(scene).Bytes());
        }
        static SixcubeFrame LoadedFrame(int scene, long account, int loaded)
        {
            using var w = new NativeWriter();
            return new(605, w.U32(scene).U32(account).U32(0).U32(loaded).Bytes());
        }
        static SixcubeFrame EnterBattleFrame(int scene)
        {
            using var w = new NativeWriter();
            return new(552, w.U32(scene).Bytes());
        }
        static SixcubeFrame[] Drain(NativePeer peer)
        {
            var list = new List<SixcubeFrame>();
            while (peer.Output.Reader.TryRead(out var f)) list.Add(f);
            return list.ToArray();
        }
        static bool HasError(SixcubeFrame[] frames, string contains) =>
            frames.Any(f => f.MessageId == 1501 && System.Text.Encoding.UTF8.GetString(f.Payload).Contains(contains, StringComparison.Ordinal));
        static int ExtractRoomId(SixcubeFrame[] frames)
        {
            var f = frames.Last(x => x.MessageId == 60007);
            var r = new NativeReader(f.Payload);
            using var doc = System.Text.Json.JsonDocument.Parse(r.String(65535));
            return int.Parse(doc.RootElement.GetProperty("room").GetProperty("code").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        }

        long now = 10_000;
        var p1 = rooms.Connect("beta1", now);
        var p2 = rooms.Connect("beta2", now);
        _ = Drain(p1); _ = Drain(p2);

        // [P1 #1] Stale snapshot in Outside(harmless: true) CANNOT downgrade newer RAM revision!
        var staleRev1 = MakeProfile(70001, "beta1", revision: 1, selectedTankId: 10000077);
        var newerRev2 = MakeProfile(70001, "beta1", revision: 2, selectedTankId: 10000064);
        profiles.Set("beta1", newerRev2);
        rooms.Outside("beta1", shopMutation: false, () => 1, harmless: false); // peer.Profile is now rev 2 (Ichigo)
        check(p1.Profile.State.Revision == 2 && p1.Profile.State.SelectedTankId == 10000064,
            "beta ops [P1-1]: mutating Outside advances RAM profile to rev 2");
        profiles.OnGet = u => u == "beta1" ? staleRev1 : profileDict[u];
        rooms.Outside("beta1", shopMutation: false, () => 2, harmless: true); // simulates stale read returning rev 1
        profiles.OnGet = null;
        check(p1.Profile.State.Revision == 2 && p1.Profile.State.SelectedTankId == 10000064,
            "beta ops [P1-1]: stale harmless Outside read never overwrites newer rev 2 profile in RAM");

        // MaxConnectedPlayers = 2 blocks 3rd unconnected player
        check(Throws<InvalidOperationException>(() => rooms.Connect("beta3", now)),
            "beta ops: MaxConnectedPlayers blocks 3rd player when full");

        // Waiting room quota = 1
        rooms.Handle(p1, CreateRoomFrame("Room 1"), now);
        var p1Create = Drain(p1);
        int room1Id = ExtractRoomId(p1Create);
        check(!HasError(p1Create, "đủ phòng"), "beta ops: first waiting room created cleanly");

        rooms.Handle(p2, CreateRoomFrame("Room 2"), now);
        var p2Create = Drain(p2);
        check(HasError(p2Create, "đủ phòng chờ"), "beta ops: MaxWaitingRooms=1 rejects second waiting room");

        // Start selection on room 1 -> reserves the 1 active match slot
        rooms.Handle(p1, BeginFrame(), now);
        _ = Drain(p1);
        var snapSelecting = rooms.MetricsSnapshot();
        check(snapSelecting.SelectingRooms == 1 && snapSelecting.WaitingRooms == 0,
            "beta ops: MetricsSnapshot tracks selecting room and freed waiting room");

        // Room 2 takes the freed waiting slot, but cannot start a 2nd active match
        rooms.Handle(p2, CreateRoomFrame("Room 2"), now);
        var p2Create2 = Drain(p2);
        check(!HasError(p2Create2, "đủ phòng"), "beta ops: waiting slot freed once room 1 entered selecting");

        rooms.Handle(p2, BeginFrame(), now);
        var p2Begin = Drain(p2);
        check(HasError(p2Begin, "đủ trận hoạt động"), "beta ops: MaxActiveMatches=1 rejects second match start");

        // [P2 #3] Reconnect reserves slot: p1 disconnects mid-match -> p3 CANNOT steal p1's slot; p1 reconnects with total <= 2!
        rooms.Disconnect(p1, now + 100);
        check(rooms.MetricsSnapshot().ReservedHumanSlots == 2,
            "beta ops [P2-3]: disconnected active-match player keeps reserved slot (2/2)");
        check(Throws<InvalidOperationException>(() => rooms.Connect("beta3", now + 200)),
            "beta ops [P2-3]: new player cannot steal reserved reconnect slot when MaxConnectedPlayers=2");
        var p1Reconnected = rooms.Connect("beta1", now + 300);
        _ = Drain(p1Reconnected);
        check(p1Reconnected.Connected && rooms.MetricsSnapshot().ConnectedHumans == 2,
            "beta ops [P2-3]: active-match player reconnects cleanly without exceeding MaxConnectedPlayers");

        // [P2 #4] Room 1 enters loading (lock tank) while Room 2 holds the waiting slot -> Room 1 times out loading -> WaitingRooms stays <= 1!
        rooms.Handle(p1Reconnected, LockFrame(room1Id), now + 400);
        _ = Drain(p1Reconnected);
        rooms.TickWithMetrics(now + 62_000); // > 60s loading timeout
        var p1TimeoutFrames = Drain(p1Reconnected);
        var snapAfterTimeout = rooms.MetricsSnapshot();
        check(snapAfterTimeout.WaitingRooms == 1 && snapAfterTimeout.ActiveMatches == 0 && snapAfterTimeout.SelectingRooms == 0 &&
              HasError(p1TimeoutFrames, "Hết thời gian chờ tải map"),
            "beta ops [P2-4]: loading timeout dissolves room 1 instead of exceeding MaxWaitingRooms=1");

        // [P1 #2] Finished match frees active match slot / safeToStop and auto-cleans after PostMatchRetentionSeconds!
        long tBattle = now + 70_000;
        rooms.Handle(p2, BeginFrame(), tBattle);
        var p2Sel = Drain(p2);
        // Extract room2Id from p2's selection or p2Create2
        int room2Id = ExtractRoomId(p2Create2);
        rooms.Handle(p2, LockFrame(room2Id), tBattle + 100);
        rooms.Handle(p2, LoadedFrame(room2Id, 70002, 100), tBattle + 200);
        rooms.Handle(p2, EnterBattleFrame(room2Id), tBattle + 300);
        _ = Drain(p2);
        check(rooms.MetricsSnapshot().ActiveMatches == 1 && rooms.MetricsSnapshot().PostMatchRooms == 0,
            "beta ops [P1-2]: live match counts as ActiveMatches=1, PostMatchRooms=0");

        // Enable maintenance with explicit drain deadline while match is running
        var maintSnap = maintenance.Set(true, "Bảo trì cập nhật beta", 60);
        check(maintSnap.Enabled && maintSnap.DeadlineUtc is not null && !maintSnap.DrainTimedOut,
            "beta ops [P1-2]: maintenance sets explicit drain deadline");

        // Advance match past Robo 4-minute deadline so Match.Finished == true while player stays on result screen
        rooms.TickWithMetrics(tBattle + 300_000);
        var snapFinished = rooms.MetricsSnapshot();
        check(snapFinished.ActiveMatches == 0 && snapFinished.PostMatchRooms == 1,
            "beta ops [P1-2]: finished match moves to PostMatchRooms=1 so ActiveMatches=0 (safeToStop=true)");

        // Advance past PostMatchRetentionSeconds (5s) -> Sweep dissolves post-match room automatically
        rooms.TickWithMetrics(tBattle + 306_000);
        var snapCleaned = rooms.MetricsSnapshot();
        check(snapCleaned.PostMatchRooms == 0 && snapCleaned.WaitingRooms == 0,
            "beta ops [P1-2]: post-match room auto-cleans after PostMatchRetentionSeconds");

        // Gói D: verify DB timing is recorded via try/finally even when callback throws TimeoutException (both locked and unlocked)
        bool lockedThrew = Throws<TimeoutException>(() =>
            rooms.Outside<int>("beta2", shopMutation: false, () => { Thread.Sleep(25); throw new TimeoutException("simulated DB timeout"); }, harmless: false));
        bool unlockedThrew = Throws<TimeoutException>(() =>
            rooms.Outside<int>("beta2", shopMutation: false, () => { Thread.Sleep(25); throw new TimeoutException("simulated DB timeout"); }, harmless: true));
        check(lockedThrew && unlockedThrew,
            "beta ops [Gói D]: Outside preserves original TimeoutException without swallowing or retrying");

        var metricsObj = metrics.Snapshot(rooms.MetricsSnapshot(), maintenance.Snapshot());
        using var metricsDoc = System.Text.Json.JsonDocument.Parse(System.Text.Json.JsonSerializer.Serialize(metricsObj));
        var guard = metricsDoc.RootElement.GetProperty("guardLockOutside");
        var ticks = metricsDoc.RootElement.GetProperty("ticks");
        var proc = metricsDoc.RootElement.GetProperty("process");
        check(
            guard.GetProperty("lockedCalls").GetInt64() >= 2 &&
            guard.GetProperty("dbInsideLockMs").GetProperty("Samples").GetInt32() >= 2 &&
            guard.GetProperty("dbInsideLockMs").GetProperty("MaxMs").GetDouble() >= 15.0 &&
            guard.GetProperty("unlockedDbCalls").GetInt64() >= 2 &&
            guard.GetProperty("dbOutsideLockMs").GetProperty("Samples").GetInt32() >= 2 &&
            guard.GetProperty("dbOutsideLockMs").GetProperty("MaxMs").GetDouble() >= 15.0 &&
            ticks.TryGetProperty("perMatchMs", out _) &&
            proc.TryGetProperty("allocKbPerSec", out _),
            "beta ops [Gói D]: RuntimeMetrics records non-zero DB latency samples on TimeoutException for both locked and unlocked branches");

        maintenance.Set(false);
        check(!maintenance.Enabled, "beta ops: maintenance mode disables cleanly");

        // --- Gói C: Linux case-sensitive runtime paths, LF shell scripts, and Docker/Compose invariants ---
        string? repoRoot = FindRepoRoot();
        check(repoRoot is not null, "beta ops [Gói C]: repository root located");
        if (repoRoot is not null)
        {
            string[] exactCaseFiles =
            [
                "global.json",
                "Dockerfile",
                ".dockerignore",
                ".env.example",
                "deploy/docker-compose.yml",
                "deploy/Caddyfile",
                "deploy/verify-assets.sh",
                "deploy/backup.sh",
                "deploy/restore-test.sh",
                "deploy/create-account.sh",
                "deploy/postgres/init-roles.sh",
                "tools/Export-BetaAssets.ps1",
                "client/reference/battle-maps-source.json",
                "client/reference/normal-shop-source.json",
                "content/skin-effects.json",
                "content/maps/source-map-catalog.json",
                "content/maps/world-boss-40002.json"
            ];
            bool allExactCase = exactCaseFiles.All(rel => ExistsExactCase(repoRoot, rel));
            check(allExactCase, "beta ops [Gói C]: all critical Linux deploy and runtime paths exist with exact case");

            string[] linuxScripts =
            [
                "Dockerfile",
                "deploy/docker-compose.yml",
                "deploy/Caddyfile",
                "deploy/verify-assets.sh",
                "deploy/backup.sh",
                "deploy/restore-test.sh",
                "deploy/create-account.sh",
                "deploy/postgres/init-roles.sh"
            ];
            bool allLf = linuxScripts.All(rel => !File.ReadAllBytes(Path.Combine(repoRoot, rel)).Contains((byte)'\r'));
            check(allLf, "beta ops [Gói C]: all Linux deploy configs and shell scripts use LF (no CRLF)");

            string dockerfileActive = string.Join('\n', File.ReadAllLines(Path.Combine(repoRoot, "Dockerfile"))
                .Where(line => !line.TrimStart().StartsWith('#')));
            string caddyfile = File.ReadAllText(Path.Combine(repoRoot, "deploy", "Caddyfile"));
            string envExample = File.ReadAllText(Path.Combine(repoRoot, ".env.example"));
            string serverOptions = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Server", "ServerOptions.cs"));
            string initRoles = File.ReadAllText(Path.Combine(repoRoot, "deploy", "postgres", "init-roles.sh"));
            string backupSh = File.ReadAllText(Path.Combine(repoRoot, "deploy", "backup.sh"));
            string restoreSh = File.ReadAllText(Path.Combine(repoRoot, "deploy", "restore-test.sh"));
            string verifySh = File.ReadAllText(Path.Combine(repoRoot, "deploy", "verify-assets.sh"));

            string serverProgram = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Server", "Program.cs"));
            int rawLoopbackIdx = serverProgram.IndexOf("context.Items[\"DirectLoopback\"]", StringComparison.Ordinal);
            int forwardedIdx = serverProgram.IndexOf("app.UseForwardedHeaders(", StringComparison.Ordinal);
            check(
                dockerfileActive.Contains("dotnet restore BangBang.sln --locked-mode", StringComparison.Ordinal) &&
                dockerfileActive.Contains("-c Release", StringComparison.Ordinal) &&
                dockerfileActive.Contains("USER ${APP_UID}", StringComparison.Ordinal) &&
                dockerfileActive.Contains("/health/live", StringComparison.Ordinal) &&
                !dockerfileActive.Contains("/health/ready", StringComparison.Ordinal) &&
                serverOptions.Contains("IsHostAllowed(", StringComparison.Ordinal) &&
                rawLoopbackIdx > 0 && forwardedIdx > rawLoopbackIdx,
                "beta ops [Gói C]: Dockerfile enforces locked-mode Release build, non-root user, liveness-only healthcheck, and pre-ForwardedHeaders DirectLoopback capture");

            string composeActive = string.Join('\n', File.ReadAllLines(Path.Combine(repoRoot, "deploy", "docker-compose.yml"))
                .Where(line => !line.TrimStart().StartsWith('#')));
            int appStart = composeActive.IndexOf("\n  app:", StringComparison.Ordinal);
            int caddyStart = composeActive.IndexOf("\n  caddy:", StringComparison.Ordinal);
            string appServiceBlock = appStart >= 0 && caddyStart > appStart ? composeActive[appStart..caddyStart] : "";
            check(
                composeActive.Contains("replicas: 1", StringComparison.Ordinal) &&
                composeActive.Contains("internal: true", StringComparison.Ordinal) &&
                composeActive.Contains("read_only: true", StringComparison.Ordinal) &&
                !composeActive.Contains("5432:5432", StringComparison.Ordinal) &&
                !composeActive.Contains("5091:5091", StringComparison.Ordinal) &&
                !appServiceBlock.Contains("env_file:", StringComparison.Ordinal) &&
                !appServiceBlock.Contains("POSTGRES_ADMIN_", StringComparison.Ordinal) &&
                caddyfile.Contains("path /api/admin* /dev-lab*", StringComparison.Ordinal) &&
                !envExample.Contains("55432", StringComparison.Ordinal),
                "beta ops [Gói C]: Compose enforces 1 replica, private DB network, read-only app root, zero admin creds in app env, and edge admin/lab block");

            check(
                initRoles.Contains("\\o /dev/null", StringComparison.Ordinal) &&
                initRoles.Contains("set_config('bb.app_pass', :'app_pass', false) IS NOT NULL", StringComparison.Ordinal) &&
                !initRoles.Contains("'${POSTGRES_APP_PASSWORD}'", StringComparison.Ordinal) &&
                !backupSh.Contains(". ./.env", StringComparison.Ordinal) &&
                !restoreSh.Contains(". ./.env", StringComparison.Ordinal) &&
                backupSh.Contains("pg_export_snapshot()", StringComparison.Ordinal) &&
                backupSh.Contains("pg_dump --snapshot=", StringComparison.Ordinal) &&
                backupSh.Contains("psql -q -v ON_ERROR_STOP=1", StringComparison.Ordinal) &&
                backupSh.Contains(">&2", StringComparison.Ordinal) &&
                backupSh.Contains("\\if :SHELL_ERROR", StringComparison.Ordinal) &&
                backupSh.Contains("BB_SNAP_OK", StringComparison.Ordinal) &&
                !backupSh.Contains("| tar -xf", StringComparison.Ordinal) &&
                backupSh.Contains("tar -xf \"$SNAP_TAR\"", StringComparison.Ordinal) &&
                backupSh.Contains("tar -tzf \"${OUT_DIR}/keys.tar.gz\"", StringComparison.Ordinal) &&
                backupSh.Contains("env_fallback BACKUP_AGE_RECIPIENT", StringComparison.Ordinal) &&
                backupSh.Contains("Refusing to skip encryption", StringComparison.Ordinal) &&
                composeActive.Contains("--auth-host=scram-sha-256", StringComparison.Ordinal) &&
                restoreSh.Contains("CREATE DATABASE :\"test_db\";", StringComparison.Ordinal) &&
                !restoreSh.Contains("EXECUTE format('CREATE DATABASE", StringComparison.Ordinal) &&
                !restoreSh.Contains("-c 'DROP DATABASE", StringComparison.Ordinal) &&
                restoreSh.Contains("DROP DATABASE IF EXISTS :\"test_db\" WITH (FORCE);", StringComparison.Ordinal) &&
                restoreSh.Contains("pg_hba_file_rules", StringComparison.Ordinal) &&
                restoreSh.Contains("state_json::jsonb", StringComparison.Ordinal) &&
                !restoreSh.Contains("MAX(revision)", StringComparison.Ordinal) &&
                restoreSh.Contains("diff -u \"$EXPECTED_SORTED\" \"$RESTORED_SORTED\"", StringComparison.Ordinal) &&
                restoreSh.Contains("psql -h 127.0.0.1", StringComparison.Ordinal) &&
                restoreSh.Contains("_WRONG_PROBE", StringComparison.Ordinal) &&
                verifySh.Contains("client/import-manifest.json", StringComparison.Ordinal) &&
                verifySh.Contains("EXPECTED_SHA", StringComparison.Ordinal),
                "beta ops [Gói C]: atomic exported snapshot backup, heredoc cleanup, SCRAM TCP auth, fail-fast age encryption, sorted manifest diff, and full asset verification");

            string createAccountSh = File.ReadAllText(Path.Combine(repoRoot, "deploy", "create-account.sh"));
            string adminOpsCs = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Server", "AdminOpsEndpoints.cs"));
            string csharpUiJs = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Server", "wwwroot", "html5", "csharp_ui.js"));
            check(
                envExample.Contains("BangBang__Beta__AllowRegistration=false", StringComparison.Ordinal) &&
                appServiceBlock.Contains("BangBang__Beta__AllowRegistration: ${BangBang__Beta__AllowRegistration:-false}", StringComparison.Ordinal) &&
                serverProgram.Contains("app.MapGet(\"/api/auth/config\"", StringComparison.Ordinal) &&
                adminOpsCs.Contains("app.MapPost(\"/api/admin/accounts\"", StringComparison.Ordinal) &&
                adminOpsCs.Contains("DirectLoopback", StringComparison.Ordinal) &&
                !adminOpsCs.Contains("SignInAsync", StringComparison.Ordinal) &&
                csharpUiJs.Contains("/api/auth/config", StringComparison.Ordinal) &&
                csharpUiJs.Contains("button.hidden = true;", StringComparison.Ordinal) &&
                csharpUiJs.Contains("button.disabled = true;", StringComparison.Ordinal) &&
                csharpUiJs.Contains("allowRegistration === true", StringComparison.Ordinal) &&
                createAccountSh.StartsWith("#!/usr/bin/env bash\n", StringComparison.Ordinal) &&
                createAccountSh.Contains("stty -echo", StringComparison.Ordinal) &&
                createAccountSh.Contains("Confirm password", StringComparison.Ordinal) &&
                createAccountSh.Contains("od -An -tx1 -v", StringComparison.Ordinal) &&
                createAccountSh.Contains("NUL (0x00)", StringComparison.Ordinal) &&
                createAccountSh.Contains("[[:cntrl:]]", StringComparison.Ordinal) &&
                createAccountSh.Contains("json_escape()", StringComparison.Ordinal) &&
                createAccountSh.Contains("POST /api/admin/accounts", StringComparison.Ordinal),
                "beta ops [Admin Accounts]: closed registration default in Compose/.env.example, loopback+key admin endpoint without SignInAsync, fail-closed UI button, and NUL+control-char-safe create-account.sh");
        }
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BangBang.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }

    private static bool ExistsExactCase(string root, string relativeForwardSlashPath)
    {
        string current = root;
        foreach (string segment in relativeForwardSlashPath.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Directory.Exists(current)) return false;
            bool match = Directory.EnumerateFileSystemEntries(current)
                .Any(entry => string.Equals(Path.GetFileName(entry), segment, StringComparison.Ordinal));
            if (!match) return false;
            current = Path.Combine(current, segment);
        }
        return File.Exists(current);
    }
}
