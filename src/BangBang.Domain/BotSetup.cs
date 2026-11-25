using System.Text.Json.Serialization;

namespace BangBang.Domain;

// Source bot_setup.py. Persisted per account; never global to other users.
public sealed class BotSetup
{
    public string Mode { get; set; } = "pk_robo";
    public int[] Allies { get; set; } = [5, 5, 5, 5];
    public int[] Enemies { get; set; } = [5, 5, 5, 5, 5];

    // Empty arrays retain the old random-tank configuration.
    // Nonempty arrays correspond positionally to Allies/Enemies levels.
    [JsonPropertyName("ally_tank_ids")]
    public int[] AllyTankIds { get; set; } = [];

    [JsonPropertyName("enemy_tank_ids")]
    public int[] EnemyTankIds { get; set; } = [];

    public bool Quanvu_execute_hint { get; set; }
    public bool Bot_guild { get; set; }
    public bool Bot_crystals { get; set; }
    public bool Bot_military { get; set; }
    public string Bot_ai { get; set; } = "legacy";
    public string Bot_ai_allies { get; set; } = "legacy";
    public string Bot_ai_enemies { get; set; } = "legacy";
    public string Bot_difficulty { get; set; } = "normal";

    public static IReadOnlyDictionary<string, int> Maps { get; } =
        new Dictionary<string, int>
        {
            ["escort_bomb"] = 70,
            ["death_city"] = 40,
            ["death_mine"] = 30,
            ["base_polar"] = 169,
            ["base_ruins"] = 14,
            ["base_mineral"] = 12,
            ["base_town"] = 50,
            ["pk_mine"] = 36,
            ["pk_fortress"] = 35,
            ["pk_polar"] = 34,
            ["pk_lightning"] = 21,
            ["pk_fastfood"] = 17,
            ["pk_snow"] = 4,
            ["pk_maya"] = 1,
            ["occupy_quicksand"] = 170,
            ["occupy_military"] = 37,
            ["occupy_freight"] = 10,
            ["occupy_tomb"] = 9,
            ["occupy_desert"] = 7,
            ["pk_robo"] = 19,
            ["pk_cow"] = 20,
            ["pk_totem"] = 18,
            ["test"] = 101,
            ["test_desert"] = 7
        };

    public int MapId => Maps[Mode];

    public void Validate()
    {
        if (Mode is null || !Maps.ContainsKey(Mode))
            throw new ArgumentException("Chế độ bot không hợp lệ.");

        if (Allies is null || Allies.Length > 4 ||
            Enemies is null || Enemies.Length > 5 ||
            Allies.Concat(Enemies).Any(level => level is < 1 or > 6))
        {
            throw new ArgumentException(
                "Mỗi bot cần cấp tank từ 1 đến 6, tối đa 5 xe mỗi phe.");
        }

        foreach (string policy in new[]
                 {
                     Bot_ai, Bot_ai_allies, Bot_ai_enemies
                 })
        {
            if (policy is not ("legacy" or "elite_v1"))
                throw new ArgumentException("AI bot không hợp lệ.");
        }

        if (!SourcePvpBotDifficulty.IsValid(Bot_difficulty))
            throw new ArgumentException("Độ khó bot không hợp lệ.");

        // Preserve the existing mode normalization.
        if (Mode == "test_desert")
        {
            Allies = [];
            Enemies = [6, 6, 6, 6, 6];
        }

        ValidateTankIds(AllyTankIds, Allies.Length);
        ValidateTankIds(EnemyTankIds, Enemies.Length);
    }

    private static void ValidateTankIds(int[]? ids, int botCount)
    {
        if (ids is null)
            throw new ArgumentException("Danh sách tank bot không hợp lệ.");

        // Older saved configurations do not contain fixed tank IDs.
        if (ids.Length == 0)
            return;

        if (ids.Length != botCount)
        {
            throw new ArgumentException(
                "Số tank bot được chọn phải khớp số bot trong phe.");
        }

        if (ids.Any(id => !SourcePvpBotTankRegistry.Supports(id)))
        {
            throw new ArgumentException(
                "Tank bot được chọn chưa được hỗ trợ chính sách AI.");
        }

        if (ids.Distinct().Count() != ids.Length)
        {
            throw new ArgumentException(
                "Không chọn trùng tank bot trong cùng một phe.");
        }
    }
}