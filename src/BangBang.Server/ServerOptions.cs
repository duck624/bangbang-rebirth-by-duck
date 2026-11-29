using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace BangBang.Server;

public sealed class ProxyOptions
{
    public bool Enabled { get; set; }
    public int ForwardLimit { get; set; } = 1;
    public string[] KnownProxies { get; set; } = [];
    public string[] KnownNetworks { get; set; } = [];
    public string[] AllowedHosts { get; set; } = [];
    public bool RequireHttpsInProduction { get; set; } = true;

    public ForwardedHeadersOptions BuildForwardedHeaders()
    {
        if (ForwardLimit is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(ForwardLimit), "BangBang:Proxy:ForwardLimit phải trong khoảng 1..5.");

        var opts = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = ForwardLimit
        };
        opts.KnownIPNetworks.Clear();
        opts.KnownProxies.Clear();

        foreach (string raw in KnownProxies)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            if (!IPAddress.TryParse(raw.Trim(), out var ip))
                throw new ArgumentException($"BangBang:Proxy:KnownProxies chứa IP không hợp lệ: '{raw}'.");
            opts.KnownProxies.Add(ip);
        }

        foreach (string raw in KnownNetworks)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            if (!System.Net.IPNetwork.TryParse(raw.Trim(), out var net))
                throw new ArgumentException($"BangBang:Proxy:KnownNetworks chứa CIDR không hợp lệ: '{raw}'.");
            opts.KnownIPNetworks.Add(net);
        }

        if (Enabled && opts.KnownProxies.Count == 0 && opts.KnownIPNetworks.Count == 0)
            throw new InvalidOperationException("BangBang:Proxy:Enabled=true yêu cầu khai báo rõ KnownProxies hoặc KnownNetworks; không chấp nhận tin mọi proxy.");

        return opts;
    }

    public bool IsHostAllowed(string? host, PathString path, bool isDirectLoopback)
    {
        var allowed = AllowedHosts
            .Where(h => !string.IsNullOrWhiteSpace(h))
            .Select(h => h.Trim())
            .ToArray();
        if (allowed.Length == 0)
            return true;

        string normalizedHost = (host ?? "").Trim();
        if (allowed.Any(h => string.Equals(h, normalizedHost, StringComparison.OrdinalIgnoreCase)))
            return true;

        // Allow direct loopback probes (container HEALTHCHECK and local SSH admin ops) without relaxing external Host checks.
        bool isLoopbackHost = normalizedHost.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || normalizedHost.Equals("127.0.0.1", StringComparison.Ordinal)
            || normalizedHost.Equals("::1", StringComparison.Ordinal);
        bool isInternalOpsPath = path.StartsWithSegments("/health") || path.StartsWithSegments("/api/admin");
        return isDirectLoopback && isLoopbackHost && isInternalOpsPath;
    }
}

public sealed class HealthOptions
{
    public int DbProbeTimeoutMs { get; set; } = 2000;

    public void Validate()
    {
        if (DbProbeTimeoutMs is < 200 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(DbProbeTimeoutMs), "BangBang:Health:DbProbeTimeoutMs phải trong khoảng 200..10000 ms.");
    }
}

public sealed class RateLimitOptions
{
    public int AuthPermitsPerMinute { get; set; } = 15;
    public int ChangePasswordPermitsPerMinute { get; set; } = 5;
    public int ReadPermitsPerMinute { get; set; } = 120;
    public int WritePermitsPerMinute { get; set; } = 60;
    public int RoomPermitsPerMinute { get; set; } = 30;
    public int GateFramesPerSecond { get; set; } = 100;

    public void Validate()
    {
        if (AuthPermitsPerMinute is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(AuthPermitsPerMinute));
        if (ChangePasswordPermitsPerMinute is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(ChangePasswordPermitsPerMinute));
        if (ReadPermitsPerMinute is < 1 or > 5000) throw new ArgumentOutOfRangeException(nameof(ReadPermitsPerMinute));
        if (WritePermitsPerMinute is < 1 or > 2000) throw new ArgumentOutOfRangeException(nameof(WritePermitsPerMinute));
        if (RoomPermitsPerMinute is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(RoomPermitsPerMinute));
        if (GateFramesPerSecond is < 10 or > 500) throw new ArgumentOutOfRangeException(nameof(GateFramesPerSecond));
    }
}
