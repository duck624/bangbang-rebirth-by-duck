namespace BangBang.Contracts;

public sealed record LoginRequest(string Username, string Password);
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, string? ConfirmPassword);
public sealed record SelectionRequest(int TankId);
public sealed record CreateRoomRequest(int TankId);
public sealed record JoinRoomRequest(int TankId);
public sealed record PlayerProfile(string Username, int SelectedTankId, int CompletedMatches, long AccountId = 0);
public sealed record MemberView(string Username, int TankId);
public sealed record RoomView(string Id, string Host, string Phase, IReadOnlyList<MemberView> Members);
public sealed record InputMessage(long Sequence, float MoveX, float MoveY, bool Fire, float AimX, float AimY);
public sealed record ActorView(int Id, string Name, int TankId, float X, float Y, decimal Hp, decimal MaxHp,
    decimal Attack, long NextFireAt, bool Bot);
public sealed record ShotView(long Id, int Owner, float X, float Y, float TargetX, float TargetY, decimal Damage);
public sealed record MatchView(string Type, string RoomId, long Tick, long TimeMs, string Phase,
    IReadOnlyList<ActorView> Actors, IReadOnlyList<ShotView> Shots);
public sealed record SocketNotice(string Type, string Code, string Message);
