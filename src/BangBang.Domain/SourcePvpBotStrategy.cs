namespace BangBang.Domain;

public sealed record SourcePvpBotDecisionContext(
    ActorLife Life,
    long Now,
    SourcePvpBotSkillContext Kit,
    SourcePvpBotPerceptionFrame Observed);

// Goal là kết quả đầy đủ của quyết định:
// null nghĩa là không giữ đích đi bộ cũ.
// Aim null nghĩa là không cập nhật hướng ngắm đã lưu.
public sealed record SourcePvpBotIntent(
    MapPoint? Goal,
    IReadOnlyList<SourcePvpBotSkillChoice> Choices,
    MapPoint? Aim = null,
    IReadOnlyList<MapPoint>? RepairThreats = null,
    bool ForceRepath = false);

public sealed record SourcePvpBotWalkOverride(
    MapPoint Goal,
    bool ForceRepath = false);

public interface ISourcePvpBotStrategy
{
    // Chỉ xóa trí nhớ AI, không reset HP/MP/cooldown/charge.
    void Reset();

    SourcePvpBotIntent Decide(SourcePvpBotDecisionContext context);

    // Chạy sau khi thử chiêu, trước khi lấy quan sát mới.
    // Dành cho logic như né đạn bằng quan sát cũ và vị trí bản thân mới.
    SourcePvpBotWalkOverride? AfterCast(
        SourcePvpBotDecisionContext context) => null;

    // Chỉ được gọi khi walker báo điểm kẹt.
    // Chiến thuật có thể kiểm chứng vật cản; không tự coi BlockedAt là bằng chứng.
    void NoteBlockage(
        SourcePvpBotDecisionContext context,
        SourcePvpBotWalkDecision decision)
    {
    }
}