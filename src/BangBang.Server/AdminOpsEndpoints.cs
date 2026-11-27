using System.Security.Cryptography;
using System.Text;
using BangBang.Application;

namespace BangBang.Server;

public sealed record MaintenanceUpdateRequest(bool Enabled, string? Reason = null, int? DrainTimeoutSeconds = null);

/// <summary>
/// Admin-only operational endpoints for runtime metrics, beta quota status, and maintenance mode.
/// Disabled (HTTP 403) unless BangBang:AdminKey (>= 16 chars) is configured.
/// </summary>
public static class AdminOpsEndpoints
{
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/admin/ops").AddEndpointFilter(async (context, next) =>
        {
            string? configured = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["BangBang:AdminKey"];
            if (string.IsNullOrWhiteSpace(configured) || configured.Length < 16)
                return Results.Problem(statusCode: 403, detail: "Admin ops API đang tắt (chưa cấu hình BangBang:AdminKey >= 16 ký tự).");

            if (!context.HttpContext.Request.Headers.TryGetValue("X-Admin-Key", out var provided) ||
                provided.Count != 1 ||
                !FixedTimeEquals(provided[0] ?? "", configured))
            {
                return Results.Problem(statusCode: 401, detail: "Sai hoặc thiếu X-Admin-Key.");
            }
            return await next(context);
        });

        group.MapGet("/status", (NativeRooms rooms, MaintenanceState maintenance, BetaRuntimeOptions beta) =>
        {
            var snap = rooms.MetricsSnapshot();
            return Results.Ok(new
            {
                maintenance = maintenance.Snapshot(),
                quota = new
                {
                    beta.MaxActiveMatches,
                    beta.MaxWaitingRooms,
                    beta.MaxConnectedPlayers,
                    beta.MaxHumansPerRoom,
                    beta.PostMatchRetentionSeconds,
                    beta.MaintenanceDrainTimeoutSeconds,
                    beta.DisableLabEndpoints,
                    beta.AllowRegistration,
                    inviteCodeRequired = !string.IsNullOrEmpty(beta.RegistrationInviteCode)
                },
                rooms = snap,
                safeToStop = snap.SelectingRooms == 0 && snap.ActiveMatches == 0
            });
        });

        group.MapGet("/metrics", (NativeRooms rooms, MaintenanceState maintenance, RuntimeMetrics metrics) =>
            Results.Ok(metrics.Snapshot(rooms.MetricsSnapshot(), maintenance.Snapshot())));

        group.MapPost("/maintenance", (MaintenanceUpdateRequest request, MaintenanceState maintenance, NativeRooms rooms, BetaRuntimeOptions beta) =>
        {
            var state = maintenance.Set(request.Enabled, request.Reason, request.DrainTimeoutSeconds ?? beta.MaintenanceDrainTimeoutSeconds);
            var snap = rooms.MetricsSnapshot();
            return Results.Ok(new
            {
                maintenance = state,
                activeMatches = snap.ActiveMatches,
                selectingRooms = snap.SelectingRooms,
                postMatchRooms = snap.PostMatchRooms,
                safeToStop = snap.SelectingRooms == 0 && snap.ActiveMatches == 0
            });
        });
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        byte[] ba = Encoding.UTF8.GetBytes(a);
        byte[] bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
