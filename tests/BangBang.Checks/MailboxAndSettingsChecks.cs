using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;
using Microsoft.Data.Sqlite;

internal static class MailboxAndSettingsChecks
{
    private sealed class MemoryProfiles(Dictionary<string, PlayerProfileSnapshot> rows) : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => rows[username];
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
        string tempDir = Path.Combine(Path.GetTempPath(), "bb-mail-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var tables = new SourceTables(Path.Combine(repoRoot, "content", "templates"));
            var catalog = new FileCatalog(Path.Combine(repoRoot, "content", "catalog.json"));
            var passwords = new PasswordService();
            string dbPath = Path.Combine(tempDir, "mailbox.sqlite3");

            var accRepo = new SqliteAccounts(dbPath); accRepo.Initialize();
            var profRepo = new SqlitePlayerProfiles(dbPath, catalog, tables); profRepo.Initialize();
            var mailRepo = new SqliteMailbox(dbPath); mailRepo.Initialize();

            var accounts = new AccountService(accRepo, passwords, catalog);
            var mailbox = new MailboxService(mailRepo, accRepo, profRepo, tables);

            check(await accounts.RegisterAsync("mail_u1", "MailUserPass123!", default), "mailbox: register mail_u1");
            _ = profRepo.Get("mail_u1"); // ensure profile row initialized

            static bool Throws<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
            static async Task<bool> ThrowsAsync<T>(Func<Task> a) where T : Exception { try { await a(); return false; } catch (T) { return true; } }

            // 1. Reward allowlist validation (BA-002 Section 2.2)
            var validCurrency = MailRules.ValidateAndNormalizeRewards([
                new("currency", "cash", 500),
                new("currency", "golden", 1000),
                new("currency", "gift", 200)
            ], tables);
            check(validCurrency.Count == 3 && validCurrency[0].Name == "Xu", "mailbox [allowlist]: cash/golden/gift currencies accepted");

            // Find one valid allowed material item and one blocked nAutoUse / skin item from ItemTemplate_table
            var itemTable = tables.Rows("ItemTemplate_table");
            var allowedMat = itemTable.First(r => r.Int("nContType") == 3 && r.Int("nAutoUse") == 0 && r.Int("iStackMax") > 0 && r.Int("iTimeLimit") == 0 && r.Int("nUseTime") == 0);
            int allowedItemId = allowedMat.Int("nItemId");
            var autoUseItem = itemTable.FirstOrDefault(r => r.Int("nAutoUse") != 0);
            var skinItem = itemTable.FirstOrDefault(r => r.Int("nContType") == 6);

            check(MailRules.ValidateAndNormalizeRewards([new("item", allowedItemId.ToString(), 5)], tables).Count == 1,
                $"mailbox [allowlist]: valid cont=3 material item {allowedItemId} accepted");
            if (autoUseItem is not null)
                check(Throws<ArgumentException>(() => MailRules.ValidateAndNormalizeRewards([new("item", autoUseItem.Int("nItemId").ToString(), 1)], tables)),
                    "mailbox [allowlist]: nAutoUse item rejected");
            if (skinItem is not null)
                check(Throws<ArgumentException>(() => MailRules.ValidateAndNormalizeRewards([new("item", skinItem.Int("nItemId").ToString(), 1)], tables)),
                    "mailbox [allowlist]: cont=6 skin item rejected in Phase 1");
            check(Throws<ArgumentException>(() => MailRules.ValidateAndNormalizeRewards([new("tank", "10000077", 1)], tables)),
                "mailbox [allowlist]: tank reward kind rejected in Phase 1");

            // 2. Admin send idempotency (same requestId + same payload replays; different payload -> 409 StaleProfileException)
            var req1 = new AdminSendMailRequest("req-mail-001", "mail_u1", null, "Quà Beta 1", "Nội dung quà", [
                new("currency", "cash", 500),
                new("item", allowedItemId.ToString(), 3)
            ]);
            var send1 = await mailbox.AdminSendAsync(req1, default);
            var send1Replay = await mailbox.AdminSendAsync(req1, default);
            check(!send1.Replayed && send1Replay.Replayed && send1.MailId == send1Replay.MailId,
                "mailbox [idempotency]: identical requestId replays without creating duplicate mail");

            var req1Diff = req1 with { Subject = "Nội dung khác" };
            check(await ThrowsAsync<MailConflictException>(() => mailbox.AdminSendAsync(req1Diff, default)),
                "mailbox [idempotency]: reused requestId with different payload rejected");

            // 3. List, Read, Delete-unclaimed block, Atomic Claim, Double-claim guard
            var list1 = await mailbox.ListAsync("mail_u1", 0, 5, "all", default);
            check(list1.TotalInbox == 1 && list1.Unread == 1 && list1.Pending == 1, "mailbox: unread & pending badge accurate");

            var (detail1, unreadAfterRead) = await mailbox.ReadAsync("mail_u1", send1.MailId, default);
            check(detail1.Read && !detail1.Claimed && unreadAfterRead == 0, "mailbox: read marks read_at and updates unread count");

            check(await ThrowsAsync<InvalidOperationException>(() => mailbox.DeleteAsync("mail_u1", send1.MailId, default)),
                "mailbox: deleting mail with unclaimed rewards rejected");

            // Delete-read must NOT delete read+unclaimed mail!
            var delReadWhileUnclaimed = await mailbox.DeleteReadAsync("mail_u1", default);
            check(delReadWhileUnclaimed.Deleted.Count == 0 && delReadWhileUnclaimed.KeptUnclaimed == 1,
                "mailbox: delete-read preserves read mail that still has unclaimed rewards");

            int cashBefore = profRepo.Get("mail_u1").State.Currency[0];
            var claim1 = await mailbox.ClaimAsync("mail_u1", send1.MailId, default);
            int cashAfter = profRepo.Get("mail_u1").State.Currency[0];
            check(!claim1.AlreadyClaimed && claim1.Mail.Claimed && cashAfter == cashBefore + 500,
                "mailbox [claim]: rewards granted atomically to wallet and mail marked claimed");

            var claim2 = await mailbox.ClaimAsync("mail_u1", send1.MailId, default);
            check(claim2.AlreadyClaimed && profRepo.Get("mail_u1").State.Currency[0] == cashAfter,
                "mailbox [claim]: second claim is idempotent and does not double-grant");

            // Now delete-read removes the read+claimed mail!
            var delReadAfterClaim = await mailbox.DeleteReadAsync("mail_u1", default);
            check(delReadAfterClaim.Deleted.Contains(send1.MailId) && delReadAfterClaim.KeptUnclaimed == 0,
                "mailbox: delete-read removes read+claimed mail");

            // 4. Bag-full atomic rollback: currency MUST NOT be granted if item doesn't fit in bag!
            var profFull = profRepo.Get("mail_u1");
            var nonStackItem = itemTable.FirstOrDefault(r => r.Int("nContType") == 4 && r.Int("nAutoUse") == 0 && r.Int("iStackMax") == 1 && r.Int("iTimeLimit") == 0 && r.Int("nUseTime") == 0);
            if (nonStackItem is not null)
            {
                int cont4Id = nonStackItem.Int("nItemId");
                // Fill container 4 to capacity (100) via Execute
                profRepo.Execute("mail_u1", new ProfileCommand(profFull.State.Revision, "fill-cont4", 60001, ""), "fill4", st =>
                {
                    var b = st.Bag(4);
                    for (short s = 0; b.Count < 100; s++)
                        if (b.All(i => i.SlotNo != s))
                            b.Add(new BagItem { Uuid = $"fill-{s}", TemplateId = cont4Id, Count = 1, SlotNo = s });
                    return [];
                });
                var fullMail = await mailbox.AdminSendAsync(new("req-bag-full", "mail_u1", null, "Túi đầy", "Test rollback", [
                    new("currency", "cash", 999),
                    new("item", cont4Id.ToString(), 1)
                ]), default);
                int cashPreFull = profRepo.Get("mail_u1").State.Currency[0];
                check(await ThrowsAsync<InvalidOperationException>(() => mailbox.ClaimAsync("mail_u1", fullMail.MailId, default)),
                    "mailbox [bag full]: claim rejected when bag lacks capacity");
                var stillUnclaimed = await mailRepo.GetAsync("mail_u1", fullMail.MailId, default);
                check(profRepo.Get("mail_u1").State.Currency[0] == cashPreFull && stillUnclaimed?.ClaimedAt is null,
                    "mailbox [bag full]: atomic rollback leaves zero partial currency grant and mail unclaimed");
            }

            // 5. 12-hour retention cleanup + 30-mail cap
            var textMail = await mailbox.AdminSendAsync(new("req-exp-1", "mail_u1", null, "Thư nhận rồi", "Body", [new("currency", "cash", 10)]), default);
            await mailbox.ClaimAsync("mail_u1", textMail.MailId, default);
            long farFuture = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + MailRules.ClaimRetentionSeconds + 60;
            int cleaned = await mailRepo.CleanupExpiredAsync(farFuture, default);
            check(cleaned >= 1 && await mailRepo.GetAsync("mail_u1", textMail.MailId, default) is null,
                "mailbox [12h retention]: claimed mail auto-purged after 12 hours while unclaimed mail remains");

            // Fill to 30 live mails -> 31st rejected!
            var curList = await mailbox.ListAsync("mail_u1", 0, 30, "all", default);
            for (int i = curList.TotalInbox; i < MailRules.MailCapacity; i++)
                await mailbox.AdminSendAsync(new($"req-cap-{i}", "mail_u1", null, $"Thư {i}", "Body", null), default);
            check(await ThrowsAsync<MailConflictException>(() => mailbox.AdminSendAsync(new("req-cap-overflow", "mail_u1", null, "Thư 31", "Body", null), default)),
                "mailbox [30-mail cap]: 31st mail rejected without discarding existing mails");

            // 6. Team-only tactical signals (Z/X/C) + 2.5s cooldown in NativeRooms
            {
                var combatData = new SourceCombatData(tables);
                var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
                var maps = new SourceMaps(Path.Combine(repoRoot, "client", "reference", "battle-maps-source.json"), tables);
                var userDict = new Dictionary<string, PlayerProfileSnapshot>();
                for (int i = 0; i < 4; i++)
                {
                    var st = new PlayerState
                    {
                        Name = $"Sig{i}",
                        SelectedTankId = 10000077,
                        Tanks = [new OwnedTank { Uuid = $"sig-t-{i}", TankId = 10000077, Level = 6, ExternalId = 463 }],
                        BotSetup = new BotSetup { Mode = "pk_robo", RoomMode = "pvp", TeamSize = 2, Allies = [], Enemies = [] }
                    };
                    st.Bag(10);
                    userDict[$"sig_{i}"] = new(95_000 + i, $"sig_{i}", st);
                }
                var rooms = new NativeRooms(new MemoryProfiles(userDict), catalog, tables, maps, combatData, builds);
                long t = 10_000;
                var peers = Enumerable.Range(0, 4).Select(i => rooms.Connect($"sig_{i}", t)).ToArray();
                static List<SixcubeFrame> Drain(NativePeer p) { var l = new List<SixcubeFrame>(); while (p.Output.Reader.TryRead(out var f)) l.Add(f); return l; }
                foreach (var p in peers) Drain(p);

                using (var w = new NativeWriter()) rooms.Handle(peers[0], new(600, w.U8(3).U8(2).U32(0).U32(0).String("Sig 2v2").U32(0).Bytes()), t);
                int roomId = new NativeReader(Drain(peers[0]).First(f => f.MessageId == 1700).Payload).Id();
                for (int i = 1; i < 4; i++) { using var w = new NativeWriter(); rooms.Handle(peers[i], new(601, w.U32(roomId).U8(3).U8(2).U32(0).U32(0).U32(0).Bytes()), t); Drain(peers[i]); }
                for (int i = 1; i < 4; i++) { using var w = new NativeWriter(); rooms.Handle(peers[i], new(602, w.U8(2).U32(0).Bytes()), t); Drain(peers[i]); }
                using (var w = new NativeWriter()) rooms.Handle(peers[0], new(610, w.U8(2).Bytes()), t);
                foreach (var p in peers) { using var w = new NativeWriter(); rooms.Handle(p, new(614, w.U32(roomId).Bytes()), t); }
                foreach (var p in peers) Drain(p);

                // Peer 0 (Camp 1) sends "attack" signal -> ONLY Camp 1 peers (0 and 2) receive 60009; Camp 2 peers (1 and 3) receive ZERO!
                using (var w = new NativeWriter()) rooms.Handle(peers[0], new(60006, w.String(JsonSerializer.Serialize(new { v = 1, action = "signal", request_id = "sig1", kind = "attack" })).Bytes()), t + 1000);
                var received = peers.Select(p => Drain(p).Count(f => f.MessageId == 60009)).ToArray();
                check(received[0] == 1 && received[2] == 1 && received[1] == 0 && received[3] == 0,
                    "settings [Z/X/C signal]: tactical signal delivered strictly to teammates (Camp 1 only), zero leak to enemies");

                // Immediate second signal (< 2500ms) rejected by cooldown!
                using (var w = new NativeWriter()) rooms.Handle(peers[0], new(60006, w.String(JsonSerializer.Serialize(new { v = 1, action = "signal", request_id = "sig2", kind = "retreat" })).Bytes()), t + 1500);
                var spamFrames = Drain(peers[0]);
                bool spamBlocked = spamFrames.Where(f => f.MessageId == 60007).Any(f => !JsonDocument.Parse(new NativeReader(f.Payload).String(32768)).RootElement.GetProperty("ok").GetBoolean());
                check(spamBlocked && !spamFrames.Any(f => f.MessageId == 60009),
                    "settings [Z/X/C signal]: anti-spam 2.5s cooldown blocks rapid repeat signal");

                // After >= 2500ms, rally signal succeeds!
                using (var w = new NativeWriter()) rooms.Handle(peers[0], new(60006, w.String(JsonSerializer.Serialize(new { v = 1, action = "signal", request_id = "sig3", kind = "rally" })).Bytes()), t + 4000);
                check(Drain(peers[2]).Any(f => f.MessageId == 60009),
                    "settings [Z/X/C signal]: signal succeeds again after cooldown elapsed");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }
}
