namespace BangBang.Domain;

/// <summary>
/// Độ khó bot công bằng (Dễ / Vừa / Khó) chỉ điều chỉnh nhịp phản ứng và độ phân tán ngắm.
/// Không tăng sát thương, không cộng chỉ số và không nhìn xuyên tường/sương.
/// </summary>
public sealed record SourcePvpBotDifficulty(
    string Name,
    double ReactionScale,
    double AimErrorScale)
{
    public static SourcePvpBotDifficulty Easy { get; } = new("easy", 1.45, 1.8);
    public static SourcePvpBotDifficulty Normal { get; } = new("normal", 0.85, 0.80);
    public static SourcePvpBotDifficulty Hard { get; } = new("hard", 0.50, 0.30);

    public static bool IsValid(string? value) =>
        value is "easy" or "normal" or "hard";

    public static SourcePvpBotDifficulty Parse(string? value) =>
        value switch
        {
            null or "" or "normal" => Normal,
            "easy" => Easy,
            "hard" => Hard,
            _ => throw new ArgumentException("Độ khó bot chỉ hỗ trợ easy, normal hoặc hard.")
        };
}
