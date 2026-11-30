using System.Security.Cryptography;
using System.Text;
using BangBang.Application;
using BangBang.Contracts;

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
                    beta.MaxTotalRooms,
                    beta.MaxActiveMatches,
                    beta.MaxWaitingRooms,
                    beta.MaxConnectedPlayers,
                    beta.MaxHumansPerRoom,
                    beta.MaxHumansPerPvpRoom,
                    beta.MaxHumansPerBotRoom,
                    beta.MaxActiveBots,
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

        group.MapGet("/metrics", (NativeRooms rooms, MaintenanceState maintenance, RuntimeMetrics metrics, BetaRuntimeOptions beta) =>
            Results.Ok(metrics.Snapshot(rooms.MetricsSnapshot(), maintenance.Snapshot(), beta)));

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

        // Internal-only admin account provisioning: requires BOTH valid X-Admin-Key AND direct loopback connection (pre-ForwardedHeaders).
        // Never logs passwords/keys and never signs in or sets session cookies.
        app.MapPost("/api/admin/accounts", async (HttpContext ctx, LoginRequest request, AccountService accounts, ILoggerFactory loggerFactory, CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("AdminAccounts");
            bool isDirectLoopback = ctx.Items.TryGetValue("DirectLoopback", out var raw) && raw is true;
            if (!isDirectLoopback)
            {
                logger.LogWarning("Rejected admin account creation from non-loopback origin.");
                return Results.Problem(statusCode: 403, detail: "Admin account API chỉ chấp nhận kết nối loopback trực tiếp.");
            }

            string? configured = ctx.RequestServices.GetRequiredService<IConfiguration>()["BangBang:AdminKey"];
            if (string.IsNullOrWhiteSpace(configured) || configured.Length < 16)
                return Results.Problem(statusCode: 403, detail: "Admin API đang tắt (chưa cấu hình BangBang:AdminKey >= 16 ký tự).");

            if (!ctx.Request.Headers.TryGetValue("X-Admin-Key", out var provided) ||
                provided.Count != 1 ||
                !FixedTimeEquals(provided[0] ?? "", configured))
            {
                logger.LogWarning("Rejected admin account creation due to missing or invalid X-Admin-Key.");
                return Results.Problem(statusCode: 401, detail: "Sai hoặc thiếu X-Admin-Key.");
            }

            bool created = await accounts.RegisterAsync(request.Username, request.Password, ct);
            if (!created)
            {
                logger.LogWarning("Admin account creation rejected (duplicate username: {Username}).", request.Username);
                return Results.Conflict(new { error = "Tên tài khoản đã tồn tại." });
            }

            logger.LogInformation("Admin account created successfully (username: {Username}).", request.Username);
            return Results.Created($"/api/admin/accounts/{Uri.EscapeDataString(request.Username)}", new { success = true, username = request.Username });
        });

        // Internal-only admin mail dispatch: requires BOTH direct loopback connection AND valid X-Admin-Key.
        app.MapPost("/api/admin/mail/send", async (HttpContext ctx, AdminSendMailRequest request, MailboxService mailbox, ILoggerFactory loggerFactory, CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("AdminMailbox");
            bool isDirectLoopback = ctx.Items.TryGetValue("DirectLoopback", out var raw) && raw is true;
            if (!isDirectLoopback)
            {
                logger.LogWarning("Rejected admin mail send from non-loopback origin.");
                return Results.Problem(statusCode: 403, detail: "Admin mail API chỉ chấp nhận kết nối loopback trực tiếp.");
            }

            string? configured = ctx.RequestServices.GetRequiredService<IConfiguration>()["BangBang:AdminKey"];
            if (string.IsNullOrWhiteSpace(configured) || configured.Length < 16)
                return Results.Problem(statusCode: 403, detail: "Admin API đang tắt (chưa cấu hình BangBang:AdminKey >= 16 ký tự).");

            if (!ctx.Request.Headers.TryGetValue("X-Admin-Key", out var provided) ||
                provided.Count != 1 ||
                !FixedTimeEquals(provided[0] ?? "", configured))
            {
                logger.LogWarning("Rejected admin mail send due to missing or invalid X-Admin-Key.");
                return Results.Problem(statusCode: 401, detail: "Sai hoặc thiếu X-Admin-Key.");
            }

            var result = await mailbox.AdminSendAsync(request, ct);
            logger.LogInformation("Admin mail dispatched (username: {Username}, mailId: {MailId}, replayed: {Replayed}).",
                request.Username, result.MailId, result.Replayed);
            return Results.Ok(new { success = true, mailId = result.MailId, replayed = result.Replayed, createdAt = result.CreatedAt });
        });
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        byte[] ba = Encoding.UTF8.GetBytes(a);
        byte[] bb = Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}
