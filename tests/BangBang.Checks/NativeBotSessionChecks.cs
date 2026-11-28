using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class NativeBotSessionChecks
{
    private sealed class MemoryProfiles(
        IReadOnlyDictionary<string, PlayerProfileSnapshot> rows)
        : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => rows[username];

        public IReadOnlyList<NativeNotification>? Receipt(
            string username, string operationId) => null;

        public ProfileCommandResult Execute(
            string username, ProfileCommand request, string fingerprint,
            Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) =>
            throw new InvalidOperationException(
                "Không ghi tài khoản trong kiểm tra bot.");
    }

    private sealed class TrialMaps : ISourceMaps
    {
        public IReadOnlyList<int> Ids { get; } = new[] { 19 };

        public SourceMapDefinition Get(int id)
        {
            if (id != 19)
                throw new KeyNotFoundException();

            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(180, 600) },
                [2] = new[] { new MapPoint(420, 600) }
            };

            return new(
                19, 2400, 1200, new(36, 36, 2364, 1164),
                [], [], [], spawns, spawns,
                new([], [], [], []));
        }
    }

    private static bool Rejects<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (T)
        {
            return true;
        }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        const long hostId = 30000001;
        const long botId = 88900001;

        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));

        var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(
            tables, new CrystalRules(tables), new HelperRules(tables));

        var maps = new TrialMaps();

        OwnedTank Tank(int id) => new()
        {
            Uuid = "session-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "Bot session host",
            SelectedTankId = owned.TankId,
            Tanks = [owned],
            BotSetup = new()
            {
                Mode = "pk_robo",
                Allies = [],
                Enemies = [6],
                EnemyTankIds = [10000077]
            }
        };

        // Chuẩn hóa container rỗng trước khi chụp đối chiếu hồ sơ.
        // ValidateBoard hiện đọc kho tinh thể qua Bag(10).
        state.Bag(10);

        var profile = new PlayerProfileSnapshot(
            hostId, "bot_session_host", state);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = profile
        };

        string savedProfile = JsonSerializer.Serialize(
            state, CatalogJson.Options);

        MatchRoom Room(int tank = 10000077, int map = 19)
        {
            var room = new MatchRoom(
                654321, "Bot session", map, 3, 2, hostId);

            room.Add(new(hostId, state.Name, 0, owned, 1), 1);
            room.Add(new(botId, "Bot", 0, Tank(tank), 2, Bot: true), 2);
            return room;
        }

        foreach (int tank in new[] { 10000077, 10000064 })
        {
            var room = Room(tank);
            NativeBattleSession.Preflight(room);

            check(true,
                $"bot session {tank}: accepted supported one-versus-one");

            room.Begin(hostId, 1000);
            room.Lock(hostId);

            var session = new NativeBattleSession(
                room, profiles, maps, data, builds, 1000);

            room.Start(1000);
            session.Advance(1100);

            check(!session.Running && session.World is null,
                $"bot session {tank}: tick cannot skip human loading");

            session.Loaded(hostId, 0, 99);

            check(Rejects<InvalidOperationException>(
                    () => session.Enter(hostId, 1100)),
                $"bot session {tank}: 99 percent cannot enter");

            check(Rejects<UnauthorizedAccessException>(
                    () => session.Loaded(botId, 0, 100)),
                $"bot session {tank}: no fake bot loading account");

            session.Loaded(hostId, 0, 100);
            var entered = session.Enter(hostId, 1200);
            var world = session.World!;
            check(world.MapTurretProjectileSpeedMultiplier == .65,
                "native battle uses the live map-turret speed balance");
            int humanActor = session.ActorId(hostId);

            int botActor = world.Actors.Single(actor =>
                !actor.Info.Human && actor.Info.Summon is null).Id;

            check(
                entered.SequenceEqual(new[] { hostId }) &&
                session.Accounts.SequenceEqual(new[] { hostId }) &&
                world.Actors.Count(actor => actor.Info.Summon is null) == 2,
                $"bot session {tank}: one real ACK starts both actors");

            check(Rejects<UnauthorizedAccessException>(
                    () => session.ActorId(botId)),
                $"bot session {tank}: bot has no network input identity");

            check(session.Entry(hostId).Count > 0,
                $"bot session {tank}: real entry packets are generated");

            bool cast = false;
            long begin = world.Now;

            for (int i = 1; i <= 100; i++)
            {
                session.Advance(begin + i * 50);

                cast |= world.Drain().Any(envelope =>
                    (envelope.Fact is SkillFact skill &&
                        skill.Owner == botActor) ||
                    (envelope.Fact is ProjectileFact shot &&
                        shot.Owner == botActor));
            }

            check(cast && world.Now == begin + 5000,
                $"bot session {tank}: session tick executes native bot skills");

            var beforeReconnect = world.Actor(humanActor)!.Hp;
            session.Reconnecting(hostId);

            check(Rejects<InvalidOperationException>(
                    () => session.Enter(hostId, world.Now)),
                $"bot session {tank}: reconnect needs fresh loading");

            session.Loaded(hostId, 0, 100);
            session.Enter(hostId, world.Now);

            check(
                ReferenceEquals(session.World, world) &&
                world.Actor(humanActor)!.Hp == beforeReconnect,
                $"bot session {tank}: reconnect preserves same world and health");

            session.Advance(world.Match!.Deadline);
            var result = world.Drain();

            check(
                world.Match.Finished &&
                result.Count(envelope =>
                    envelope.Fact is MatchResultFact) == 1 &&
                session.Entry(hostId).Any(frame =>
                    frame.MessageId == 1708),
                $"bot session {tank}: deadline commits and restores one real result");

            session.Advance(world.Now + 100);

            check(!world.Drain().Any(envelope =>
                    envelope.Fact is MatchResultFact),
                $"bot session {tank}: finished match does not settle twice");

            session.Stop();
            long stoppedAt = world.Now;
            session.Advance(stoppedAt + 1000);
            session.Stop();

            check(
                session.Closed &&
                !session.Running &&
                world.Now == stoppedAt &&
                Rejects<InvalidOperationException>(
                    () => session.Loaded(hostId, 0, 100)),
                $"bot session {tank}: stop is idempotent and closes old loading");

            room.End();
            long nextAt = stoppedAt + 2000;
            room.Begin(hostId, nextAt);
            room.Lock(hostId);

            var next = new NativeBattleSession(
                room, profiles, maps, data, builds, nextAt);

            room.Start(nextAt);

            check(
                !next.Running &&
                Rejects<InvalidOperationException>(
                    () => next.Enter(hostId, nextAt)),
                $"bot session {tank}: next battle cannot reuse previous ACK");

            next.Loaded(hostId, 0, 100);
            next.Enter(hostId, nextAt);

            check(
                !ReferenceEquals(next.World, world) &&
                next.World!.Match?.Finished == false &&
                next.World.Actors.Where(actor => actor.Info.Summon is null)
                    .All(actor => actor.Hp == actor.MaxHp),
                $"bot session {tank}: next battle creates fresh actors without restart");

            next.Stop();
        }

        var wrongMap = Room(map: 101);

        check(Rejects<InvalidOperationException>(() =>
                NativeBattleSession.Preflight(wrongMap)),
            "bot guard: unaccepted bot map remains rejected");

        var wrongLevel = Room();
        wrongLevel.Seat(botId).Player.Tank.Level = 5;

        check(Rejects<InvalidOperationException>(() =>
                NativeBattleSession.Preflight(wrongLevel)),
            "bot guard: unaccepted bot level remains rejected");

        var wrongPolicy = Room();
        wrongPolicy.Policies["2"] = "elite_v1";

        check(Rejects<InvalidOperationException>(() =>
                NativeBattleSession.Preflight(wrongPolicy)),
            "bot guard: elite policy is not silently replaced by legacy");

        var wrongBot = Room();
        wrongBot.Seat(botId).Player.Tank.TankId = 99999999;

        check(Rejects<InvalidOperationException>(() =>
                NativeBattleSession.Preflight(wrongBot)),
            "bot guard: unsupported bot tank remains rejected");

        var anyHumanRoom = Room();
        var gundamOwned = Tank(10000019);
        anyHumanRoom.Seat(hostId).Player =
            anyHumanRoom.Seat(hostId).Player with
            {
                Tank = gundamOwned
            };

        NativeBattleSession.Preflight(anyHumanRoom);

        var anyHumanState = new PlayerState
        {
            Name = "Any human host",
            SelectedTankId = gundamOwned.TankId,
            Tanks = [gundamOwned]
        };
        anyHumanState.Bag(10);

        var anyHumanProfiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "any_human_host", anyHumanState)
        };

        var anyHumanSession = new NativeBattleSession(
            anyHumanRoom, anyHumanProfiles, maps, data, builds, 1000);
        anyHumanSession.Loaded(hostId, 0, 100);
        anyHumanSession.Enter(hostId, 1000);
        anyHumanSession.Advance(1500);

        check(
            anyHumanSession.World is not null &&
            anyHumanSession.World.Actors.Any(actor =>
                actor.Info.Human && actor.Info.TankId == 10000019),
            "bot session: human can play any supported kit against bot");

        anyHumanSession.Stop();

        var realMaps = new SourceMaps(
            Path.Combine(root, "client/reference/battle-maps-source.json"),
            tables);

        var realRoom = Room();
        var realSession = new NativeBattleSession(
            realRoom, profiles, realMaps, data, builds, 1000);

        realSession.Loaded(hostId, 0, 100);
        realSession.Enter(hostId, 1000);
        realSession.Advance(1500);

        check(
            realSession.World!.Actors.Count > 2 &&
            realSession.World.Actors.Count(actor =>
                actor.Info.Summon is null) == 2,
            "bot session: full authored Robo NPCs coexist with one player bot");

        realSession.Stop();

        var records = new Dictionary<string, PlayerProfileSnapshot>
        {
            [profile.Username] = profile
        };

        var hub = new NativeRooms(
            new MemoryProfiles(records),
            new FileCatalog(Path.Combine(root, "content/catalog.json")),
            tables, maps, data, builds);

        long now = 1000;
        var peer = hub.Connect(profile.Username, now);

        SixcubeFrame[] Read()
        {
            var frames = new List<SixcubeFrame>();

            while (peer.Output.Reader.TryRead(out var frame))
                frames.Add(frame);

            return frames.ToArray();
        }

        void Send(ushort message, Action<NativeWriter> body)
        {
            using var writer = new NativeWriter();
            body(writer);
            hub.Handle(peer, new(message, writer.Bytes()), now);
        }

        int Start()
        {
            Read();

            Send(600, writer => writer.U8(1).U8(3).U32(19).U32(0)
                .String("Bot room cycle").U32(0));

            int scene = new NativeReader(Read().Single(
                frame => frame.MessageId == 1700).Payload).Id();

            Send(610, writer => writer.U8(2));
            Read();

            Send(614, writer => writer.U32(scene));
            var start = Read();

            check(!start.Any(frame => frame.MessageId == 1501),
                "bot hub: sole human can lock selection and start");

            Send(605, writer => writer.U32(scene)
                .U32(peer.Id).U32(0).U32(100));

            Read();
            Send(552, writer => writer.U32(scene));
            var entry = Read();

            check(
                entry.Any(frame => frame.MessageId == 1586) &&
                entry.Any(frame =>
                    frame.MessageId == 1551 &&
                    new NativeReader(frame.Payload).U16() == 1) &&
                !entry.Any(frame => frame.MessageId == 1501),
                "bot hub: native human loading enters real bot scene");

            return scene;
        }

        for (int cycle = 0; cycle < 2; cycle++)
        {
            Start();
            now += SourcePkRules.For(19).Seconds * 1000L;

            hub.Tick(now, error =>
                throw new Exception("Bot room tick failed", error));

            check(Read().Any(frame => frame.MessageId == 1708),
                $"bot hub cycle {cycle}: committed result reaches real peer");

            Send(613, _ => { });

            check(
                Read().Any(frame => frame.MessageId == 1017) &&
                !hub.Presence(profile.Username).InRoom,
                $"bot hub cycle {cycle}: result exit releases room without restart");

            now += 1000;
        }

        int activeScene = Start();
        now += 100;
        hub.Tick(now);
        Read();

        Send(509, writer => writer.U32(activeScene));

        check(!hub.Presence(profile.Username).InRoom,
            "bot hub: explicit scene leave releases active bot match");

        Read();
        Start();
        hub.Logout(profile.Username);

        check(!hub.Presence(profile.Username).InRoom,
            "bot hub: logout also releases active bot match");

        check(
            JsonSerializer.Serialize(state, CatalogJson.Options) == savedProfile,
            "bot session: profile inventory currency and setup remain unchanged");
    }
}