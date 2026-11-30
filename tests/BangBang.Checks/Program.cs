using System.Numerics;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

int checks = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception("FAIL: " + name); checks++; Console.WriteLine("PASS " + name); }
void Throws<T>(Action action, string name) where T : Exception
{ try { action(); } catch (T) { Check(true, name); return; } throw new Exception("FAIL: " + name); }
if (args.Length == 4 && args[1] == "--persistence-fixture")
{ PersistenceFixture.Seed(args[0], args[2], args[3]); return 0; }
if (args.Length > 1 && args[1] == "--postgres")
{ await PostgresChecks.Run(Path.GetFullPath(args[0]), Check); Console.WriteLine($"ALL {checks} POSTGRES CHECKS PASSED"); return 0; }
if (args.Length > 2 && args[1] == "--duel-batch") { using var cases = JsonDocument.Parse(File.ReadAllText(args[2])); var failures = new List<string>(); foreach (var c in cases.RootElement.EnumerateArray()) { try { ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, c.GetProperty("kit").GetString()!, c.GetProperty("builds").GetBoolean(), c.TryGetProperty("edge", out var e) && e.GetBoolean()); } catch (Exception ex) { if (!args.Contains("--collect")) throw; string failure = c + " :: " + ex.Message; failures.Add(failure); Console.WriteLine("FAIL " + failure); } } if (failures.Count > 0) throw new Exception($"{failures.Count} fixture failures"); return 0; }
if (args.Length > 2 && args[1] == "--duel")
{
    ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, args[2], args.Contains("--builds"), args.Contains("--edge"));
    return 0;
}
if (args.Length > 1 && args[1] == "--interactions")
{ SourceKitInteractionChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--lightning")
{ LightningKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--bench")
{ BotPerfBenchmark.Run(Path.GetFullPath(args[0])); return 0; }
if (args.Length > 1 && args[1] == "--legolas-contract")
{ LegolasKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--bamboo-assassin")
{ BambooAssassinChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--sontinh-contract")
{ SonTinhKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--thachsanh-contract")
{ ThachSanhKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--batch-ten")
{ BatchTenKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--support-batch")
{ SupportBatchKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--skin-effects")
{ SkinEffectsChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--balance-overrides")
{ BalanceOverrideChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--beta-ops")
{ BetaOpsChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--change-password")
{ ChangePasswordChecks.Run(Path.GetFullPath(args[0]), Check); Console.WriteLine($"ALL {checks} CHANGE-PASSWORD CHECKS PASSED"); return 0; }
if (args.Length > 1 && args[1] == "--community-quota")
{ CommunityQuotaChecks.Run(Path.GetFullPath(args[0]), Check); Console.WriteLine($"ALL {checks} COMMUNITY QUOTA CHECKS PASSED"); return 0; }
if (args.Length > 1 && args[1] == "--chat-invite")
{ ChatAndInviteChecks.Run(Path.GetFullPath(args[0]), Check); Console.WriteLine($"ALL {checks} CHAT & INVITE CHECKS PASSED"); return 0; }
if (args.Length > 1 && args[1] == "--match-stats")
{ MatchStatsChecks.Run(Path.GetFullPath(args[0]), Check); Console.WriteLine($"ALL {checks} MATCH STATS CHECKS PASSED"); return 0; }
if (args.Length > 1 && args[1] == "--melee-batch")
{ MeleeBatchKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--blade-batch")
{ BladeBatchKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--map-survival") { MapSurvivalChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--map-last") { MapLastChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--map-next") { MapNextChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--map-combat") { MapCombatChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--map-rules") { MapRuleChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--final-twelve") { FinalTwelveKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--twenty-batch")
{ TwentyBatchKitChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--turret-balance") { TurretBalanceChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-foundation") { PveFoundationChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-waves") { PveChapterOneWaveChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-grading") { PveGradingChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-mission") { PveAmbushMissionChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-chapter-waves") { PveChapterWaveChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-npc201") { PveNpc201Checks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-ai201") { PveNpc201AiChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-controller201") { Pve201ControllerChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
if (args.Length > 1 && args[1] == "--pve-helper") { PveHelperChecks.Run(Path.GetFullPath(args[0]), Check); return 0; }
PveHelperChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
Pve201ControllerChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
PveNpc201AiChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
PveNpc201Checks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
PveChapterWaveChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
PveAmbushMissionChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
PveGradingChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
PveFoundationChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
PveChapterOneWaveChecks.Run(Path.GetFullPath(args.Length > 0 ? args[0] : "."), Check);
BotSetupChecks.Run(Check);
BotBattleParticipantsChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotWalkChecks.Run(Check);
BotReactionChecks.Run(Check);
BotPerceptionChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotTargetingChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotSkillPolicyChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotKitBridgeChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotRuntimeChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotRoboMovementChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotRepairChecks.Run(Check);
BotSurvivalChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotFiringPositionChecks.Run(Check);
BotObstacleChecks.Run(Check);
BotRoboStrategyChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
NativeBotSessionChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotPkMapChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotCaptureChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotMultiCaptureChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotQuicksandChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotPortalClearPathChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotMayaTotemChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotCowEnergyChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotBaseModeChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotEscortSurvivalChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotAiBatch5bChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotAiBatch5cChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotAiBatch5dChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotAiBatch5eChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotAiBatch5fChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotAiBatch5gChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotAiBatch5hChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
BotCoopRoomChecks.Run(
    Path.GetFullPath(args.Length > 0 ? args[0] : "."),
    Check);
var tank = new TankDefinition(10000077, "Zoro", 6, new(4375, 288, 191, 26, 175, 336, 850), null, true, []);
var other = tank with { Id = 10000064, Name = "Ichigo" };
var fake = new FakeContent([tank, other, tank with { Id = 10000075, Name = "Lữ Bố", TrainingEnabled = false }]);
Check(CombatMath.PhysicalDamage(100, 0, 0) == 100, "zero armor");
Check(CombatMath.PhysicalDamage(100, 300, 0) == 50, "V1 K300 baseline");
Check(CombatMath.PhysicalDamage(100, -300, 0) == 150, "negative armor");
Check(CombatMath.PhysicalDamage(100, 100, 999) == 100, "penetration cannot create negative armor");
var sim = new TrainingMatch([("alice", tank)], other);
Check(!sim.Apply(1, new(0, new(float.NaN, 0), false, Vector2.One)), "reject nonfinite input");
Check(sim.Apply(1, new(1, new(1, 1), false, Vector2.One)), "accept valid input");
Check(!sim.Apply(1, new(1, Vector2.Zero, false, Vector2.Zero)), "reject replayed sequence");
Vector2 start = sim.Actors[0].Position; sim.Step();
Check(Math.Abs(Vector2.Distance(start, sim.Actors[0].Position) - 3.5f) < .001f, "normalize diagonal move");
for (int i = 0; i < 20; i++) sim.Step(); var stopped = sim.Actors[0].Position;
for (int i = 0; i < 20; i++) sim.Step(); Check(stopped == sim.Actors[0].Position, "stale/disconnected input stops movement");
var combat = new TrainingMatch([("alice", tank)], other);
Check(combat.Apply(1, new(1, Vector2.Zero, true, combat.Actors[1].Position)), "aim at target"); combat.Step();
decimal hp = combat.Actors[1].Hp; Check(hp < other.Stats.Hp, "server computes damage");
for (int i = 0; i < 10; i++) combat.Step(); Check(combat.Actors[1].Hp == hp, "held fire obeys cooldown");
var rooms = new RoomRegistry(fake); var room = rooms.Create("alice", tank.Id); rooms.Join(room.Id, "bob", other.Id);
Throws<InvalidOperationException>(() => rooms.Join(room.Id, "eve", tank.Id), "capacity enforced");
Throws<UnauthorizedAccessException>(() => rooms.Start(room.Id, "bob"), "guest cannot start");
Throws<UnauthorizedAccessException>(() => rooms.Get(room.Id, "eve"), "outsider cannot inspect private room");
rooms.Start(room.Id, "alice"); var session = rooms.Match(room.Id, "alice");
Check(!session.Enqueue("eve", new(1, 0, 0, true, 0, 0)), "outsider cannot enqueue controls");
var subscriber = session.Subscribe(); session.Enqueue("alice", new(1, 1, 0, false, 100, 100)); session.Step();
Check(subscriber.Reader.TryRead(out var snapshot) && snapshot.Tick == 1, "snapshot channel retains newest state"); session.Unsubscribe(subscriber.Id);
rooms.Leave(room.Id, "alice"); Throws<KeyNotFoundException>(() => rooms.Get(room.Id, "bob"), "host leave cleans room");
Throws<InvalidOperationException>(() => rooms.Create("alice", 10000075), "pending tanks cannot pretend to be implemented");
var wire = new SixcubeDecoder(); byte[] packet = SixcubeDecoder.Encode(1503, [1, 2, 3]);
var frames = new List<SixcubeFrame>(); foreach (byte value in new byte[] { 0, 0 }.Concat(packet).Concat(packet)) frames.AddRange(wire.Push([value]));
Check(wire.HandshakeComplete && frames.Count == 2 && frames.All(f => f.MessageId == 1503 && f.Payload.SequenceEqual(new byte[] { 1, 2, 3 })), "fragmented and concatenated native frames");
Throws<InvalidDataException>(() => new SixcubeDecoder().Push([1, 0]), "invalid native handshake rejected");
Throws<InvalidDataException>(() => { var d = new SixcubeDecoder(); d.Push([0, 0, 7, 0]); }, "short native frame rejected");
var passwords = new PasswordService(); string hash = passwords.Hash("Test-password-42");
Check(hash != passwords.Hash("Test-password-42"), "random password salts");
Check(passwords.Verify("Test-password-42", hash) && !passwords.Verify("incorrect", hash), "password hash verification");
string tempRoot = Path.GetFullPath(args.Length > 0 ? Path.Combine(args[0], ".run") : Path.GetTempPath());
string temp = Path.GetFullPath(Path.Combine(tempRoot, "bb-csharp-check-" + Guid.NewGuid().ToString("N"))); Directory.CreateDirectory(temp);
try
{
    string db = Path.Combine(temp, "test.sqlite3"); var repo = new SqliteAccounts(db); repo.Initialize(); var accounts = new AccountService(repo, passwords, fake);
    Check(await accounts.RegisterAsync("alice", "Test-password-42", default), "transactional registration");
    Check(!await accounts.RegisterAsync("alice", "Test-password-42", default), "duplicate account cannot overwrite password");
    Check(await accounts.LoginAsync("alice", "Test-password-42", default) && !await accounts.LoginAsync("alice", "incorrect", default), "login success and failure");
    await accounts.SelectAsync("alice", other.Id, default);
    var reopened = new SqliteAccounts(db); Check((await reopened.GetProfileAsync("alice", default)).SelectedTankId == other.Id, "selected tank persists after reopen");
    long identity = (await reopened.GetProfileAsync("alice", default)).AccountId;
    reopened.Initialize();
    Check(identity > 0 && (await reopened.GetProfileAsync("alice", default)).AccountId == identity, "UI identity survives initialization and reopen");
    string legacyDb = Path.Combine(temp, "v1.sqlite3");
    using (var legacy = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + legacyDb))
    {
        legacy.Open(); using var command = legacy.CreateCommand();
        command.CommandText = """
            CREATE TABLE users(username TEXT PRIMARY KEY, password_hash TEXT NOT NULL, created_utc TEXT NOT NULL);
            CREATE TABLE profiles(username TEXT PRIMARY KEY REFERENCES users(username), selected_tank INTEGER NOT NULL, completed_matches INTEGER NOT NULL);
            INSERT INTO users VALUES('before_migration',$hash,'2026-11-22');
            INSERT INTO profiles VALUES('before_migration',10000064,7);
            PRAGMA user_version=1;
            """;
        command.Parameters.AddWithValue("$hash", hash); command.ExecuteNonQuery();
    }
    var migrated = new SqliteAccounts(legacyDb); migrated.Initialize();
    var oldProfile = await migrated.GetProfileAsync("before_migration", default);
    Check(oldProfile.AccountId > 0 && oldProfile.SelectedTankId == 10000064 && oldProfile.CompletedMatches == 7,
        "schema1 migration adds identity without resetting profile");
    Check(passwords.Verify("Test-password-42", (await migrated.FindAsync("before_migration", default))!.PasswordHash), "schema1 migration preserves password hash");
    bool invalid = false; try { await accounts.SelectAsync("alice", -1, default); } catch (KeyNotFoundException) { invalid = true; }
    Check(invalid, "unknown tank selection rejected");
}
finally
{
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    if (!temp.StartsWith(tempRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
       (File.GetAttributes(temp) & FileAttributes.ReparsePoint) != 0) throw new IOException("Unexpected test cleanup target.");
    Directory.Delete(temp, true);
}
if (args.Length > 0)
{
    var imported = new FileCatalog(Path.Combine(Path.GetFullPath(args[0]), "content", "catalog.json"));
    Check(imported.Catalog.Tanks.Count == 91, "all 91 supported source tanks imported");
    Check(imported.GetTank(10000077).Stats == tank.Stats, "level6 Zoro stats match source table");
    Check(imported.Catalog.Tanks.All(t => t.Skills.All(s => s.PortStatus == "pending-runtime-port")), "pending skills stay visibly pending");
    bool Han(string text) => text.Any(c => c is >= '\u3400' and <= '\u9fff' or >= '\uf900' and <= '\ufaff');
    Check(imported.Catalog.Tanks.All(t => !Han(t.Name) && t.Skills.All(s => !Han(s.Name) && !Han(s.Description))), "no Chinese tank or skill labels exposed");
    Check(imported.Catalog.Tanks.All(t => !t.Name.Contains("Chưa có bản dịch", StringComparison.Ordinal) &&
        t.Skills.All(s => !s.Name.Contains("Chưa có bản dịch", StringComparison.Ordinal) && !s.Description.Contains("Chưa có bản dịch", StringComparison.Ordinal))),
        "visible catalog tank and skill translations complete");
    bool JsonHasHan(JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.String => Han(node.GetString()!),
        JsonValueKind.Array => node.EnumerateArray().Any(JsonHasHan),
        JsonValueKind.Object => node.EnumerateObject().Any(p => Han(p.Name) || JsonHasHan(p.Value)),
        _ => false
    };
    string projectRoot = Path.GetFullPath(args[0]);
    foreach (var file in Directory.EnumerateFiles(Path.Combine(projectRoot, "content"), "*.json", SearchOption.AllDirectories))
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        if (JsonHasHan(document.RootElement)) throw new Exception("Chinese fallback remains: " + file);
    }
    Check(true, "imported JSON contains no Chinese fallbacks; unresolved items are explicit pending references");
    var sourceFolders = new[] { "src", "tools", "tests", "docs" };
    var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".cs", ".js", ".html", ".css", ".md" };
    foreach (string folder in sourceFolders)
        foreach (string file in Directory.EnumerateFiles(Path.Combine(projectRoot, folder), "*", SearchOption.AllDirectories))
        {
            var parts = Path.GetRelativePath(projectRoot, file).Split(Path.DirectorySeparatorChar);
            if (parts.Any(p => p is "bin" or "obj") || !extensions.Contains(Path.GetExtension(file))) continue;
            if (Han(File.ReadAllText(file))) throw new Exception("Chinese literal remains in new code: " + file);
        }
    Check(true, "new code and docs contain no Chinese literals");
}
if (args.Length > 0) GeometryChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) await PlayerChecks.Run(Path.GetFullPath(args[0]), Check);
NativeRoomChecks.Domain(Check);
if (args.Length > 0) CombatMathChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0)
{
    MapRuleChecks.Run(Path.GetFullPath(args[0]), Check);
    TurretBalanceChecks.Run(Path.GetFullPath(args[0]), Check);
    MapCombatChecks.Run(Path.GetFullPath(args[0]), Check);
    MapNextChecks.Run(Path.GetFullPath(args[0]), Check);
    MapLastChecks.Run(Path.GetFullPath(args[0]), Check);
    MapSurvivalChecks.Run(Path.GetFullPath(args[0]), Check);
    BattleMapChecks.Run(Path.GetFullPath(args[0]), Check);
}
if (args.Length > 0) FrozenBuildChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) BattleWireChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) DamageConditionChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) ControlChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) ProjectileChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "ichigo");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "zoro", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "ichigo", true);
if (args.Length > 0) BattleRecoveryChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "gundam");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "gundam", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "ironman");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "ironman", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "panda");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "panda", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "panda-gundam");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "panda-gundam", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "chopper");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "chopper", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "chopper-panda");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "chopper-panda", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "teddy");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "teddy", true);
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "teddy-chopper");
if (args.Length > 0) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "teddy-chopper", true);
if (args.Length > 0) foreach (string peaKit in new[] { "pea", "pea-panda" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, peaKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, peaKit, true); }
if (args.Length > 0) foreach (string captainKit in new[] { "captain", "captain-pea" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, captainKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, captainKit, true); }
if (args.Length > 0) foreach (string edgeKit in new[] { "gundam", "ironman", "panda", "chopper", "teddy", "pea", "captain" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, edgeKit, false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, edgeKit, true, true); }
if (args.Length > 0) foreach (string grootKit in new[] { "groot", "groot-captain" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, grootKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, grootKit, true); }
if (args.Length > 0)
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "groot", false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "groot", true, true); }
if (args.Length > 0) foreach (string spiderKit in new[] { "spider", "spider-groot" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, spiderKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, spiderKit, true); }
if (args.Length > 0)
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "spider", false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "spider", true, true); }
if (args.Length > 0) foreach (string ghostKit in new[] { "ghost", "ghost-spider" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, ghostKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, ghostKit, true); }
if (args.Length > 0)
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "ghost", false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "ghost", true, true); }
if (args.Length > 0) foreach (string lightningKit in new[] { "thor", "thor-ghost", "pikachu", "pikachu-thor" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, lightningKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, lightningKit, true); }
if (args.Length > 0) foreach (string lightningKit in new[] { "thor", "pikachu" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, lightningKit, false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, lightningKit, true, true); }
if (args.Length > 0) LightningKitChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) foreach (string legolasKit in new[] { "legolas", "legolas-pikachu" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, legolasKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, legolasKit, true); }
if (args.Length > 0)
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "legolas", false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "legolas", true, true); }
if (args.Length > 0) LegolasKitChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) foreach (string currentKit in new[] { "giong", "giong-legolas", "assassin", "assassin-giong", "sontinh", "sontinh-assassin" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, currentKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, currentKit, true); }
if (args.Length > 0) foreach (string currentKit in new[] { "giong", "assassin", "sontinh" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, currentKit, false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, currentKit, true, true); }
if (args.Length > 0) BambooAssassinChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) SonTinhKitChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) foreach (string thachKit in new[] { "thachsanh", "thachsanh-sontinh" })
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, thachKit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, thachKit, true); }
if (args.Length > 0)
{ ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "thachsanh", false, true); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, "thachsanh", true, true); }
if (args.Length > 0) ThachSanhKitChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0)
{
    foreach (var kit in new[] { "panther", "sponge", "scorpion", "starlord", "natsu", "mermaid", "ox", "hikari", "firegod", "chudu" })
    {
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, false, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true, true);
    }
    foreach (var kit in new[] { "panther-thachsanh", "sponge-panther", "scorpion-sponge", "starlord-scorpion", "natsu-starlord", "mermaid-natsu", "ox-mermaid", "hikari-ox", "firegod-hikari", "chudu-firegod" })
    {
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true);
    }
    BatchTenKitChecks.Run(Path.GetFullPath(args[0]), Check);
}
if (args.Length > 0)
{
    foreach (var kit in new[] { "hulu", "baymax", "athena", "hulk", "timehunter", "pegasus", "phoenix", "diaochan", "thuytinh", "transformer" })
    {
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, false, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true, true);
    }
    foreach (var kit in new[] { "hulu-chudu", "baymax-hulk", "athena-hulu", "hulk-athena", "timehunter-baymax", "pegasus-timehunter", "phoenix-pegasus", "diaochan-phoenix", "thuytinh-diaochan", "transformer-phoenix", "hulu-summons", "baymax-athena-allies", "hulu-athena-allies" })
    {
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true);
    }
    SupportBatchKitChecks.Run(Path.GetFullPath(args[0]), Check);
}
if (args.Length > 0)
{
    foreach (var kit in new[] { "superman", "medusa", "joker", "fox", "falcon", "wukong", "luffy", "edwina", "zhaoyun", "lubu" })
    {
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, false, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true, true);
    }
    foreach (var kit in new[] { "superman-transformer", "medusa-superman", "joker-medusa", "fox-joker", "falcon-fox", "wukong-falcon", "luffy-wukong", "edwina-luffy", "zhaoyun-edwina", "lubu-zhaoyun", "falcon-groot", "joker-summons" })
    {
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true);
    }
    MeleeBatchKitChecks.Run(Path.GetFullPath(args[0]), Check);
}
if (args.Length > 0)
{
    foreach (var kit in new[] { "mikasa", "gilgamesh", "kirito", "mulan", "sniper", "saitama", "songoku", "swordgod", "minion", "optimus" })
    {
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, false, true);
        ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true, true);
    }
    foreach (var kit in new[] { "mikasa-lubu", "gilgamesh-mikasa", "kirito-gilgamesh", "mulan-kirito", "sniper-mulan", "saitama-sniper", "songoku-saitama", "swordgod-songoku", "minion-swordgod", "optimus-minion", "minion-summons" })
    { ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit); ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, true); }
    BladeBatchKitChecks.Run(Path.GetFullPath(args[0]), Check);
}
if (args.Length > 0)
{
    var batch79 = new[] { "nezha", "naruto", "angel", "deadpool", "kaneki", "hades", "sasuke", "pumpkin", "kurumi", "darkknight", "wolf", "shadowblade", "stonegod", "aquaman", "nightwing", "apocalypse", "strange", "simayi", "elsa", "tsubasa" };
    for (int i = 0; i < batch79.Length; i++)
    {
        var kit = batch79[i]; var pair = kit + "-" + (i == 0 ? "optimus" : batch79[i - 1]);
        foreach (bool builds in new[] { false, true })
        {
            ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, builds);
            ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, kit, builds, true);
            ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, pair, builds);
        }
    }
    TwentyBatchKitChecks.Run(Path.GetFullPath(args[0]), Check);
}
if (args.Length > 0) { using var batch91 = JsonDocument.Parse(File.ReadAllText(Path.Combine(args[0], "tests", "fixtures", "batch91-cases.json"))); foreach (var c in batch91.RootElement.EnumerateArray()) ZoroDuelChecks.Run(Path.GetFullPath(args[0]), Check, c.GetProperty("kit").GetString()!, c.GetProperty("builds").GetBoolean(), c.TryGetProperty("edge", out var e) && e.GetBoolean()); FinalTwelveKitChecks.Run(Path.GetFullPath(args[0]), Check); }
if (args.Length > 0) SourceKitInteractionChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) SkinEffectsChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) BalanceOverrideChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) BetaOpsChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) ChangePasswordChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 0) CommunityQuotaChecks.Run(Path.GetFullPath(args[0]), Check);
if (args.Length > 1)
{
    await HttpChecks.Run(args[1], Check, args[0], args.Length > 2 ? args[2] : null);
    await NativeRoomChecks.Http(args[1], Check);
    await NativeMatchChecks.Run(args[1], Check);
}
Console.WriteLine($"ALL {checks} CHECKS PASSED");
return 0;

sealed class FakeContent(IReadOnlyList<TankDefinition> tanks) : IContentRepository
{
    public ContentCatalog Catalog { get; } = new(1, "test", "none", DateTimeOffset.UnixEpoch, tanks, []);
    public TankDefinition GetTank(int id) => Catalog.Tanks.SingleOrDefault(t => t.Id == id) ?? throw new KeyNotFoundException();
}
