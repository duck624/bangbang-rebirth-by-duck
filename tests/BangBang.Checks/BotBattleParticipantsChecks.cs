using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotBattleParticipantsChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));

        var maps = new SourceMaps(
            Path.Combine(root, "client/reference/battle-maps-source.json"),
            tables);

        var builds = new FrozenBuildRules(
            tables,
            new CrystalRules(tables),
            new HelperRules(tables));

        const long hostId = 30000001;
        const long botId = 88900001;

        foreach (int botTankId in new[] { 10000077, 10000064 })
        {
            var hostTank = new OwnedTank
            {
                Uuid = "participants-host",
                TankId = 10000077,
                Level = 6
            };

            var botTank = new OwnedTank
            {
                Uuid = "participants-bot",
                TankId = botTankId,
                Level = 6
            };

            var state = new PlayerState
            {
                Name = "Test host",
                Tanks = [hostTank],
                SelectedTankId = hostTank.TankId,
                BotSetup = new()
                {
                    Allies = [],
                    Enemies = [6],
                    EnemyTankIds = [botTankId]
                }
            };

            var profiles = new Dictionary<long, PlayerProfileSnapshot>
            {
                [hostId] = new(hostId, "participants_host", state)
            };

            var room = new MatchRoom(
                123456, "Participants test", 19, 3, 2, hostId);

            room.Add(new(hostId, state.Name, 0, hostTank, 1), 1);
            room.Add(new(botId, "Test bot", 0, botTank, 2, true), 2);

            var participants = new NativeBattleParticipants(
                room, profiles, maps.Get(19), builds);

            var human = participants.Actors.Single(
                actor => actor.AccountId == hostId);

            var bot = participants.Actors.Single(
                actor => actor.AccountId == botId);

            check(
                participants.Actors.Count == 2 &&
                human.Human &&
                !bot.Human &&
                bot.TankId == botTankId,
                $"Bot{botTankId}: roster contains human and correct bot");

            check(
                bot.Summon is null &&
                bot.MapNpc is null &&
                bot.Camp == 2,
                $"Bot{botTankId}: bot is a tank, not a static NPC");

            check(
                profiles.Count == 1 &&
                participants.Accounts.SequenceEqual(new[] { hostId }),
                $"Bot{botTankId}: no fake profile or socket account");

            check(
                bot.Crystals is null && bot.Military is null,
                $"Bot{botTankId}: no copied human equipment");

            check(
                !participants.AllEntered,
                $"Bot{botTankId}: match does not start before human entry");

            participants.SetLoaded(hostId, 0, 99);

            check(
                Rejects<InvalidOperationException>(
                    () => participants.MarkEntered(hostId)),
                $"Bot{botTankId}: 99 percent cannot enter");

            check(
                Rejects<UnauthorizedAccessException>(
                    () => participants.SetLoaded(botId, 0, 100)),
                $"Bot{botTankId}: bot cannot impersonate a loading client");

            check(
                Rejects<UnauthorizedAccessException>(
                    () => { participants.ActorId(botId); }),
                $"Bot{botTankId}: bot cannot obtain human input binding");

            participants.SetLoaded(hostId, 0, 100);
            participants.MarkEntered(hostId);
            participants.MarkEntered(hostId);

            check(
                participants.AllEntered,
                $"Bot{botTankId}: one human entry is sufficient and idempotent");

            participants.Reconnecting(hostId);

            check(
                !participants.AllEntered &&
                !participants.HasEntered(hostId),
                $"Bot{botTankId}: reconnect clears old acknowledgement");

            check(
                Rejects<InvalidOperationException>(
                    () => participants.MarkEntered(hostId)),
                $"Bot{botTankId}: reconnect requires fresh loading");

            var next = new NativeBattleParticipants(
                room, profiles, maps.Get(19), builds);

            check(
                !next.AllEntered && !next.HasEntered(hostId),
                $"Bot{botTankId}: next match has no stale load state");

            NativeBattleSession.Preflight(room);

            check(
                true,
                $"Bot{botTankId}: accepted one-human Robo legacy scope");


            // Thêm người thật thứ hai để kiểm tra không đếm xác nhận trùng.
            const long guestId = 30000002;

            var guestTank = new OwnedTank
            {
                Uuid = "participants-guest",
                TankId = 10000064,
                Level = 6
            };

            var guestState = new PlayerState
            {
                Name = "Test guest",
                Tanks = [guestTank],
                SelectedTankId = guestTank.TankId
            };

            profiles[guestId] = new(
                guestId, "participants_guest", guestState);

            room.Add(new(
                guestId, guestState.Name, 0, guestTank, 3), 2);

            var twoHumans = new NativeBattleParticipants(
                room, profiles, maps.Get(19), builds);

            twoHumans.SetLoaded(hostId, 0, 100);
            twoHumans.MarkEntered(hostId);
            twoHumans.MarkEntered(hostId);

            check(
                !twoHumans.AllEntered,
                $"Bot{botTankId}: duplicate host entry cannot replace guest");

            twoHumans.SetLoaded(guestId, 0, 100);
            twoHumans.MarkEntered(guestId);

            check(
                twoHumans.AllEntered,
                $"Bot{botTankId}: waits for both real humans, never the bot");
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
}