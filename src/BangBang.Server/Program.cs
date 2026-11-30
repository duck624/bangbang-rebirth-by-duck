using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;
using BangBang.Server;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
string? configuredRoot = builder.Configuration["BangBang:ProjectRoot"];
var candidate = new DirectoryInfo(AppContext.BaseDirectory);
while (candidate is not null && !File.Exists(Path.Combine(candidate.FullName, "BangBang.sln")) &&
    !File.Exists(Path.Combine(candidate.FullName, "content", "catalog.json"))) candidate = candidate.Parent;
string root = Path.GetFullPath(configuredRoot ?? candidate?.FullName ?? throw new InvalidOperationException("Set BangBang:ProjectRoot to the project directory."));
string content = Path.GetFullPath(builder.Configuration["BangBang:ContentRoot"] ?? Path.Combine(root, "content"));
string data = Path.GetFullPath(builder.Configuration["BangBang:DataRoot"] ?? Path.Combine(root, "data"));
Directory.CreateDirectory(data);
builder.Configuration.AddJsonFile(Path.Combine(data, "postgres-local", "database.local.json"), optional: true, reloadOnChange: false)
    .AddEnvironmentVariables().AddCommandLine(args);

var proxyOptions = new ProxyOptions();
builder.Configuration.GetSection("BangBang:Proxy").Bind(proxyOptions);
var forwardedHeadersOptions = proxyOptions.BuildForwardedHeaders();

var healthOptions = new HealthOptions();
builder.Configuration.GetSection("BangBang:Health").Bind(healthOptions);
healthOptions.Validate();

var rateLimitOptions = new RateLimitOptions();
builder.Configuration.GetSection("BangBang:RateLimit").Bind(rateLimitOptions);
rateLimitOptions.Validate();

var betaOptions = new BetaRuntimeOptions();
builder.Configuration.GetSection("BangBang:Beta").Bind(betaOptions);
betaOptions.Validate();

bool requirePostgres = builder.Environment.IsProduction() || builder.Configuration.GetValue<bool>("BangBang:Storage:RequirePostgres");
string? configuredProvider = builder.Configuration["BangBang:Storage:Provider"];
if (requirePostgres && !string.Equals(configuredProvider, "Postgres", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("Môi trường Production/Beta bắt buộc BangBang:Storage:Provider=Postgres; không tự chuyển về SQLite.");
string storageProvider = configuredProvider ?? "Sqlite";
bool postgres = storageProvider.Equals("Postgres", StringComparison.OrdinalIgnoreCase);
if (!postgres && !storageProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("BangBang:Storage:Provider phải là Sqlite hoặc Postgres.");
if (postgres)
{
    string connection = builder.Configuration.GetConnectionString("BangBangDatabase")
        ?? throw new InvalidOperationException("Thiếu ConnectionStrings:BangBangDatabase cho PostgreSQL.");
    builder.Services.AddSingleton(_ => Npgsql.NpgsqlDataSource.Create(connection));
}

builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://127.0.0.1:5091");
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32768);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(data, "keys"))).SetApplicationName("BangBang.CSharp.M1");
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "bb_cs_session"; options.Cookie.HttpOnly = true; options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsProduction() && proxyOptions.RequireHttpsInProduction
        ? CookieSecurePolicy.Always
        : CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    options.Events.OnValidatePrincipal = async ctx =>
    {
        string? name = ctx.Principal?.Identity?.Name;
        string? claimVer = ctx.Principal?.FindFirstValue("session_ver");
        if (string.IsNullOrEmpty(name) || !long.TryParse(claimVer, System.Globalization.CultureInfo.InvariantCulture, out long cookieVer))
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }
        var repo = ctx.HttpContext.RequestServices.GetRequiredService<IAccountRepository>();
        long? currentVer = await repo.GetSessionVersionAsync(name, ctx.HttpContext.RequestAborted);
        if (currentVer is null || currentVer.Value != cookieVer)
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.OnRejected = async (context, token) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.HttpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        context.HttpContext.Response.StatusCode = 429;
        await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Thao tác quá nhanh, vui lòng thử lại sau." }, token);
    };
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = rateLimitOptions.AuthPermitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("change-password", context => RateLimitPartition.GetFixedWindowLimiter(context.User.Identity?.Name ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = rateLimitOptions.ChangePasswordPermitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("read", context => RateLimitPartition.GetFixedWindowLimiter(context.User.Identity?.Name ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = rateLimitOptions.ReadPermitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("write", context => RateLimitPartition.GetFixedWindowLimiter(context.User.Identity?.Name ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = rateLimitOptions.WritePermitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("room", context => RateLimitPartition.GetFixedWindowLimiter(context.User.Identity?.Name ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = rateLimitOptions.RoomPermitsPerMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

builder.Services.AddSingleton(proxyOptions);
builder.Services.AddSingleton(healthOptions);
builder.Services.AddSingleton(rateLimitOptions);
builder.Services.AddSingleton(betaOptions);
builder.Services.AddSingleton<MaintenanceState>();
builder.Services.AddSingleton<RuntimeMetrics>();

builder.Services.AddSingleton<IContentRepository>(_ => new FileCatalog(Path.Combine(content, "catalog.json")));
builder.Services.AddSingleton<IPasswordService, PasswordService>();
if (postgres) builder.Services.AddSingleton<IAccountRepository, PostgresAccounts>();
else
{
    builder.Services.AddSingleton<SqliteAccounts>(_ => new(Path.Combine(data, "bangbang-csharp.sqlite3")));
    builder.Services.AddSingleton<IAccountRepository>(sp => sp.GetRequiredService<SqliteAccounts>());
}
builder.Services.AddSingleton<AccountService>(); builder.Services.AddSingleton<RoomRegistry>();
if (postgres) builder.Services.AddSingleton<IBalanceOverrideStore, PostgresBalanceOverrideStore>();
else
{
    builder.Services.AddSingleton<SqliteBalanceOverrideStore>(_ => new(Path.Combine(data, "bangbang-csharp.sqlite3")));
    builder.Services.AddSingleton<IBalanceOverrideStore>(sp => sp.GetRequiredService<SqliteBalanceOverrideStore>());
}
builder.Services.AddSingleton<SourceTables>(sp => new SourceTables(Path.Combine(content, "templates"), sp.GetRequiredService<IBalanceOverrideStore>()));
builder.Services.AddSingleton<ISourceTables>(sp => sp.GetRequiredService<SourceTables>());
builder.Services.AddSingleton<IPresentationCatalog>(_ => new PresentationCatalog(Path.Combine(root, "client", "www", "html5"), Path.Combine(content, "skin-effects.json")));
builder.Services.AddSingleton<CrystalRules>();
builder.Services.AddSingleton<HelperRules>();
builder.Services.AddSingleton<IShopCatalog>(_ => new SourceShopCatalog(Path.Combine(root, "client", "reference", "normal-shop-source.json"),
    new SourceTables(Path.Combine(content, "templates")), Path.Combine(root, "client", "www", "html5", "m81331_locale_catalog.json")));
builder.Services.AddSingleton<ShopRules>();
builder.Services.AddSingleton<ShopTransactions>();
if (postgres) builder.Services.AddSingleton<IPlayerProfiles, PostgresPlayerProfiles>();
else
{
    builder.Services.AddSingleton<SqlitePlayerProfiles>(sp => new SqlitePlayerProfiles(Path.Combine(data, "bangbang-csharp.sqlite3"),
        sp.GetRequiredService<IContentRepository>(), sp.GetRequiredService<ISourceTables>()));
    builder.Services.AddSingleton<IPlayerProfiles>(sp => sp.GetRequiredService<SqlitePlayerProfiles>());
}
if (postgres) builder.Services.AddSingleton<IMailboxRepository, PostgresMailbox>();
else
{
    builder.Services.AddSingleton<SqliteMailbox>(_ => new(Path.Combine(data, "bangbang-csharp.sqlite3")));
    builder.Services.AddSingleton<IMailboxRepository>(sp => sp.GetRequiredService<SqliteMailbox>());
}
builder.Services.AddSingleton<MailboxService>();
builder.Services.AddSingleton<PlayerProfileCommands>();
builder.Services.AddSingleton<NativeRooms>();
builder.Services.AddSingleton<SourceCombatData>();
builder.Services.AddSingleton<FrozenBuildRules>();
builder.Services.AddSingleton(new SourceMapInventory(Path.Combine(content, "maps", "source-map-catalog.json")));
builder.Services.AddSingleton<ISourceMaps>(sp => new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), sp.GetRequiredService<ISourceTables>()));
builder.Services.AddHostedService<NativeBattleWorker>();
builder.Services.AddHostedService<MatchWorker>();

var app = builder.Build();
using var originalClient = new OriginalClientFiles(root);
if (postgres) PostgresDatabase.Initialize(app.Services.GetRequiredService<Npgsql.NpgsqlDataSource>());
else
{
    app.Services.GetRequiredService<SqliteAccounts>().Initialize();
    app.Services.GetRequiredService<SqlitePlayerProfiles>().Initialize();
    app.Services.GetRequiredService<SqliteBalanceOverrideStore>().Initialize();
    app.Services.GetRequiredService<SqliteMailbox>().Initialize();
}
app.Services.GetRequiredService<SourceTables>().Reload();
app.Services.GetRequiredService<SourceCombatData>().Preload();
_ = app.Services.GetRequiredService<IContentRepository>().Catalog; // Fail startup if content was not imported.
_ = app.Services.GetRequiredService<IPresentationCatalog>(); // Fail startup if skin catalog/effects are invalid.

// Capture raw connection peer & forwarded headers BEFORE UseForwardedHeaders mutates RemoteIpAddress and consumes headers.
app.Use(async (context, next) =>
{
    var rawIp = context.Connection.RemoteIpAddress;
    bool hasRawForwardHeaders = context.Request.Headers.ContainsKey("X-Forwarded-For")
        || context.Request.Headers.ContainsKey("X-Forwarded-Proto")
        || context.Request.Headers.ContainsKey("Forwarded");
    context.Items["DirectLoopback"] = rawIp is not null && System.Net.IPAddress.IsLoopback(rawIp) && !hasRawForwardHeaders;
    await next(context);
});

if (proxyOptions.Enabled)
    app.UseForwardedHeaders(forwardedHeadersOptions);

app.Use(async (context, next) =>
{
    bool isDirectLoopback = context.Items.TryGetValue("DirectLoopback", out var rawLoopback) && rawLoopback is true;
    if (!proxyOptions.IsHostAllowed(context.Request.Host.Host, context.Request.Path, isDirectLoopback))
    {
        context.Response.StatusCode = 400;
        return;
    }
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.ContentSecurityPolicy = (context.Request.Path == "/" || context.Request.Path == "/index.html" || context.Request.Path.StartsWithSegments("/html5")) ? originalClient.ContentSecurityPolicy : "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'";
    if (context.Request.Path.StartsWithSegments("/health"))
        context.Response.Headers.CacheControl = "no-store";
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/ws") || context.Request.Path == "/html5/ws")
    {
        context.Response.Headers.CacheControl = "no-store";
        string origin = context.Request.Headers.Origin.ToString();
        if (origin.Length > 0 && (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, context.Request.Host.Value, StringComparison.OrdinalIgnoreCase) || uri.Scheme != context.Request.Scheme))
        { context.Response.StatusCode = 403; return; }
    }
    try { await next(context); }
    catch (Exception e) when (e is ArgumentException or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException or StaleProfileException or MailConflictException or OverflowException or FormatException or System.Text.Json.JsonException)
    {
        if (context.Response.HasStarted) throw;
        context.Response.StatusCode = e switch { UnauthorizedAccessException => 403, KeyNotFoundException => 404, StaleProfileException or MailConflictException => 409, _ => 400 };
        await context.Response.WriteAsJsonAsync(new { error = e.Message });
    }
});
app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.UseWebSockets();
originalClient.Use(app, disableDevLab: betaOptions.DisableLabEndpoints);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(Path.Combine(content, "public")),
    RequestPath = "/content",
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "public, max-age=86400"
});

var startedAtUtc = DateTimeOffset.UtcNow;
app.MapGet("/health", () => new { ok = true, game = GameBrand.Name, backend = "ASP.NET Core / C#", storage = postgres ? "Postgres" : "Sqlite", milestone = "beta-ready", pythonRuntime = false });
app.MapGet("/health/live", () => Results.Ok(new
{
    ok = true,
    status = "live",
    uptimeSeconds = Math.Round((DateTimeOffset.UtcNow - startedAtUtc).TotalSeconds, 1)
}));
app.MapGet("/health/ready", async (IServiceProvider sp, MaintenanceState maintenance, CancellationToken ct) =>
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(healthOptions.DbProbeTimeoutMs);
    try
    {
        if (postgres)
        {
            var ds = sp.GetRequiredService<Npgsql.NpgsqlDataSource>();
            await using var conn = await ds.OpenConnectionAsync(timeout.Token);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1";
            _ = await cmd.ExecuteScalarAsync(timeout.Token);
        }
        else
        {
            await using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(data, "bangbang-csharp.sqlite3")}");
            await conn.OpenAsync(timeout.Token);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1";
            _ = await cmd.ExecuteScalarAsync(timeout.Token);
        }
        return Results.Ok(new
        {
            ok = true,
            status = "ready",
            storage = postgres ? "Postgres" : "Sqlite",
            maintenance = maintenance.Enabled
        });
    }
    catch
    {
        return Results.Json(new
        {
            ok = false,
            status = "not_ready",
            storage = postgres ? "Postgres" : "Sqlite",
            reason = "database_unavailable"
        }, statusCode: 503);
    }
});

app.MapGet("/api/migration", (IContentRepository repo) => new
{
    catalogTanks = repo.Catalog.Tanks.Count,
    trainingTanks = repo.Catalog.Tanks.Where(t => t.TrainingEnabled).Select(t => t.Name),
    pending = repo.Catalog.PendingModules,
    nativeClientCompatible = false,
    originalJavaScriptUi = true,
    uiCapabilities = new[] { "register", "login", "lobby", "persisted-lv6-test-roster", "inventory", "garage-progression", "source-shop-207", "cosmetics", "crystals", "companions", "settings", "retry-receipts", "native-rooms", "native-selection", "pvp-bots-5v5" },
    activeSkillsPorted = SourceKitRegistry.Capabilities.Sum(c => c.ActiveSkills),
    nativeBattleKits = SourceKitRegistry.Capabilities,
    battleScope = new { mapIds = NativeBattleSession.MapIds, tankIds = SourceKitRegistry.Capabilities.Select(c => c.TankId), humans = betaOptions.MaxHumansPerRoom, bots = true,
        browserMapCandidates = NativeBattleSession.MapIds.Where(id => id != 101), backendOnlyMapIds = new[] { 101 },
        browserPlayable = true, assetBlocker = "Map101 lacks verified battle art/dependency manifest in the original M6 renderer.",
        runtime = "SourceBattleArena", originalCommercialParity = false, allModesVerified = false, pixelQa = false }
});
app.MapGet("/api/maps", (SourceMapInventory inventory, ISourceMaps maps) => inventory.Entries.Select(e => new
{
    e.RequestId, e.LayoutId, e.Mode, e.Family, e.RoomType, e.Difficulty, e.Name, e.CityId, e.SourceLimitation,
    geometryImported = maps.Ids.Contains(e.LayoutId),
    backendCandidate = e.Difficulty == 0 && NativeBattleSession.MapIds.Contains(e.LayoutId),
    browserVerified = e.LayoutId == 19,
    status = e.LayoutId == 101 ? "backend-test-only" : e.Difficulty == 0 && NativeBattleSession.MapIds.Contains(e.LayoutId) ? "native-regression-in-progress" : "pending-controller-acceptance"
}));
app.MapGet("/api/catalog", (IContentRepository repo) => repo.Catalog.Tanks);
app.MapGet("/api/auth/config", () => Results.Ok(new { allowRegistration = betaOptions.AllowRegistration }));
app.MapPost("/api/auth/register", async (HttpContext ctx, LoginRequest request, AccountService accounts, CancellationToken ct) =>
{
    if (!betaOptions.AllowRegistration)
        return Results.Json(new { error = "Máy chủ beta hiện đang tạm khóa đăng ký mới." }, statusCode: 403);
    if (!string.IsNullOrEmpty(betaOptions.RegistrationInviteCode))
    {
        string provided = ctx.Request.Headers["X-Beta-Invite"].ToString();
        byte[] a = Encoding.UTF8.GetBytes(provided), b = Encoding.UTF8.GetBytes(betaOptions.RegistrationInviteCode);
        if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
            return Results.Json(new { error = "Cần mã mời beta hợp lệ để đăng ký." }, statusCode: 403);
    }
    return await accounts.RegisterAsync(request.Username, request.Password, ct)
        ? Results.Ok(new { success = true })
        : Results.Conflict(new { error = "Tên tài khoản đã tồn tại." });
}).RequireRateLimiting("auth");
app.MapPost("/api/auth/login", async (HttpContext ctx, LoginRequest request, AccountService accounts, CancellationToken ct) =>
{
    var auth = await accounts.AuthenticateAsync(request.Username, request.Password, ct);
    if (!auth.Authenticated) return Results.Unauthorized();
    var principal = new ClaimsPrincipal(new ClaimsIdentity([
        new Claim(ClaimTypes.Name, request.Username),
        new Claim("game_epoch", Guid.NewGuid().ToString("N")),
        new Claim("session_ver", auth.SessionVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))
    ], CookieAuthenticationDefaults.AuthenticationScheme));
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal); return Results.Ok(new { success = true, username = request.Username });
}).RequireRateLimiting("auth");
app.MapPost("/api/auth/change-password", async (HttpContext ctx, ChangePasswordRequest request, AccountService accounts, NativeRooms nativeRooms, RoomRegistry labRooms, ILoggerFactory loggerFactory, CancellationToken ct) =>
{
    string username = ctx.User.Identity!.Name!;
    var logger = loggerFactory.CreateLogger("AccountPassword");
    string? nativePhase = nativeRooms.ActiveRoomPhase(username);
    var labPresence = labRooms.Presence(username);
    if (labPresence.Running || nativePhase is "selecting" or "loading" or "battle")
    {
        logger.LogInformation("Blocked password change while in match (username: {Username}, phase: {Phase}).", username, nativePhase ?? "lab-running");
        return Results.Json(new { code = "in_match", error = "Không thể đổi mật khẩu khi đang chọn tank, tải trận hoặc trong trận. Hãy hoàn tất hoặc rời trận rồi thử lại." }, statusCode: 409);
    }
    if (labPresence.InRoom || nativePhase == "waiting")
    {
        logger.LogInformation("Blocked password change while in waiting room (username: {Username}).", username);
        return Results.Json(new { code = "in_room", error = "Hãy rời phòng về sảnh trước khi đổi mật khẩu." }, statusCode: 409);
    }
    long newSessionVersion;
    try
    {
        newSessionVersion = await accounts.ChangePasswordAsync(username, request.CurrentPassword, request.NewPassword, request.ConfirmPassword, ct);
    }
    catch (PasswordChangeException ex)
    {
        logger.LogWarning("Rejected password change (username: {Username}, code: {Code}).", username, ex.Code);
        return Results.Json(new { code = ex.Code, error = ex.Message }, statusCode: 400);
    }
    catch (UnauthorizedAccessException ex)
    {
        return Results.Json(new { code = "session_expired", error = ex.Message }, statusCode: 401);
    }
    nativeRooms.Logout(username, newSessionVersion);
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    logger.LogInformation("Password changed and all sessions revoked (username: {Username}).", username);
    return Results.Ok(new { success = true, message = "Đổi mật khẩu thành công. Vui lòng đăng nhập lại bằng mật khẩu mới." });
}).RequireAuthorization().RequireRateLimiting("change-password");
app.MapPost("/api/auth/logout", async (HttpContext ctx, NativeRooms rooms) =>
{ rooms.Logout(ctx.User.Identity!.Name!); await ctx.SignOutAsync(); return Results.Ok(new { success = true }); }).RequireAuthorization();

var api = app.MapGroup("/api").RequireAuthorization();
api.MapGet("/game/operations/{id}", (HttpContext ctx, string id, IPlayerProfiles profiles) =>
{
    if (id.Length is < 1 or > 64 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))) return Results.BadRequest();
    string user = ctx.User.Identity!.Name!;
    return Results.Ok(new { committed = profiles.Receipt(user, id) is not null, profile = profiles.Get(user) });
}).RequireRateLimiting("read");
api.MapGet("/game/profile", (HttpContext ctx, PlayerProfileCommands commands) => commands.Get(ctx.User.Identity!.Name!)).RequireRateLimiting("read");
api.MapPost("/game/commands", (HttpContext ctx, ProfileCommand command, PlayerProfileCommands commands, ShopTransactions shop, RoomRegistry rooms, NativeRooms nativeRooms) =>
{
    string username = ctx.User.Identity!.Name!;
    var presence = rooms.Presence(username);
    bool shopStatus = command.MessageId == 60008 && ShopTransactions.IsStatus(command);
    if (presence.Running && command.MessageId is not (79 or 88) && !shopStatus)
        throw new InvalidOperationException("Hãy về sảnh để thay đổi vật phẩm hoặc mua sắm.");
    if (presence.InRoom && command.MessageId == 60008 && !shopStatus)
        throw new InvalidOperationException("Hãy rời phòng và về sảnh để mua hoặc mở hộp.");
    return nativeRooms.Outside(username, command.MessageId == 60008 && !shopStatus, () =>
        command.MessageId == 60008 ? shop.Execute(username, ctx.User.FindFirstValue("game_epoch") ?? "legacy-session", command)
        : commands.Execute(username, command), harmless: shopStatus || command.MessageId is 79 or 88);
}).RequireRateLimiting("write");
api.MapPost("/bots/get", (HttpContext ctx, IPlayerProfiles profiles) => new { success = true, setup = profiles.Get(ctx.User.Identity!.Name!).State.BotSetup }).RequireRateLimiting("read");
api.MapPost("/bots/save", (HttpContext ctx, BotSetup setup, IPlayerProfiles profiles, NativeRooms rooms) =>
{
    setup.Validate(); string user = ctx.User.Identity!.Name!;
    return rooms.Outside(user, true, () =>
    {
        var profile = profiles.Get(user);
        string json = System.Text.Json.JsonSerializer.Serialize(setup, CatalogJson.Options);
        string fingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        var result = profiles.Execute(user, new(profile.State.Revision, "bots-" + Guid.NewGuid().ToString("N"), 65534, ""), fingerprint,
            state => { state.BotSetup = setup; return []; });
        return new { success = true, setup = result.Profile.State.BotSetup };
    });
}).RequireRateLimiting("write");
api.MapGet("/game/shop/catalog", (ShopTransactions shop) => shop.PublicCatalog()).RequireRateLimiting("read");
api.MapGet("/profile", (HttpContext ctx, AccountService service, CancellationToken ct) => service.ProfileAsync(ctx.User.Identity!.Name!, ct)).RequireRateLimiting("read");
api.MapPut("/profile/selection", async (HttpContext ctx, SelectionRequest request, AccountService service, CancellationToken ct) =>
{ await service.SelectAsync(ctx.User.Identity!.Name!, request.TankId, ct); return Results.NoContent(); }).RequireRateLimiting("write");
api.MapGet("/mail", async (HttpContext ctx, MailboxService mailbox, int? offset, int? limit, string? filter, CancellationToken ct) =>
    Results.Ok(await mailbox.ListAsync(ctx.User.Identity!.Name!, offset ?? 0, limit ?? 5, filter ?? "all", ct))).RequireRateLimiting("read");
api.MapGet("/mail/{id}", async (HttpContext ctx, string id, MailboxService mailbox, CancellationToken ct) =>
{
    var (mail, unread) = await mailbox.ReadAsync(ctx.User.Identity!.Name!, id, ct);
    return Results.Ok(new { mail, unread });
}).RequireRateLimiting("read");
api.MapPost("/mail/{id}/claim", async (HttpContext ctx, string id, MailboxService mailbox, NativeRooms nativeRooms, RoomRegistry labRooms, CancellationToken ct) =>
{
    string username = ctx.User.Identity!.Name!;
    var labPresence = labRooms.Presence(username);
    string? nativePhase = nativeRooms.ActiveRoomPhase(username);
    if (labPresence.Running || nativePhase is "selecting" or "battle")
        return Results.Json(new { error = "Không thể nhận quà hòm thư khi đang chọn tank, tải trận hoặc trong trận." }, statusCode: 409);
    var result = await mailbox.ClaimAsync(username, id, ct);
    try { nativeRooms.Refresh(username); } catch (InvalidOperationException) { }
    return Results.Ok(new
    {
        ok = true,
        mail = result.Mail,
        already_claimed = result.AlreadyClaimed,
        removed = result.Removed,
        profile = result.Profile
    });
}).RequireRateLimiting("write");
api.MapDelete("/mail/{id}", async (HttpContext ctx, string id, MailboxService mailbox, CancellationToken ct) =>
{
    await mailbox.DeleteAsync(ctx.User.Identity!.Name!, id, ct);
    return Results.Ok(new { ok = true });
}).RequireRateLimiting("write");
api.MapPost("/mail/delete-read", async (HttpContext ctx, MailboxService mailbox, CancellationToken ct) =>
    Results.Ok(await mailbox.DeleteReadAsync(ctx.User.Identity!.Name!, ct))).RequireRateLimiting("write");

if (!betaOptions.DisableLabEndpoints)
{
    api.MapPost("/rooms", (HttpContext ctx, CreateRoomRequest request, RoomRegistry rooms) => rooms.Create(ctx.User.Identity!.Name!, request.TankId)).RequireRateLimiting("room");
    api.MapPost("/rooms/{id}/join", (HttpContext ctx, string id, JoinRoomRequest request, RoomRegistry rooms) => rooms.Join(id, ctx.User.Identity!.Name!, request.TankId)).RequireRateLimiting("room");
    api.MapGet("/rooms/{id}", (HttpContext ctx, string id, RoomRegistry rooms) => rooms.Get(id, ctx.User.Identity!.Name!)).RequireRateLimiting("read");
    api.MapPost("/rooms/{id}/start", (HttpContext ctx, string id, RoomRegistry rooms) => rooms.Start(id, ctx.User.Identity!.Name!)).RequireRateLimiting("room");
    api.MapPost("/rooms/{id}/rematch", (HttpContext ctx, string id, RoomRegistry rooms) => rooms.Rematch(id, ctx.User.Identity!.Name!)).RequireRateLimiting("room");
    api.MapPost("/rooms/{id}/leave", (HttpContext ctx, string id, RoomRegistry rooms) => { rooms.Leave(id, ctx.User.Identity!.Name!); return Results.NoContent(); }).RequireRateLimiting("room");
    app.MapGet("/ws/rooms/{id}", MatchSocket.Handle).RequireAuthorization();
}

AdminBalanceEndpoints.Map(app);
AdminOpsEndpoints.Map(app);
app.MapGet("/ws", NativeGameSocket.Handle).RequireAuthorization();
app.MapGet("/html5/ws", NativeGameSocket.Handle).RequireAuthorization();
app.Run();
