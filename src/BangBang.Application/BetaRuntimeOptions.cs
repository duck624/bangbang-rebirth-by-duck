namespace BangBang.Application;

/// <summary>
/// Configurable beta/production capacity limits. Defaults preserve existing local/test behavior;
/// production/beta deployments configure stricter limits via BangBang:Beta:* options.
/// </summary>
public sealed class BetaRuntimeOptions
{
    public int MaxTotalRooms { get; set; } = 128;
    public int MaxActiveMatches { get; set; } = 128;
    public int MaxWaitingRooms { get; set; } = 128;
    public int MaxConnectedPlayers { get; set; } = 100;
    public int MaxHumansPerRoom { get; set; } = 10;
    public int MaxHumansPerPvpRoom { get; set; } = 10;
    public int MaxHumansPerBotRoom { get; set; } = 5;
    public int MaxActiveBots { get; set; } = 512;
    public int PostMatchRetentionSeconds { get; set; } = 60;
    public int MaintenanceDrainTimeoutSeconds { get; set; } = 300;
    public bool DisableLabEndpoints { get; set; }
    public bool AllowRegistration { get; set; } = true;
    public string? RegistrationInviteCode { get; set; }

    public int EffectiveMaxHumansPerPvpRoom => Math.Min(MaxHumansPerPvpRoom, MaxHumansPerRoom);
    public int EffectiveMaxHumansPerBotRoom => Math.Min(MaxHumansPerBotRoom, MaxHumansPerRoom);

    public void Validate()
    {
        if (MaxTotalRooms is < 1 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(MaxTotalRooms), "BangBang:Beta:MaxTotalRooms phải trong khoảng 1..1024.");
        if (MaxActiveMatches is < 1 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(MaxActiveMatches), "BangBang:Beta:MaxActiveMatches phải trong khoảng 1..1024.");
        if (MaxWaitingRooms is < 1 or > 1024)
            throw new ArgumentOutOfRangeException(nameof(MaxWaitingRooms), "BangBang:Beta:MaxWaitingRooms phải trong khoảng 1..1024.");
        if (MaxTotalRooms < MaxActiveMatches)
            throw new ArgumentOutOfRangeException(nameof(MaxTotalRooms), "BangBang:Beta:MaxTotalRooms không được nhỏ hơn MaxActiveMatches.");
        if (MaxConnectedPlayers is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(MaxConnectedPlayers), "BangBang:Beta:MaxConnectedPlayers phải trong khoảng 1..10000.");
        if (MaxHumansPerRoom is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(MaxHumansPerRoom), "BangBang:Beta:MaxHumansPerRoom phải trong khoảng 1..10.");
        if (MaxHumansPerPvpRoom is < 2 or > 10)
            throw new ArgumentOutOfRangeException(nameof(MaxHumansPerPvpRoom), "BangBang:Beta:MaxHumansPerPvpRoom phải trong khoảng 2..10.");
        if (MaxHumansPerBotRoom is < 1 or > 5)
            throw new ArgumentOutOfRangeException(nameof(MaxHumansPerBotRoom), "BangBang:Beta:MaxHumansPerBotRoom phải trong khoảng 1..5.");
        if (MaxActiveBots is < 0 or > 2048)
            throw new ArgumentOutOfRangeException(nameof(MaxActiveBots), "BangBang:Beta:MaxActiveBots phải trong khoảng 0..2048.");
        if (PostMatchRetentionSeconds is < 5 or > 600)
            throw new ArgumentOutOfRangeException(nameof(PostMatchRetentionSeconds), "BangBang:Beta:PostMatchRetentionSeconds phải trong khoảng 5..600 giây.");
        if (MaintenanceDrainTimeoutSeconds is < 10 or > 3600)
            throw new ArgumentOutOfRangeException(nameof(MaintenanceDrainTimeoutSeconds), "BangBang:Beta:MaintenanceDrainTimeoutSeconds phải trong khoảng 10..3600 giây.");
    }
}
