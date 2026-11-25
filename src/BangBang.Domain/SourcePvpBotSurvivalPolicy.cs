namespace BangBang.Domain;

// Chụp mới từ chính actor trong từng lượt quyết định.
// Đây là cooldown gốc + trạng thái khóa chiêu,
// không phải kết quả thử thi triển hoặc kiểm tra đủ MP.
public readonly record struct SourcePvpBotLastStandReadiness(
    bool Slot2Ready,
    bool Slot10Ready);

public sealed record SourcePvpBotSurvivalDecision(
    bool Commit,
    bool CanRecover,
    bool Outnumbered,
    bool RetreatWhenEngaged,
    SourcePvpBotRepairPlan? Repair)
{
    public bool Recovering => Repair is not null;
}

/// <summary>
/// useful_last_stand và các điều kiện sinh tồn trong bot_ai.decide.
/// Hiện chỉ dùng cho Zoro/Ichigo trên Robo.
///
/// RetreatWhenEngaged chỉ áp dụng sau khi chiến thuật đã chọn mục tiêu.
/// Không dùng cờ này để thay nhánh tuần tra khi không có mục tiêu.
/// </summary>
public static class SourcePvpBotSurvivalPolicy
{
    public static SourcePvpBotSurvivalDecision Prepare(
        SourcePvpBotRepairContext context,
        SourcePvpBotLastStandReadiness readiness,
        SourcePvpBotRepairPlanner repair,
        SourcePvpBotSkillContext? skillContext = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(repair);

        var self = context.Self;

        bool canRecover = skillContext is not null
            ? SourcePvpBotSkillPolicy.CanRecover(skillContext)
            : SourcePvpBotSkillPolicy.CanRecover(self);

        // Giữ ngưỡng nghiêm ngặt < 960 của nguồn.
        // Không đọc thêm vị trí địch từ arena.
        var nearby = context.Seen
            .Where(target =>
                Distance(self.Position, target.Position) < 960)
            .ToArray();

        var tanks = nearby
            .Where(target => !target.Objective)
            .ToArray();

        // Tách chính bot ra để đếm đúng một lần bên dưới.
        // Không loại đồng minh chỉ vì đang ẩn hoặc không thể bị chọn:
        // nguồn vẫn tính họ trong danh sách allies.
        var peers = context.Neighbors
            .Where(ally =>
                ally.Id != self.Id &&
                ally.Alive &&
                ally.Camp == self.Camp &&
                !ally.IsNpc &&
                Distance(self.Position, ally.Position) < 600)
            .ToArray();

        bool commit =
            self.HpRatio < .4 &&
            UsefulLastStand(self, peers, tanks, readiness);

        SourcePvpBotRepairPlan? plan = null;

        if (canRecover && self.HpRatio < .4 && !commit)
        {
            // seek_repair nhận nearby, không nhận toàn bộ seen.
            plan = repair.Find(context with { Seen = nearby });
        }

        if (plan is null)
        {
            // Theo nhánh "if not recovering" của nguồn:
            // bỏ lựa chọn hồi máu nhưng giữ lịch quét của planner.
            repair.Release();
        }

        // allies trong Python gồm cả chính actor.
        // Giữ nguyên điều kiện tanks > len(allies) + 1.
        int sourceAllyCount = peers.Length + 1;
        bool outnumbered = tanks.Length > sourceAllyCount + 1;

        bool soulExempt = skillContext is not null
            ? SourcePvpBotSkillPolicy.SoulRetreatExempt(skillContext)
            : SourcePvpBotSkillPolicy.SoulRetreatExempt(self);

        bool retreatWhenEngaged =
            plan is not null ||
            !commit &&
            ((self.HpRatio < .28 && !soulExempt) ||
             outnumbered && self.HpRatio < .55);

        return new(
            commit,
            canRecover,
            outnumbered,
            retreatWhenEngaged,
            plan);
    }

    private static bool UsefulLastStand(
        SourcePvpBotSkillSelf self,
        IReadOnlyList<SourcePvpBotRepairNeighbor> peers,
        IReadOnlyList<SourcePvpBotTargetObservation> tanks,
        SourcePvpBotLastStandReadiness readiness)
    {
        var close = tanks
            .Where(target =>
                Distance(self.Position, target.Position) <= 360)
            .ToArray();

        int support = peers.Count(ally =>
            Distance(self.Position, ally.Position) <= 450);

        if (close.Length == 0 ||
            support == 0 ||
            close.Length > support + 1)
        {
            return false;
        }

        if (close.Any(target => target.HpRatio < .25))
            return true;

        return SourcePvpBotSkillPolicy.PrefersSlot10LastStand(self.TankId)
            ? readiness.Slot10Ready || readiness.Slot2Ready
            : readiness.Slot2Ready || readiness.Slot10Ready;
    }

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);
}