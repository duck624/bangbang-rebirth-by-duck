using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BangBang.Domain;
using BangBang.Infrastructure;

namespace BangBang.Server;

public sealed record BalanceOverrideUpsertRequest(
    string TableName,
    string RowKey,
    Dictionary<string, string> Patch,
    string? UpdatedBy = null);

/// <summary>
/// Admin HTTP endpoints for reading and hot-reloading DB-backed tank/skill/effect/buff balance overrides.
/// Disabled (HTTP 403) unless BangBang:AdminKey is configured via environment/secret store.
/// </summary>
public static class AdminBalanceEndpoints
{
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/admin/balance").AddEndpointFilter(async (context, next) =>
        {
            string? configured = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["BangBang:AdminKey"];
            if (string.IsNullOrWhiteSpace(configured) || configured.Length < 16)
                return Results.Problem(statusCode: 403, detail: "Admin balance API đang tắt (chưa cấu hình BangBang:AdminKey >= 16 ký tự).");

            if (!context.HttpContext.Request.Headers.TryGetValue("X-Admin-Key", out var provided) ||
                provided.Count != 1 ||
                !FixedTimeEquals(provided[0] ?? "", configured))
            {
                return Results.Problem(statusCode: 401, detail: "Sai hoặc thiếu X-Admin-Key.");
            }
            return await next(context);
        });

        group.MapGet("/schema", () => Results.Ok(BalanceOverridePolicy.Rules.Values.Select(r => new
        {
            tableName = r.TableName,
            keyColumns = r.KeyColumns,
            editableColumns = r.EditableColumns.OrderBy(c => c, StringComparer.Ordinal).ToArray()
        })));

        group.MapGet("/overrides", (IBalanceOverrideStore store) => Results.Ok(store.ListAll()));

        group.MapGet("/tanks", (SourceTables tables, IBalanceOverrideStore store) =>
        {
            var overrides = store.ListAll()
                .Where(o => o.TableName == "TankUpTemplate_table")
                .ToDictionary(o => o.RowKey, o => o.Patch, StringComparer.Ordinal);
            var upCols = BalanceOverridePolicy.Rules["TankUpTemplate_table"].EditableColumns;
            var bases = tables.BaseRows("TankBaseTemplate_table").ToDictionary(r => r.Int("nTankId"));
            var effectiveUps = tables.Rows("TankUpTemplate_table")
                .GroupBy(r => r.Int("nTankId"))
                .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Int("nLevel")).ToArray());

            var list = bases.OrderBy(p => p.Key).Select(pair =>
            {
                int id = pair.Key;
                var b = pair.Value;
                var levels = effectiveUps.GetValueOrDefault(id, []).Select(r =>
                {
                    int lv = r.Int("nLevel");
                    string key = $"nTankId={id};nLevel={lv}";
                    return new
                    {
                        level = lv,
                        rowKey = key,
                        stats = upCols.OrderBy(c => c, StringComparer.Ordinal).ToDictionary(c => c, c => r.Text(c)),
                        hasOverride = overrides.ContainsKey(key)
                    };
                }).ToArray();
                return new
                {
                    tankId = id,
                    name = b.Text("szName"),
                    levels
                };
            }).ToArray();

            return Results.Ok(list);
        });

        group.MapGet("/tanks/{tankId:int}", (int tankId, SourceTables tables, IBalanceOverrideStore store) =>
        {
            var baseRow = tables.BaseRows("TankBaseTemplate_table").FirstOrDefault(r => r.Int("nTankId") == tankId);
            if (baseRow is null) return Results.NotFound(new { error = "Không tìm thấy tank." });

            var allOverrides = store.ListAll();
            var upCols = BalanceOverridePolicy.Rules["TankUpTemplate_table"].EditableColumns.OrderBy(c => c, StringComparer.Ordinal).ToArray();
            var skillCols = BalanceOverridePolicy.Rules["SkillTemplate_table"].EditableColumns.OrderBy(c => c, StringComparer.Ordinal).ToArray();
            var effectCols = BalanceOverridePolicy.Rules["EffectTemplate_table"].EditableColumns.OrderBy(c => c, StringComparer.Ordinal).ToArray();
            var strCols = BalanceOverridePolicy.Rules["TankStrengthenTemplate_table"].EditableColumns.OrderBy(c => c, StringComparer.Ordinal).ToArray();

            var effUps = tables.Rows("TankUpTemplate_table").Where(r => r.Int("nTankId") == tankId).OrderBy(r => r.Int("nLevel")).ToArray();
            var baseUps = tables.BaseRows("TankUpTemplate_table").Where(r => r.Int("nTankId") == tankId).ToDictionary(r => r.Int("nLevel"));

            var skillIds = new HashSet<int>();
            foreach (string col in new[] { "nBullet", "nSkill1", "nSkill2", "nSkill3", "nSkill4" })
            {
                int id = baseRow.Int(col);
                if (id > 0) skillIds.Add(id);
                foreach (var u in effUps) { int uid = u.Int(col); if (uid > 0) skillIds.Add(uid); }
            }

            var effSkills = tables.Rows("SkillTemplate_table").Where(r => skillIds.Contains(r.Int("nId"))).ToArray();
            var effectIds = effSkills.Select(r => r.Int("fEffect")).Where(id => id > 0).ToHashSet();
            var effEffects = tables.Rows("EffectTemplate_table").Where(r => effectIds.Contains(r.Int("nId"))).ToArray();
            var effStr = tables.Rows("TankStrengthenTemplate_table").Where(r => r.Int("nTankId") == tankId)
                .OrderBy(r => r.Int("nTankLevel")).ThenBy(r => r.Int("nLevel")).ToArray();

            return Results.Ok(new
            {
                tankId,
                name = baseRow.Text("szName"),
                levels = effUps.Select(r =>
                {
                    int lv = r.Int("nLevel");
                    var b = baseUps[lv];
                    return new
                    {
                        level = lv,
                        rowKey = $"nTankId={tankId};nLevel={lv}",
                        effective = upCols.ToDictionary(c => c, c => r.Text(c)),
                        baseline = upCols.ToDictionary(c => c, c => b.Text(c))
                    };
                }).ToArray(),
                skills = effSkills.Select(r => new
                {
                    skillId = r.Int("nId"),
                    name = r.Text("szName"),
                    effectId = r.Int("fEffect"),
                    rowKey = $"nId={r.Int("nId")}",
                    effective = skillCols.ToDictionary(c => c, c => r.Text(c))
                }).ToArray(),
                effects = effEffects.Select(r => new
                {
                    effectId = r.Int("nId"),
                    rowKey = $"nId={r.Int("nId")}",
                    effective = effectCols.ToDictionary(c => c, c => r.Text(c))
                }).ToArray(),
                strengthen = effStr.Select(r => new
                {
                    tankLevel = r.Int("nTankLevel"),
                    level = r.Int("nLevel"),
                    rowKey = $"nTankId={tankId};nTankLevel={r.Int("nTankLevel")};nLevel={r.Int("nLevel")}",
                    effective = strCols.ToDictionary(c => c, c => r.Text(c))
                }).ToArray(),
                overrides = allOverrides.Where(o =>
                    o.RowKey.Contains($"nTankId={tankId}", StringComparison.Ordinal) ||
                    o.TableName == "SkillTemplate_table" && skillIds.Any(id => o.RowKey == $"nId={id.ToString(CultureInfo.InvariantCulture)}") ||
                    o.TableName == "EffectTemplate_table" && effectIds.Any(id => o.RowKey == $"nId={id.ToString(CultureInfo.InvariantCulture)}")).ToArray()
            });
        });

        group.MapPut("/overrides", (BalanceOverrideUpsertRequest request, IBalanceOverrideStore store, SourceTables tables, SourceCombatData combatData) =>
        {
            var saved = store.Upsert(request.TableName, request.RowKey, request.Patch, request.UpdatedBy ?? "admin");
            int activeCount = tables.Reload();
            combatData.Reload();
            return Results.Ok(new { saved, activeOverrides = activeCount });
        });

        group.MapDelete("/overrides", (string table, string key, IBalanceOverrideStore store, SourceTables tables, SourceCombatData combatData) =>
        {
            bool deleted = store.Delete(table, key);
            int activeCount = tables.Reload();
            combatData.Reload();
            return Results.Ok(new { deleted, activeOverrides = activeCount });
        });
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        byte[] ba = Encoding.UTF8.GetBytes(a);
        byte[] bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
