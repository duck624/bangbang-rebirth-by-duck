namespace BangBang.Domain;

// Goal là điểm tuần tra của lượt hiện tại.
// NextStage là trạng thái cần lưu cho lượt quyết định kế tiếp.
public readonly record struct SourcePvpBotPatrolPlan(
    MapPoint Goal,
    int NextStage);

/// <summary>
/// Công thức di chuyển từ advance_goal, nhánh combat spacing và evade
/// trong bot_ai.py. Hiện chỉ dành cho Robo, Zoro và Ichigo.
/// Chỉ tính ý định; không tự di chuyển actor hoặc chạy simulation.
/// </summary>
public static class SourcePvpRoboMovement
{
    public static SourcePvpBotPatrolPlan Patrol(
        SourceBattleMap map,
        int actorId,
        int camp,
        MapPoint position,
        int stage)
    {
        Validate(map, actorId, camp);
        Finite(position);

        if (stage is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(stage));

        // Chỉ dùng điểm xuất phát công khai của bản đồ.
        var start = map.Spawn(camp, 0);
        var end = map.Spawn(3 - camp, 0);

        double fraction = stage == 0 ? .5 : .7;
        var point = SourceGeometry.PointAt(start, end, fraction);

        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));

        // Chia ba làn để bot không dồn vào cùng một đường.
        double lane = (actorId % 3 - 1) * 96;

        var goal = map.Clamp(new(
            point.X - dy / length * lane,
            point.Y + dx / length * lane));

        int nextStage = Distance(position, goal) < 120
            ? 1 - stage
            : stage;

        // Nguồn trả điểm của stage hiện tại trước khi dùng stage mới.
        return new(goal, nextStage);
    }

    public static MapPoint CombatGoal(
        SourceBattleMap map,
        SourcePvpBotSkillSelf self,
        SourcePvpBotTargetObservation target,
        bool retreat,
        bool blocked,
        int spawnIndex = 0,
        int? desiredOverride = null)
    {
        Validate(map, self.Id, self.Camp);
        Finite(self.Position);
        Finite(target.Position);

        double desired = desiredOverride ??
            SourcePvpBotSkillPolicy.DesiredRange(self);

        if (retreat)
            return map.Spawn(self.Camp, spawnIndex, respawn: true);

        // Vật cản cần thuật toán tìm vị trí bắn riêng.
        // Không cho đi thẳng vào tâm vật cản để thay thế thuật toán đó.
        if (target.Barrier)
        {
            throw new NotSupportedException(
                "Vật cản cần bộ tìm vị trí bắn trước khi nối vào chiến thuật.");
        }

        double distance = Distance(self.Position, target.Position);
        double denominator = Math.Max(1, distance);

        if (distance > desired + 50 || blocked)
        {
            return blocked
                ? target.Position
                : SourceGeometry.PointAt(
                    target.Position,
                    self.Position,
                    desired / denominator);
        }

        if (distance < desired - 70 &&
            SourcePvpBotSkillPolicy.AllowBackpedal(self, (int)desired))
        {
            return SourceGeometry.PointAt(
                self.Position,
                target.Position,
                -120 / denominator);
        }

        int side = self.Id % 2 != 0 ? 1 : -1;
        double dx = target.Position.X - self.Position.X;
        double dy = target.Position.Y - self.Position.Y;

        // Giữ nguyên đích số thực của nguồn.
        // Walker kiểm đường và bước đi thực tế ở bước áp dụng.
        return new(
            self.Position.X - side * dy / denominator * 72,
            self.Position.Y + side * dx / denominator * 72);
    }

    public static SourcePvpBotWalkOverride? Evade(
        int actorId,
        MapPoint position,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        long now,
        Func<MapPoint, MapPoint, bool> canWalk)
    {
        if (actorId <= 0)
            throw new ArgumentOutOfRangeException(nameof(actorId));

        Finite(position);
        ArgumentNullException.ThrowIfNull(bullets);
        ArgumentNullException.ThrowIfNull(canWalk);

        // Chỉ đọc các viên đạn đã quan sát.
        // Không truy cập đạn hiện tại trong arena.
        foreach (var shot in bullets)
        {
            double vx = shot.Velocity.X;
            double vy = shot.Velocity.Y;
            double speed2 = vx * vx + vy * vy;

            if (speed2 == 0)
                continue;

            // evade của nguồn không chặn age âm.
            // Giữ riêng công thức này, không dùng lại Incoming.
            double age = (now - shot.ObservedAt) / 1000d;

            double bx = shot.Position.X + vx * age;
            double by = shot.Position.Y + vy * age;

            double arrival =
                ((position.X - bx) * vx +
                 (position.Y - by) * vy) / speed2;

            if (!(arrival > 0 && arrival < .7))
                continue;

            var closest = new MapPoint(
                bx + vx * arrival,
                by + vy * arrival);

            if (Distance(position, closest) > 68)
                continue;

            double speed = Math.Sqrt(speed2);
            int side = actorId % 2 != 0 ? 1 : -1;

            // Thử hướng ưu tiên trước, bị chặn mới thử hướng đối diện.
            foreach (int sign in new[] { side, -side })
            {
                var destination = new MapPoint(
                    Math.Round(
                        position.X - sign * vy / speed * 96,
                        MidpointRounding.ToEven),
                    Math.Round(
                        position.Y + sign * vx / speed * 96,
                        MidpointRounding.ToEven));

                if (canWalk(position, destination))
                    return new(destination, ForceRepath: true);
            }
        }

        return null;
    }

    private static void Validate(
        SourceBattleMap map,
        int actorId,
        int camp)
    {
        ArgumentNullException.ThrowIfNull(map);

        SourcePvpBotMapScope.Require(map);

        if (actorId <= 0)
            throw new ArgumentOutOfRangeException(nameof(actorId));

        if (camp is not (1 or 2))
            throw new ArgumentOutOfRangeException(nameof(camp));
    }

    private static void Finite(MapPoint point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new ArgumentException("Tọa độ phải hữu hạn.");
    }

    private static double Distance(MapPoint a, MapPoint b)
    {
        double dx = a.X - b.X;
        double dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}