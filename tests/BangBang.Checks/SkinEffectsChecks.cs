using System.Buffers.Binary;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class SkinEffectsChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var html5 = Path.Combine(root, "client", "www", "html5");
        var skinEffectsPath = Path.Combine(root, "content", "skin-effects.json");
        var visuals = new PresentationCatalog(html5, skinEffectsPath);

        check(visuals.SupportedSkinExternalCount == 323, "skin effects: supports all 323/323 ready skins matching Python (m8 + m81314 + m81333/34/35)");
        check(visuals.SkinEffectCount == 101, "skin effects: loads all 101 verified skin effect maps");
        check(
            visuals.SkinEffects(10000094, 10689) is { } lac &&
            lac.Skill[387100] == 609100 &&
            lac.Buff[387101] == 609101 &&
            lac.Scene[387401] == 609401,
            "skin effects: Lac Long Quan 10689 map matches source");
        check(
            visuals.SkinEffects(10000079, 10651) is { } hai &&
            hai.Skill[353100] == 477100 &&
            hai.Skill[353201] == 477201 &&
            hai.Buff[353401] == 477401 &&
            hai.Scene[353801] == 477801 &&
            hai.Npc[353201] == 477201,
            "skin effects: Hai Linh 10651 map matches source including NPC water wall");
        check(
            visuals.SkinEffects(10000008, 10142)?.Skill[303100] == 403100 &&
            visuals.SkinEffects(10000038, 10380)?.Skill[312100] == 923100 &&
            visuals.SkinEffects(10000040, 10400)?.Skill[314100] == 914100 &&
            visuals.SkinEffects(10000051, 10636)?.Skill[326100] == 462100 &&
            visuals.SkinEffects(10000074, 3007415)?.Skill[348100] == 648100,
            "skin effects: Spider 10142, Ghost 10380, Wolf 10400, Druid 10636, Fire 3007415 present");
        check(
            visuals.SkinEffects(10000077, 10689) is null &&
            visuals.SkinEffects(10000079, 0) is null,
            "skin effects: mismatched tank/external pair returns null");

        var tables = new SourceTables(Path.Combine(root, "content", "templates"));
        var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);

        // Verify NativeBattleParticipants forwards human ExternalId and keeps bot ExternalId = 0.
        var humanTank = new OwnedTank { Uuid = "skin-h1", TankId = 10000079, Level = 6, ExternalId = 10651 };
        var botTank = new OwnedTank { Uuid = "skin-b1", TankId = 10000094, Level = 6, ExternalId = 10689 };
        var playerState = new PlayerState { Name = "SkinTester", SelectedTankId = humanTank.TankId, Tanks = [humanTank] };
        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [50001] = new(50001, "skin_tester", playerState)
        };
        var room = new MatchRoom(910001, "Skin Test", 19, 3, 2, 50001);
        room.Add(new(50001, "SkinTester", 0, humanTank, 1), 1);
        room.Add(new(88990001, "BotLac", 0, botTank, 2, Bot: true), 2);
        var session = new NativeBattleSession(room, profiles, maps, data, builds, 1000);
        session.Loaded(50001, 0, 100);
        session.Enter(50001, 1000);
        var world = session.World!;
        int humanId = session.ActorId(50001);
        var humanActor = world.Actor(humanId)!;
        var botActor = world.Actors.Single(a => !a.Info.Human && a.Info.Summon is null);
        int botId = botActor.Id;

        check(
            humanActor.Info.ExternalId == 10651 && botActor.Info.ExternalId == 0,
            "skin effects: human actor carries equipped ExternalId while bot keeps 0");
        check(
            humanActor.Kit.Status(0, world.Now).Skill == 353100,
            "skin effects: combat arena retains base skill IDs");

        // 1550 Entry: human self skills translated to Hai Linh 10651 IDs.
        var entryFrames = session.Entry(50001, visuals);
        var selfFrame = entryFrames.Single(f => f.MessageId == 1550);
        var selfSkillIds = ReadSelfSkills(selfFrame.Payload);
        check(
            selfSkillIds.Contains(477100) && selfSkillIds.Contains(477201) && !selfSkillIds.Contains(353100),
            "skin effects: 1550 Entry translates human skills (353100->477100, 353201->477201)");

        // ForViewer synthetic fact batch covering 1564 (fire/skill), 1558 (buff by caster),
        // 1556 (npc + scene + object buff), 1572 (cooldown), 1579 (slot change), 1583 (interrupt),
        // owned NPC inheritance, and bot non-translation.
        var pos = humanActor.PositionAt(world.Now);
        const uint npcObjId = 0x50000123;
        var facts = new BattleFactEnvelope[]
        {
            new(new ProjectileFact(1001, humanId, 353100, pos, new(pos.X + 120, pos.Y), 600)),
            new(new SkillFact(humanId, 353201, pos, new(pos.X + 80, pos.Y), 0, 0)),
            new(new BuffAddedFact(botId, 353401, 2001, 1, humanId, 3000)),       // caster = human -> translate
            new(new BuffAddedFact(humanId, 353401, 2002, 1, botId, 3000)),       // caster = bot -> do NOT translate
            new(new ObjectAddedFact(npcObjId, humanId, 353201, pos, 1, Hp: 100, MaxHp: 100, Buffs: [new SourceObjectBuff(353300, 3001)])),
            new(new ObjectAddedFact(0x50000124, humanId, 353801, pos, 1, Hp: 100, MaxHp: 100)),
            new(new ProjectileFact(1002, unchecked((int)npcObjId), 353100, pos, new(pos.X + 120, pos.Y), 600)), // owned NPC inherits
            new(new ProjectileFact(1003, botId, 387100, pos, new(pos.X + 120, pos.Y), 600)), // bot never translates
            new(new CooldownFact(humanId, new SkillStatus(353201, 1, 0, world.Now + 5000, 0), Changed: false)),
            new(new CooldownFact(humanId, new SkillStatus(353201, 1, 1, 0, 0), Changed: true)),
            new(new InterruptFact(humanId, 353301)),
        };

        var frames = NativeBattlePresentation.ForViewer(world, humanId, room.Id, facts, visuals);

        var sceneFrames = frames.Where(f => f.MessageId == 1564).ToArray();
        var fireTemplates = sceneFrames.SelectMany(f => ReadSceneFireTemplates(f.Payload)).ToArray();
        var skillTemplates = sceneFrames.SelectMany(f => ReadSceneSkillTemplates(f.Payload)).ToArray();
        check(
            fireTemplates.SequenceEqual([477100, 477100, 387100]),
            "skin effects: 1564 translates human fire, owned NPC fire, and leaves bot fire base");
        check(
            skillTemplates.SequenceEqual([477201]),
            "skin effects: 1564 translates human skill cast (353201->477201)");

        var buffFrames = frames.Where(f => f.MessageId == 1558).ToArray();
        check(
            buffFrames.Length == 2 &&
            BinaryPrimitives.ReadInt32LittleEndian(buffFrames[0].Payload.AsSpan(4, 4)) == 477401 &&
            BinaryPrimitives.ReadInt32LittleEndian(buffFrames[1].Payload.AsSpan(4, 4)) == 353401,
            "skin effects: 1558 translates buff by caster, not recipient");

        var objFrames = frames.Where(f => f.MessageId == 1556).ToArray();
        check(
            objFrames.Length == 2 &&
            BinaryPrimitives.ReadInt32LittleEndian(objFrames[0].Payload.AsSpan(8, 4)) == 477201 &&
            BinaryPrimitives.ReadInt32LittleEndian(objFrames[0].Payload.AsSpan(35, 4)) == 477300 &&
            BinaryPrimitives.ReadInt32LittleEndian(objFrames[1].Payload.AsSpan(8, 4)) == 477801,
            "skin effects: 1556 translates NPC template, scene template, and object buff");

        var cdFrame = frames.Single(f => f.MessageId == 1572);
        var propsFrame = frames.Single(f => f.MessageId == 1579);
        var intFrame = frames.Single(f => f.MessageId == 1583);
        check(
            BinaryPrimitives.ReadInt32LittleEndian(cdFrame.Payload.AsSpan(0, 4)) == 477201 &&
            BinaryPrimitives.ReadInt32LittleEndian(propsFrame.Payload.AsSpan(0, 4)) == 477201 &&
            BinaryPrimitives.ReadInt32LittleEndian(intFrame.Payload.AsSpan(4, 4)) == 477301,
            "skin effects: 1572 cooldown, 1579 slot change, and 1583 interrupt translate skill IDs");
    }

    private static int[] ReadSelfSkills(byte[] body)
    {
        // TankInfo: 22 fixed bytes + u16 nameLen + name + u16 buffCount + buffCount*13 + 20 fixed bytes + 4 (interval/speed) + u16 skillCount + skillCount*22
        int pos = 22;
        int nameLen = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2 + nameLen;
        int buffCount = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2 + buffCount * 13 + 20 + 4;
        int skillCount = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2;
        var ids = new int[skillCount];
        for (int i = 0; i < skillCount; i++)
        {
            ids[i] = BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(pos, 4));
            pos += 22;
        }
        return ids;
    }

    private static int[] ReadSceneFireTemplates(byte[] body)
    {
        int pos = 0;
        int moves = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2 + moves * 12;
        int fires = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2;
        var ids = new int[fires];
        for (int i = 0; i < fires; i++)
        {
            ids[i] = BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(pos + 18, 4));
            pos += 22;
        }
        return ids;
    }

    private static int[] ReadSceneSkillTemplates(byte[] body)
    {
        int pos = 0;
        int moves = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2 + moves * 12;
        int fires = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2 + fires * 22;
        int skills = BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(pos, 2));
        pos += 2;
        var ids = new int[skills];
        for (int i = 0; i < skills; i++)
        {
            ids[i] = BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(pos + 8, 4));
            pos += 22;
        }
        return ids;
    }
}
