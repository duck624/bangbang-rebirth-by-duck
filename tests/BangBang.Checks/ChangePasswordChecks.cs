using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;
using Microsoft.Data.Sqlite;

internal static class ChangePasswordChecks
{
    private sealed class BarrierPasswordService(IPasswordService inner, string pausePassword, ManualResetEventSlim enteredVerify, ManualResetEventSlim releaseVerify) : IPasswordService
    {
        private int _pausedOnce;
        public string Hash(string password) => inner.Hash(password);
        public bool Verify(string password, string encoded)
        {
            if (password == pausePassword && Interlocked.Exchange(ref _pausedOnce, 1) == 0)
            {
                enteredVerify.Set();
                releaseVerify.Wait(TimeSpan.FromSeconds(5));
            }
            return inner.Verify(password, encoded);
        }
    }

    private sealed class SingleProfileStore(PlayerProfileSnapshot snapshot) : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => snapshot;
        public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(string username, ProfileCommand request, string fingerprint,
            Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) => throw new NotSupportedException();
    }
    public static void Run(string repoRoot, Action<bool, string> check)
    {
        RunAsync(repoRoot, check).GetAwaiter().GetResult();
    }

    private static async Task RunAsync(string repoRoot, Action<bool, string> check)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "bb-chpw-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var passwords = new PasswordService();
            var catalog = new FileCatalog(Path.Combine(repoRoot, "content", "catalog.json"));

            // 1. Legacy SQLite DB without session_version column migrates idempotently to session_version = 1
            string legacyDb = Path.Combine(tempDir, "legacy.sqlite3");
            await using (var conn = new SqliteConnection($"Data Source={legacyDb}"))
            {
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = "CREATE TABLE users(id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT UNIQUE NOT NULL, password_hash TEXT NOT NULL, created_at TEXT NOT NULL);";
                await cmd.ExecuteNonQueryAsync();
                await using var ins = conn.CreateCommand();
                ins.CommandText = "INSERT INTO users(username, password_hash, created_at) VALUES('legacy_u', @h, '2026-01-01T00:00:00Z');";
                ins.Parameters.AddWithValue("@h", passwords.Hash("LegacyInitPass123!"));
                await ins.ExecuteNonQueryAsync();
            }
            var legacyRepo = new SqliteAccounts(legacyDb);
            legacyRepo.Initialize();
            var legacyUser = await legacyRepo.FindAsync("legacy_u", default);
            check(legacyUser is not null && legacyUser.SessionVersion == 1,
                "change-password [SQLite migration]: existing users table without session_version migrates to session_version=1");

            // 2. Main SQLite repo + AccountService tests covering TC-PW-01, TC-PW-07..10, TC-PW-13
            string dbPath = Path.Combine(tempDir, "accounts.sqlite3");
            var repo = new SqliteAccounts(dbPath);
            repo.Initialize();
            var accounts = new AccountService(repo, passwords, catalog);

            // Simulate 32-char token_urlsafe(24) password from deploy/create-beta-accounts.py
            const string initialPass = "AbCdEfGhIjKlMnOpQrStUvWxYz012345";
            check(initialPass.Length == 32, "change-password: test initial password matches 32-char token_urlsafe(24) length");
            check(await accounts.RegisterAsync("player_a", initialPass, default), "change-password: register player_a with 32-char password");
            check(await accounts.RegisterAsync("player_b", "OtherUserPass999!", default), "change-password: register player_b");
            long? ver0 = await accounts.GetSessionVersionAsync("player_a", default);
            check(ver0 == 1, "change-password: initial session_version is 1");

            // Validation failures (ERR-01..09, BR-03, BR-04) — none bump session_version or alter password
            static async Task<string?> ExpectErrorCode(Func<Task> action)
            {
                try { await action(); return null; }
                catch (PasswordChangeException ex) { return ex.Code; }
            }

            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", "", "NewValidPass1!", "NewValidPass1!", default)) == "missing_fields",
                "change-password [ERR-01]: empty current password rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, "", "", default)) == "missing_fields",
                "change-password [ERR-02]: empty new password rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, "NewValidPass1!", "", default)) == "missing_fields",
                "change-password [ERR-03]: empty confirm password rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, "NewValidPass1!", "MismatchPass2!", default)) == "password_mismatch",
                "change-password [ERR-04]: confirm mismatch rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, "1234567", "1234567", default)) == "invalid_password_length",
                "change-password [ERR-05 / TC-PW-08]: 7-char password rejected");
            string over128 = new('a', 129);
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, over128, over128, default)) == "invalid_password_length",
                "change-password [ERR-06 / TC-PW-08]: 129-char password rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, "        ", "        ", default)) == "invalid_password_characters",
                "change-password [ERR-07 / TC-PW-09]: whitespace-only 8 spaces rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, "Abcd\n1234", "Abcd\n1234", default)) == "invalid_password_characters",
                "change-password [ERR-07 / TC-PW-09]: newline control char rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, "Abcd\t1234", "Abcd\t1234", default)) == "invalid_password_characters",
                "change-password [ERR-07 / TC-PW-09]: tab control char rejected");
            check(await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", initialPass, initialPass, initialPass, default)) == "password_unchanged",
                "change-password [ERR-08 / TC-PW-10]: new == current rejected");

            // Wrong current password (ERR-09 / TC-PW-07)
            string? wrongCode = await ExpectErrorCode(() => accounts.ChangePasswordAsync("player_a", "WrongCurrentPass!", "NewValidPass1!", "NewValidPass1!", default));
            check(wrongCode == "invalid_current_password" && await accounts.GetSessionVersionAsync("player_a", default) == 1,
                "change-password [ERR-09 / TC-PW-07]: wrong current password throws invalid_current_password without bumping session_version");

            // Boundary 8-char and 128-char passwords + leading/trailing spaces preserved (BR-03, TC-PW-08, TC-PW-09)
            string exact8 = "a1b2c3d4";
            long ver2 = await accounts.ChangePasswordAsync("player_a", initialPass, exact8, exact8, default);
            check(ver2 == 2,
                "change-password [TC-PW-08]: exact 8-char password succeeds and bumps session_version to 2");
            check(!await accounts.LoginAsync("player_a", initialPass, default) && await accounts.LoginAsync("player_a", exact8, default),
                "change-password [TC-PW-01]: old 32-char password rejected, new 8-char password accepted");

            string spaced = "  Pass With Space  ";
            long ver3 = await accounts.ChangePasswordAsync("player_a", exact8, spaced, spaced, default);
            check(ver3 == 3,
                "change-password [TC-PW-09 / BR-03]: leading/trailing spaces preserved without trim");
            check(!await accounts.LoginAsync("player_a", spaced.Trim(), default) && await accounts.LoginAsync("player_a", spaced, default),
                "change-password [TC-PW-09 / BR-03]: trimmed variant rejected, exact spaced password accepted");

            string exact128 = new('Z', 128);
            long ver4 = await accounts.ChangePasswordAsync("player_a", spaced, exact128, exact128, default);
            check(ver4 == 4,
                "change-password [TC-PW-08]: exact 128-char password succeeds and bumps session_version to 4");
            check(await accounts.LoginAsync("player_a", exact128, default),
                "change-password [TC-PW-08]: login with 128-char password succeeds");

            // 3. Atomic concurrency (TC-PW-13 / BR-06): two concurrent changes with same current password -> exactly 1 succeeds
            static async Task<string> TryChange(AccountService svc, string u, string cur, string next)
            {
                try { _ = await svc.ChangePasswordAsync(u, cur, next, next, default); return "ok"; }
                catch (PasswordChangeException ex) { return ex.Code; }
            }
            var results = await Task.WhenAll(
                Task.Run(() => TryChange(accounts, "player_a", exact128, "RacePassAlpha1!")),
                Task.Run(() => TryChange(accounts, "player_a", exact128, "RacePassBeta22!")));
            int okCount = results.Count(r => r == "ok");
            int failCount = results.Count(r => r == "invalid_current_password");
            check(okCount == 1 && failCount == 1 && await accounts.GetSessionVersionAsync("player_a", default) == 5,
                "change-password [TC-PW-13 / BR-06]: concurrent change with same current password yields 1 success + 1 failure");
            check(await accounts.LoginAsync("player_b", "OtherUserPass999!", default),
                "change-password [TC-PW-06]: player_b unaffected by player_a password changes");

            // 4. Contract deserialization rejects extra fields like username/accountId (BR-05 / TC-PW-06)
            bool unmappedRejected = false;
            try
            {
                _ = JsonSerializer.Deserialize<ChangePasswordRequest>(
                    """{"currentPassword":"OldPassword1","newPassword":"NewPassword2","confirmPassword":"NewPassword2","username":"player_b"}""",
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException) { unmappedRejected = true; }
            check(unmappedRejected,
                "change-password [TC-PW-06 / BR-05]: ChangePasswordRequest rejects unmapped fields such as username");

            // 5. P1 Race Fix #1: Login with old password interleaved with ChangePassword MUST bind to old SessionVersion (rejected on next request!)
            {
                const string raceUser = "race_login_u";
                const string oldPass = "OldRaceLoginPass1!";
                const string newPass = "NewRaceLoginPass2!";
                check(await accounts.RegisterAsync(raceUser, oldPass, default), "change-password [P1 race login]: register race_login_u");
                using var enteredVerify = new ManualResetEventSlim(false);
                using var releaseVerify = new ManualResetEventSlim(false);
                var barrierPasswords = new BarrierPasswordService(passwords, oldPass, enteredVerify, releaseVerify);
                var loginSvc = new AccountService(repo, barrierPasswords, catalog);

                var loginTask = Task.Run(() => loginSvc.AuthenticateAsync(raceUser, oldPass, default));
                check(enteredVerify.Wait(TimeSpan.FromSeconds(5)), "change-password [P1 race login]: old-password login paused inside Verify");

                long bumpedVer = await accounts.ChangePasswordAsync(raceUser, oldPass, newPass, newPass, default);
                releaseVerify.Set();
                var loginRes = await loginTask;
                long? dbVerNow = await accounts.GetSessionVersionAsync(raceUser, default);
                check(bumpedVer == 2 && dbVerNow == 2 && loginRes.SessionVersion == 1 && loginRes.SessionVersion != dbVerNow,
                    "change-password [P1 race login]: interleaved old-password login binds strictly to stale session_version=1 (rejected against DB session_version=2)");
            }

            // 6. P1 Race Fix #2: Delayed WebSocket GATE handshake validated on stale session_version MUST be rejected after Logout(username, newSessionVersion)
            {
                var tables = new SourceTables(Path.Combine(repoRoot, "content", "templates"));
                var data = new SourceCombatData(tables);
                var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
                var maps = new SourceMaps(Path.Combine(repoRoot, "client", "reference", "battle-maps-source.json"), tables);
                var st = new PlayerState { Name = "WsRace", SelectedTankId = 10000077, Tanks = [new OwnedTank { Uuid = "ws-t1", TankId = 10000077, Level = 6, ExternalId = 463 }] };
                st.Bag(10);
                var rooms = new NativeRooms(new SingleProfileStore(new(99101, "ws_race_u", st)), catalog, tables, maps, data, builds);

                using var cookieValidated = new ManualResetEventSlim(false);
                using var logoutCompleted = new ManualResetEventSlim(false);
                // Simulated handshake: passed OnValidatePrincipal with session_ver=1, paused before rooms.Connect
                var delayedHandshake = Task.Run(() =>
                {
                    long cookieVer = 1;
                    cookieValidated.Set();
                    logoutCompleted.Wait(TimeSpan.FromSeconds(5));
                    try { rooms.Connect("ws_race_u", 2000, cookieVer); return false; }
                    catch (UnauthorizedAccessException) { return true; }
                });
                check(cookieValidated.Wait(TimeSpan.FromSeconds(5)), "change-password [P1 race WS]: handshake paused between cookie check and Connect");
                rooms.Logout("ws_race_u", minSessionVersion: 2);
                logoutCompleted.Set();
                bool staleRejected = await delayedHandshake;
                check(staleRejected && rooms.MetricsSnapshot().ConnectedHumans == 0,
                    "change-password [P1 race WS]: delayed GATE handshake with stale session_ver=1 rejected after Logout(minSessionVersion=2)");
                var freshPeer = rooms.Connect("ws_race_u", 2100, sessionVersion: 2);
                check(freshPeer.Connected && rooms.MetricsSnapshot().ConnectedHumans == 1,
                    "change-password [P1 race WS]: fresh GATE handshake with new session_ver=2 admitted cleanly");
            }

            // 7. Source/config guards: PG migration SQL, rate limit config, AuthenticateAsync, atomic Logout(username, newSessionVersion)
            string pgDbCs = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Infrastructure", "PostgresDatabase.cs"));
            string pgAccCs = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Infrastructure", "PostgresAccounts.cs"));
            string serverProgram = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Server", "Program.cs"));
            string gateSocketCs = File.ReadAllText(Path.Combine(repoRoot, "src", "BangBang.Server", "NativeGameSocket.cs"));
            string envExample = File.ReadAllText(Path.Combine(repoRoot, ".env.example"));
            string composeYml = File.ReadAllText(Path.Combine(repoRoot, "deploy", "docker-compose.yml"));
            check(
                pgDbCs.Contains("ADD COLUMN IF NOT EXISTS session_version bigint NOT NULL DEFAULT 1", StringComparison.Ordinal) &&
                pgAccCs.Contains("FOR UPDATE", StringComparison.Ordinal) &&
                pgAccCs.Contains("session_version=session_version+1", StringComparison.Ordinal) &&
                serverProgram.Contains("OnValidatePrincipal", StringComparison.Ordinal) &&
                serverProgram.Contains("accounts.AuthenticateAsync(", StringComparison.Ordinal) &&
                serverProgram.Contains("nativeRooms.Logout(username, newSessionVersion);", StringComparison.Ordinal) &&
                gateSocketCs.Contains("session_ver", StringComparison.Ordinal) &&
                serverProgram.Contains("app.MapPost(\"/api/auth/change-password\"", StringComparison.Ordinal) &&
                serverProgram.Contains(".RequireRateLimiting(\"change-password\")", StringComparison.Ordinal) &&
                envExample.Contains("BangBang__RateLimit__ChangePasswordPermitsPerMinute=5", StringComparison.Ordinal) &&
                envExample.Contains("APP_MEM_LIMIT=1536m", StringComparison.Ordinal) &&
                envExample.Contains("CADDY_MEM_LIMIT=512m", StringComparison.Ordinal) &&
                composeYml.Contains("BangBang__RateLimit__ChangePasswordPermitsPerMinute", StringComparison.Ordinal) &&
                composeYml.Contains("${APP_MEM_LIMIT:-1536m}", StringComparison.Ordinal) &&
                composeYml.Contains("${CADDY_MEM_LIMIT:-512m}", StringComparison.Ordinal),
                "change-password [Postgres + Server + Config]: idempotent PG migration, FOR UPDATE, atomic login/WS session_ver binding, 5/min rate limit, and VPS RAM caps wired");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}
