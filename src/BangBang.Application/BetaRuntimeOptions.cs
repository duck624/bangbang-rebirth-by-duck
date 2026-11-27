namespace BangBang.Application;

/// <summary>
/// Configurable beta/production capacity limits. Defaults preserve existing local/test behavior;
/// production/beta deployments configure stricter limits via BangBang:Beta:* options.
/// </summary>
public sealed class BetaRuntimeOptions
{
    public int MaxActiveMatches { get; set; } = 128;
    public int MaxWaitingRooms { get; set; } = 128;
    public int MaxConnectedPlayers { get; set; } = 100;
    public int MaxHumansPerRoom { get; set; } = 10;
    public int PostMatchRetentionSeconds { get; set; } = 60;
    public int MaintenanceDrainTimeoutSeconds { get; set; } = 300;
    public bool DisableLabEndpoints { get; set; }
    public bool AllowRegistration { get; set; } = true;
    public string? RegistrationInviteCode { get; set; }

    public void Validate()
    {
        if (MaxActiveMatches is < 1 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(MaxActiveMatches), "BangBang:Beta:MaxActiveMatches phải trong khoảng 1..1024.");
        if (MaxWaitingRooms is < 1 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(MaxWaitingRooms), "BangBang:Beta:MaxWaitingRooms phải trong khoảng 1..1024.");
        if (MaxConnectedPlayers is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(MaxConnectedPlayers), "BangBang:Beta:MaxConnectedPlayers phải trong khoảng 1..10000.");
        if (MaxHumansPerRoom is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(MaxHumansPerRoom), "BangBang:Beta:MaxHumansPerRoom phải trong khoảng 1..10.");
        if (PostMatchRetentionSeconds is < 5 or > 600)
            throw new ArgumentOutOfRangeException(nameof(PostMatchRetentionSeconds), "BangBang:Beta:PostMatchRetentionSeconds phải trong khoảng 5..600 giây.");
        if (MaintenanceDrainTimeoutSeconds is < 10 or > 3600)
            throw new ArgumentOutOfRangeException(nameof(MaintenanceDrainTimeoutSeconds), "BangBang:Beta:MaintenanceDrainTimeoutSeconds phải trong khoảng 10..3600 giây.");
    }
}
