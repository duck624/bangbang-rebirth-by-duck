namespace BangBang.Domain;

/// <summary>
/// Chính sách mục tiêu map PvP theo từng module nguồn (maya_map.goal, totem_objectives.goal).
/// Không đọc trực tiếp vị trí mục tiêu địch khi chưa được quan sát.
/// </summary>
public static class SourcePvpBotMapObjectives
{
    /// <summary>
    /// maya_map.goal: chỉ áp dụng khi thử thách 90s chưa xong và actor.Id % 3 == 0.
    /// Phe đi săn dùng vị trí đã quan sát hoặc điểm xuất phát gốc của Tù Trưởng địch;
    /// phe bảo vệ dùng vị trí thực của Tù Trưởng phe mình.
    /// </summary>
    public static SourcePvpBotCapturePlan? MayaGoal(
        SourceBattleArena arena,
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> observations)
    {
        if (arena.Map.Id != 1 ||
            arena.Match is not SourcePkController { Maya: { } maya } ||
            maya.Finished ||
            actor.Id % 3 != 0)
        {
            return null;
        }

        bool hunting = actor.Camp == maya.Hunter;
        int targetCamp = hunting ? 3 - actor.Camp : actor.Camp;

        var chief = arena.Actors.FirstOrDefault(candidate =>
            candidate.Info.Robot?.Role == SourceRobotRole.Chief &&
            candidate.Camp == targetCamp);

        if (chief is null)
            return null;

        MapPoint destination;

        if (hunting)
        {
            var seen = observations.FirstOrDefault(
                row => row.Id == chief.Id);

            destination = seen?.Position ?? chief.Info.Spawn;
        }
        else
        {
            destination = chief.Alive
                ? chief.PositionAt(arena.Now)
                : chief.Info.Spawn;
        }

        return new("maya_quest", destination);
    }

    /// <summary>
    /// totem_objectives.goal: vị trí và trạng thái sống/chết của Vật Tổ là công khai.
    /// Khi Vật Tổ địch còn sống thì tiến tới tấn công; đang chờ hồi sinh thì trả null để tuần tra.
    /// </summary>
    public static SourcePvpBotCapturePlan? TotemGoal(
        SourceBattleArena arena,
        SourceActorState actor)
    {
        if (arena.Map.Id != 18)
            return null;

        var target = arena.Actors.FirstOrDefault(candidate =>
            candidate.Info.Objective?.Kind == SourceObjectiveKind.Totem &&
            candidate.Camp != actor.Camp);

        return target is { Alive: true }
            ? new("totem", target.Info.Spawn)
            : null;
    }
    /// <summary>
    /// cow_objectives.goal cho map 20 (Dắt Bò) và map 36 (Khu Mỏ Phóng Xạ).
    /// Dùng vị trí bò công khai, đồng minh đủ điều kiện và quan sát địch đã lấy mẫu.
    /// </summary>
    public static SourcePvpBotCapturePlan? CowGoal(
        SourceBattleArena arena,
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> seen)
    {
        if (arena.Map.Id is not (20 or 36))
            return null;

        long now = arena.Now;

        var cows = arena.Actors
            .Where(candidate => candidate.Kit is SourceCowKit { HasRoute: true })
            .ToArray();

        var offensive = cows.FirstOrDefault(cow => cow.Camp != actor.Camp);
        var defensive = cows.FirstOrDefault(cow => cow.Camp == actor.Camp);

        if (offensive is null || defensive is null)
            return null;

        bool Eligible(SourceActorState friend) =>
            friend.Alive &&
            friend.Info.Summon is null &&
            !friend.Untargetable &&
            !arena.Controls.Types(friend.ControlState(), now).Contains(26);

        var friends = arena.Actors
            .Where(friend =>
                friend.Camp == actor.Camp &&
                Eligible(friend) &&
                friend.Hp >= friend.MaxHp * SourceDecimal.Parse(".4"))
            .ToArray();

        var target = offensive.Alive
            ? offensive.PositionAt(now)
            : offensive.Info.Spawn;

        // Chỉ tính người thật vào nhóm hộ tống khi họ thực sự đứng trong bán kính <= 240.
        var volunteers = friends
            .Where(friend =>
                !friend.Info.Human ||
                SourceBattleMap.Distance(friend.PositionAt(now), target) <= 240)
            .ToArray();

        var escorts = volunteers
            .OrderBy(friend =>
                SourceBattleMap.Distance(friend.PositionAt(now), target) -
                (friend.HasBuff(50313, now) ? 180d : 0d))
            .ThenBy(friend => friend.Id)
            .Take(2)
            .ToArray();

        int slot = Array.IndexOf(escorts, actor);

        if (slot >= 0)
        {
            if (offensive.Alive)
            {
                var dest = ((SourceCowKit)offensive.Kit).NextWaypoint;
                double distance = Math.Max(
                    1d,
                    SourceBattleMap.Distance(target, dest));
                var ahead = SourceGeometry.PointAt(
                    target, dest, Math.Min(96d / distance, 1d));
                double dx = dest.X - target.X;
                double dy = dest.Y - target.Y;
                int side = slot == 0 ? -1 : 1;

                target = new(
                    ahead.X - dy / distance * 72d * side,
                    ahead.Y + dx / distance * 72d * side);
            }

            return new("escort", arena.Map.Clamp(target));
        }

        var defend = defensive.PositionAt(now);

        if (defensive.Alive &&
            (defensive.Motion is not null ||
             seen.Any(row =>
                 SourceBattleMap.Distance(row.Position, defend) < 480)))
        {
            return new("defend", arena.Map.Clamp(defend));
        }

        return null;
    }

    /// <summary>
    /// lightning_map.goal cho map 21 (Trụ Năng Lượng).
    /// Ưu tiên nhận buff 10001321 ở trụ nhà khi đã hồi; sau đó tiến đánh trụ năng lượng địch.
    /// </summary>
    public static SourcePvpBotCapturePlan? EnergyGoal(
        SourceBattleArena arena,
        SourceActorState actor)
    {
        if (arena.Map.Id != 21)
            return null;

        long now = arena.Now;

        var own = arena.Actors.FirstOrDefault(candidate =>
            candidate.Kit is SourceEnergyKit { IsEnergyTower: true } &&
            candidate.Camp == actor.Camp);

        if (own is { Alive: true } &&
            now >= ((SourceEnergyKit)own.Kit).EnergyReadyAt &&
            !actor.HasBuff(10001321, now))
        {
            return new("totem", own.Info.Spawn);
        }

        var enemy = arena.Actors.FirstOrDefault(candidate =>
            candidate.Kit is SourceEnergyKit { IsEnergyTower: true } &&
            candidate.Camp != actor.Camp);

        return enemy is { Alive: true }
            ? new("totem", enemy.Info.Spawn)
            : null;
    }
}