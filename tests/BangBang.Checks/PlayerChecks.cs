using System.Text.Json;
using System.Text.Json.Nodes;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PlayerChecks
{
    public static async Task Run(string root, Action<bool, string> check, Npgsql.NpgsqlDataSource? postgres = null)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates"));
        var catalog = new FileCatalog(Path.Combine(root, "content", "catalog.json"));
        var visuals = new PresentationCatalog(Path.Combine(root, "client", "www", "html5"));
        var crystals = new CrystalRules(tables);
        var shopCatalog = new SourceShopCatalog(Path.Combine(root, "client", "reference", "normal-shop-source.json"));
        var shopRules = new ShopRules(shopCatalog, tables);
        using var golden = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-outside-golden.json")));
        var vectors = golden.RootElement.GetProperty("wire");
        var state = new PlayerState { SelectedTankId = 10000064 };
        var tank = new OwnedTank { Uuid = "test-char-tank", TankId = 10000064, Level = 6, Exp = 12, StrengthenLevel = 3, ExternalId = 463, CrystalSchemeId = 2, HaloId = 5500002 };
        var itemRows = vectors.EnumerateArray().Where(v => v.GetProperty("name").GetString()!.StartsWith("inventory-item-", StringComparison.Ordinal)).ToArray();
        var items = itemRows.Select(v =>
        {
            var x = v.GetProperty("input");
            return new BagItem
            {
                Uuid = x.GetProperty("uuid").GetString()!,
                TemplateId = x.GetProperty("template_id").GetInt32(),
                Count = x.GetProperty("count").GetInt32(),
                LifeTime = x.GetProperty("life_time").GetUInt32(),
                ExtFlag = x.GetProperty("ext_flag").GetUInt32(),
                Level = x.GetProperty("level").GetByte(),
                UpgradeLevel = x.GetProperty("up_level").GetByte(),
                Exp = x.GetProperty("exp").GetInt32(),
                Rank = x.GetProperty("rank").GetByte(),
                UpgradeCost = x.GetProperty("up_cost").GetInt32(),
                RankCost = x.GetProperty("rank_cost").GetInt32(),
                CreateTime = x.GetProperty("create_time").GetUInt32(),
                SlotNo = x.GetProperty("slot_no").GetInt16()
            };
        }).ToList();
        for (int i = 0; i < items.Count; i++)
        { using var w = new NativeWriter(); ProfileWire.WriteItem(w, items[i]); check(Convert.ToHexStringLower(w.Bytes()) == itemRows[i].GetProperty("bytes").GetString(), "Python golden item ABI " + i); }
        using (var w = new NativeWriter())
        {
            ProfileWire.WriteTank(w, state, tank);
            check(Convert.ToHexStringLower(w.Bytes()) == vectors.EnumerateArray().Single(v => v.GetProperty("name").GetString() == "tank-instance").GetProperty("bytes").GetString(), "Python golden tank ABI");
        }
        state.Bags[10] = items;
        check(Convert.ToHexStringLower(Convert.FromBase64String(ProfileWire.Bags(state).Single().Payload)) == vectors.EnumerateArray().Single(v => v.GetProperty("name").GetString() == "inventory-list").GetProperty("bytes").GetString(), "Python golden full inventory ABI");
        state.Boards[1].Name = "Tấn công"; state.Boards[2].Name = "Test"; state.Boards[2].Items[0] = 5610101;
        foreach (var packet in ProfileWire.Boards(state))
            check(Convert.ToHexStringLower(Convert.FromBase64String(packet.Payload)) == vectors.EnumerateArray().Single(v => v.GetProperty("name").GetString() == "boards-" + packet.MessageId).GetProperty("bytes").GetString(), "Python golden crystal boards " + packet.MessageId);
        check(Convert.ToHexStringLower(Convert.FromBase64String(ProfileWire.Award([5610101, 5610101, 5610105], 19).Payload)) == vectors.EnumerateArray().Single(v => v.GetProperty("name").GetString() == "award-duplicates").GetProperty("bytes").GetString(), "Python golden duplicate craft award ABI");
        foreach (var entry in golden.RootElement.GetProperty("boxes").EnumerateArray())
        {
            string id = entry.GetProperty("itemId").GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture);
            var box = (JsonObject)shopCatalog.Source["boxes"]![id]!;
            var actual = ShopRules.Outcomes(box);
            var expected = entry.GetProperty("outcomes");
            check(actual.Count == expected.GetArrayLength() && actual.Select((r, i) => r.Outcome == expected[i].GetProperty("name").GetString()
                && CanonicalJson.Text(r.Rewards) == CanonicalJson.Text(JsonNode.Parse(expected[i].GetProperty("rewards").GetRawText()))).All(v => v), "Python golden box branches " + id);
        }
        var cost = GarageRules.Costs(new SourceRow(new Dictionary<string, string> { ["nItemId1"] = "1", ["iItemCount1"] = "5", ["nItemId2"] = "1", ["iItemCount2"] = "2" }));
        check(cost.Count == 1 && cost[1] == 7, "source upgrade recipe merges repeated material IDs");
        string temp = Path.Combine(root, ".run", "player-check-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
        try
        {
            string db = Path.Combine(temp, "accounts.sqlite3"); IAccountRepository repo;
            if (postgres is null) { var sqlite = new SqliteAccounts(db); sqlite.Initialize(); repo = sqlite; }
            else { PostgresDatabase.Initialize(postgres); repo = new PostgresAccounts(postgres); }
            var accounts = new AccountService(repo, new PasswordService(), catalog);
            await accounts.RegisterAsync("player", "Local-test-only-723", default); await accounts.RegisterAsync("other", "Local-test-only-723", default);
            TransactionalPlayerProfiles store;
            if (postgres is null) { var sqlite = new SqlitePlayerProfiles(db,catalog,tables); sqlite.Initialize(); store=sqlite; }
            else store=new PostgresPlayerProfiles(postgres,catalog,tables); var commands = new PlayerProfileCommands(store, tables, visuals, crystals, new HelperRules(tables));
            var initial = store.Get("player"); check(initial.State.Tanks.Count == 91 && initial.State.Currency.All(c => c == 0), "new C# profile persists explicit lv6 test roster without copying captured wallet");
            var grant = store.GrantTestCurrency("player", "test-grant", 100000, 1000000, 100000);
            var again = store.GrantTestCurrency("player", "test-grant", 100000, 1000000, 100000);
            check(again.State.Currency.SequenceEqual(grant.State.Currency) && again.State.Revision == grant.State.Revision, "currency grant is durable and idempotent");
            check(store.Get("other").State.Currency.All(c => c == 0), "grant scoped to one account");
            ProfileCommand Make(ushort mid, Action<NativeWriter> write)
            { using var w = new NativeWriter(); write(w); return new(store.Get("player").State.Revision, Guid.NewGuid().ToString("N"), mid, Convert.ToBase64String(w.Bytes())); }
            var flagCommand = Make(79, w => w.U32(123)); var flagResult = commands.Execute("player", flagCommand);
            check(flagResult.Profile.State.SettingFlag == 123 && flagResult.Notifications.Single().MessageId == 1036, "native setting flags persist before acknowledgement");
            check(commands.Execute("player", flagCommand).Replayed && store.Get("player").State.Revision == flagResult.Profile.State.Revision, "identical command retry cannot apply twice");
            bool stale = false; try { commands.Execute("player", flagCommand with { OperationId = Guid.NewGuid().ToString("N") }); } catch (StaleProfileException) { stale = true; }
            check(stale, "stale concurrent profile mutation rejected");
            commands.Execute("player", Make(88, w => w.String("{\"skillSlot\":[],\"keyBoardSet\":[]}")));
            check(((JsonArray)store.Get("player").State.Options["skillSlot"]!).Count == 0, "explicit no-quick-cast setting survives reload");
            string uuid = store.Get("player").State.Tanks.Single(t => t.TankId == 10000064).Uuid;
            commands.Execute("player", Make(200, w => w.String(uuid)));
            check((await repo.GetProfileAsync("player", default)).SelectedTankId == 10000064, "native primary selection and legacy profile commit together");
            bool foreign = false;
            using (var w = new NativeWriter())
            {
                w.String(uuid);
                try { commands.Execute("other", new(store.Get("other").State.Revision, "foreign-tank", 200, Convert.ToBase64String(w.Bytes()))); }
                catch (ArgumentException) { foreign = true; }
            }
            check(foreign && store.Get("other").State.SelectedTankId != 10000064, "valid foreign tank UUID cannot mutate another owner profile");
            int before = store.Get("player").State.Currency[2];
            commands.Execute("player", Make(430, w => w.U32(6))); var crafted = store.Get("player");
            check(crafted.State.Currency[2] == before - 40 && crafted.State.CrystalRolls[0] == 5 && crafted.State.Bag(10).Sum(i => i.Count) == 5, "crystal five-pack commits source price, five rewards and guaranteed-roll counter");
            var replayCraft = Make(430, w => w.U32(5)); var firstCraft = commands.Execute("player", replayCraft); commands.Execute("player", replayCraft);
            check(store.Get("player").State.CrystalRolls[0] == firstCraft.Profile.State.CrystalRolls[0], "lost craft acknowledgement cannot charge/reroll twice");
            var outsider = store.Get("other"); bool noMoney = false;
            try { using var w = new NativeWriter(); w.U32(5); commands.Execute("other", new(outsider.State.Revision, "no-money", 430, Convert.ToBase64String(w.Bytes()))); } catch (ArgumentException) { noMoney = true; }
            check(noMoney && store.Get("other").State.Revision == outsider.State.Revision && store.Get("other").State.Bag(10).Count == 0, "failed craft rolls back wallet, rewards and counters");
            var saveEmpty = Make(424, w => { w.U32(1); for (int i = 0; i < 30; i++) w.U32(0); }); commands.Execute("player", saveEmpty);
            check(store.Get("player").State.Boards[1].Items.All(i => i == 0), "native board saves exactly 30 server-validated slots");
            bool invalidBoard = false; try { commands.Execute("player", Make(424, w => { w.U32(1); for (int i = 0; i < 30; i++) w.U32(999); })); } catch (ArgumentException) { invalidBoard = true; }
            check(invalidBoard && store.Get("player").State.Boards[1].Items.All(i => i == 0), "invalid crystal board leaves previous board intact");
            var starter = store.Get("player").State.Bag(5).Single(i => i.TemplateId == 4440004);
            var starterChip = store.Get("player").State.Bag(3).Single(i => i.TemplateId == 3700002);
            check(starter.Level == 1 && starterChip.Count == 10 && store.Get("player").State.HelperStarterReceived, "source helper starter and ten chips granted exactly once");
            commands.Execute("player", Make(166, w => w.String(starter.Uuid)));
            check(store.Get("player").State.ActiveCompanionUuid == starter.Uuid, "source helper equip persists");
            var feed = Make(156, w => w.I16(starter.SlotNo).I32(starterChip.SlotNo));
            commands.Execute("player", feed); commands.Execute("player", feed);
            var fed = store.Get("player").State;
            check(fed.Bag(3).Single(i => i.TemplateId == 3700002).Count == 9 && fed.Bag(5).Single(i => i.Uuid == starter.Uuid).Exp >= 0,
                "helper feed consumes one source chip and retry cannot consume two");
            commands.Execute("player", Make(166, w => w.String(starter.Uuid)));
            check(store.Get("player").State.ActiveCompanionUuid == "", "source helper toggle unequips");
            var cosmetic = visuals.Cosmetics.First(o => o.Container == 4); int silverBefore = store.Get("player").State.Currency[1];
            var purchase = Make(250, w => w.I32(1).U32(cosmetic.GoodsId).U32(2).I32(100).I32(1).U16(1).U32(2).I32(100));
            commands.Execute("player", purchase); commands.Execute("player", purchase);
            var bought = store.Get("player").State.Bag(4).Single(i => i.TemplateId == cosmetic.ItemId);
            check(store.Get("player").State.Currency[1] == silverBefore - 100 && bought.Count == 1, "cosmetic purchase source price and retry receipt");
            commands.Execute("player", Make(153, w => w.U32(4).I16(bought.SlotNo).String("").I32(1).U8(0)));
            check(store.Get("player").State.AvatarId == cosmetic.ItemId && (store.Get("player").State.Bag(4).Single().ExtFlag & 32) != 0,
                "owned avatar selection and equipped flag persist together");
            bool duplicateCosmetic = false; try { commands.Execute("player", Make(250, w => w.I32(1).U32(cosmetic.GoodsId).U32(2).I32(100).I32(1).U16(1).U32(2).I32(100))); }
            catch (ArgumentException) { duplicateCosmetic = true; }
            check(duplicateCosmetic && store.Get("player").State.Currency[1] == silverBefore - 100, "duplicate permanent cosmetic cannot charge again");
            bool forgedPrice = false; try { commands.Execute("player", Make(250, w => w.I32(1).U32(cosmetic.GoodsId).U32(2).I32(1).I32(1).U16(1).U32(2).I32(1))); }
            catch (ArgumentException) { forgedPrice = true; }
            check(forgedPrice, "client cannot lower native cosmetic price");
            int plannedOffers = 0; var previewWallet = new PlayerState(); previewWallet.Currency = [2000000000, 2000000000, 2000000000, 0, 0, 0];
            foreach (JsonObject offer in ((JsonArray)shopCatalog.Source["offers"]!).Cast<JsonObject>())
                foreach (JsonObject payment in ((JsonArray)offer["payments"]!).Cast<JsonObject>())
                {
                    var buy = new JsonObject { ["kind"] = "buy", ["goods_id"] = offer["goodsId"]!.DeepClone(), ["payment"] = payment["key"]!.DeepClone(), ["quantity"] = 1 };
                    var plan = shopRules.Plan(previewWallet, 100, buy, () => Guid.NewGuid().ToString("N"), 123);
                    if (plan.Outcomes.Count != 1 || plan.Quote["total_price"]!.GetValue<int>() != payment["price"]!.GetValue<int>()) throw new Exception("Source offer price plan differs");
                    plannedOffers++;
                }
            check(plannedOffers >= 207 && previewWallet.Bags.Count == 0, "all 207 source shop offers and payment alternatives preflight without touching caller");
            int plannedBoxes = 0;
            foreach (var entry in (JsonObject)shopCatalog.Source["boxes"]!)
            {
                var box = (JsonObject)entry.Value!; int id = box["itemId"]!.GetValue<int>();
                var bag = new PlayerState(); bag.Bag(2).Add(new() {Uuid="box-fixture",TemplateId=id,Count=1,SlotNo=0,ExtFlag=1});
                var open = new JsonObject { ["kind"]="open_box",["item"]=new JsonObject { ["container"]=2,["uuid"]="box-fixture",["template_id"]=id,["count"]=1,["slot_no"]=0 } };
                var planned = shopRules.Plan(bag,100,open,()=>Guid.NewGuid().ToString("N"),123);
                if (planned.Outcomes.Any(o=>o.State.Bag(2).Any(i=>i.Uuid=="box-fixture")) || bag.Bag(2).Single().Count!=1)throw new Exception("Box consumption preflight changed source or missed consume");
                bag.Bag(2).Single().ExtFlag=2; bool protectedBox=false;
                try {shopRules.Plan(bag,100,open,()=>"never-consume-locked",123);}catch(ArgumentException){protectedBox=true;}
                if(!protectedBox||bag.Bag(2).Single().Count!=1)throw new Exception("Protected box must not be consumed");
                plannedBoxes++;
            }
            check(plannedBoxes==25,"all25source boxes preflight every reward branch, consume once and reject user-locked boxes");
            var service = new ShopTransactions(store, shopRules);
            JsonObject Shop(ProfileCommandResult result)
            { var n = result.Notifications.Single(n => n.MessageId == 60009); var r = new NativeReader(Convert.FromBase64String(n.Payload)); return (JsonObject)JsonNode.Parse(r.String(60000))!; }
            ProfileCommand ShopRequest(string action, string operation, JsonObject? intent = null, JsonNode? proof = null)
            {
                var request = new JsonObject { ["v"] = 1, ["request_id"] = Guid.NewGuid().ToString("N"), ["operation_id"] = operation, ["action"] = action };
                if (intent is not null) request["intent"] = intent.DeepClone(); if (proof is not null) request["proof"] = proof.DeepClone();
                using var w = new NativeWriter(); w.String(request.ToJsonString()); return new(store.Get("player").State.Revision, Guid.NewGuid().ToString("N"), 60008, Convert.ToBase64String(w.Bytes()));
            }
            var intent = new JsonObject { ["kind"] = "buy", ["goods_id"] = 998005119, ["payment"] = "primary", ["quantity"] = 2 };
            string op = Guid.NewGuid().ToString("N"); int funds = store.Get("player").State.Currency[2];
            var preview = Shop(service.Execute("player", "test-session", ShopRequest("preview", op, intent)));
            check(store.Get("player").State.Currency[2] == funds && preview["quote"]!["total_price"]!.GetValue<int>() == 200, "source-priced shop preview has no debit or item grant");
            var applied = Shop(service.Execute("player", "test-session", ShopRequest("apply", op, intent, preview["proof"])));
            var after = store.Get("player");
            check(after.State.Currency[2] == funds - 200 && after.State.Bag(3).Any(i => i.TemplateId == 3000148 && i.Count == 2), "shop purchase atomically debits exact source price and grants item");
            var retry = Shop(service.Execute("player", "test-session", ShopRequest("apply", op, intent, preview["proof"])));
            check(retry["duplicate"]!.GetValue<bool>() && store.Get("player").State.Currency[2] == funds - 200, "shop retry uses durable receipt without second purchase");
            var status = Shop(service.Execute("player", "test-session", ShopRequest("status", op)));
            check(status["status"]!.GetValue<string>() == "committed" && status["receipt"]!["operation_id"]!.GetValue<string>() == op, "shop status recovers committed result after lost acknowledgement");
            string staleOp = Guid.NewGuid().ToString("N"); var old = Shop(service.Execute("player", "test-session", ShopRequest("preview", staleOp, intent)));
            commands.Execute("player", Make(79, w => w.U32(456)));
            bool staleProof = false; try { service.Execute("player", "test-session", ShopRequest("apply", staleOp, intent, old["proof"])); } catch (ArgumentException) { staleProof = true; }
            check(staleProof && store.Get("player").State.Currency[2] == funds - 200, "stale shop quote cannot debit after profile changes");
            string sessionOp = Guid.NewGuid().ToString("N"); var sessionPreview = Shop(service.Execute("player", "old-session", ShopRequest("preview", sessionOp, intent)));
            bool sessionProof = false; try { service.Execute("player", "new-session", ShopRequest("apply", sessionOp, intent, sessionPreview["proof"])); } catch (ArgumentException) { sessionProof = true; }
            check(sessionProof, "shop proof bound to login session");
            var insufficient = new PlayerState(); bool broke = false;
            try { shopRules.Plan(insufficient, 100, intent, () => "fixture", 100); } catch (ArgumentException) { broke = true; }
            check(broke && insufficient.Bag(3).Count == 0 && insufficient.Currency.All(c => c == 0), "pure shop plan never changes caller on insufficient funds");
            var full = new PlayerState { GroceryCapacity = 1 }; full.Currency[2] = 1000;
            for (short i = 0; i < 135; i++) full.Bag(3).Add(new() { Uuid = "full-" + i, TemplateId = 999, SlotNo = i, Count = 1 });
            bool bagFull = false; try { shopRules.Plan(full, 100, intent, () => "fixture", 100); } catch (ArgumentException) { bagFull = true; }
            check(bagFull && full.Currency[2] == 1000 && full.Bag(3).Count == 135, "shop bag-full preflight preserves all funds/items");
            TransactionalPlayerProfiles reopened;
            if (postgres is null) { var sqlite = new SqlitePlayerProfiles(db,catalog,tables); sqlite.Initialize(); reopened=sqlite; }
            else reopened=new PostgresPlayerProfiles(postgres,catalog,tables);
            check(reopened.Get("player").State.Currency.SequenceEqual(store.Get("player").State.Currency) && reopened.Receipt("player", "shop/" + op) is not null,
                "wallet/items/shop receipts persist across repository restart");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            string expected = Path.Combine(root, ".run") + Path.DirectorySeparatorChar;
            if (!Path.GetFullPath(temp).StartsWith(expected, StringComparison.OrdinalIgnoreCase) || (File.GetAttributes(temp) & FileAttributes.ReparsePoint) != 0) throw new IOException("Unexpected test cleanup target.");
            Directory.Delete(temp, true);
        }
    }
}
