using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

public sealed record UserAccount(string Username, string PasswordHash, long SessionVersion = 1);
public sealed record LoginResult(bool Authenticated, long SessionVersion = 0);
public enum PasswordChangeOutcome { Changed, InvalidCurrentPassword, NotFound }
public sealed record PasswordChangeResult(PasswordChangeOutcome Outcome, long NewSessionVersion = 0);
public sealed class PasswordChangeException(string code, string message) : InvalidOperationException(message)
{
    public string Code { get; } = code;
}
public interface IAccountRepository
{
    Task<UserAccount?> FindAsync(string username, CancellationToken ct);
    Task<bool> CreateAsync(UserAccount account, CancellationToken ct);
    Task<PlayerProfile> GetProfileAsync(string username, CancellationToken ct);
    Task SetSelectionAsync(string username, int tankId, CancellationToken ct);
    Task<long?> GetSessionVersionAsync(string username, CancellationToken ct);
    Task<PasswordChangeResult> ChangePasswordAsync(string username, string currentPassword, string newPasswordHash, IPasswordService passwords, CancellationToken ct);
}
public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string password, string encoded);
}
public interface IContentRepository
{
    ContentCatalog Catalog { get; }
    TankDefinition GetTank(int tankId);
}
public sealed class AccountService(IAccountRepository repository, IPasswordService passwords, IContentRepository content)
{
    public async Task<bool> RegisterAsync(string username, string password, CancellationToken ct)
    {
        Validate(username, password);
        return await repository.CreateAsync(new(username, passwords.Hash(password)), ct);
    }
    public async Task<LoginResult> AuthenticateAsync(string username, string password, CancellationToken ct)
    {
        if (!ValidName(username) || password is null || password.Length > 128) return new(false, 0);
        var user = await repository.FindAsync(username, ct);
        // Perform equivalent work for unknown accounts; never log credentials.
        // Bind the returned SessionVersion to the exact snapshot whose PasswordHash was verified.
        string encoded = user?.PasswordHash ?? DummyHash;
        bool verified = passwords.Verify(password, encoded);
        return user is not null && verified ? new(true, user.SessionVersion) : new(false, 0);
    }
    public async Task<bool> LoginAsync(string username, string password, CancellationToken ct) =>
        (await AuthenticateAsync(username, password, ct)).Authenticated;
    private static readonly string DummyHash = new string('0', 1); // verifier still runs PBKDF2 on malformed hashes
    public Task<PlayerProfile> ProfileAsync(string username, CancellationToken ct) => repository.GetProfileAsync(username, ct);
    public Task<long?> GetSessionVersionAsync(string username, CancellationToken ct) => repository.GetSessionVersionAsync(username, ct);
    public async Task<long> ChangePasswordAsync(string username, string? currentPassword, string? newPassword, string? confirmPassword, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword) || string.IsNullOrEmpty(confirmPassword))
            throw new PasswordChangeException("missing_fields", "Vui lòng nhập đầy đủ mật khẩu hiện tại, mật khẩu mới và ô nhập lại.");
        if (newPassword.Length is < 8 or > 128)
            throw new PasswordChangeException("invalid_password_length", "Mật khẩu mới phải dài từ 8 đến 128 ký tự.");
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Any(char.IsControl))
            throw new PasswordChangeException("invalid_password_characters", "Mật khẩu mới không được chỉ gồm khoảng trắng hoặc chứa ký tự điều khiển không hỗ trợ.");
        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
            throw new PasswordChangeException("password_mismatch", "Mật khẩu nhập lại không khớp với mật khẩu mới.");
        if (string.Equals(newPassword, currentPassword, StringComparison.Ordinal))
            throw new PasswordChangeException("password_unchanged", "Mật khẩu mới phải khác mật khẩu hiện tại.");

        string newHash = passwords.Hash(newPassword);
        var result = await repository.ChangePasswordAsync(username, currentPassword, newHash, passwords, ct);
        return result.Outcome switch
        {
            PasswordChangeOutcome.Changed => result.NewSessionVersion,
            PasswordChangeOutcome.InvalidCurrentPassword => throw new PasswordChangeException("invalid_current_password", "Mật khẩu hiện tại không đúng. Vui lòng kiểm tra lại."),
            _ => throw new UnauthorizedAccessException("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại trước khi đổi mật khẩu.")
        };
    }
    public Task SelectAsync(string username, int tankId, CancellationToken ct)
    {
        _ = content.GetTank(tankId);
        return repository.SetSelectionAsync(username, tankId, ct);
    }
    public static void Validate(string username, string password)
    {
        if (!ValidName(username) || string.IsNullOrEmpty(password) || password.Length is < 8 or > 128)
            throw new ArgumentException("Tên 3–32 ký tự a-z, A-Z, 0-9, _; mật khẩu 8–128 ký tự.");
    }
    private static bool ValidName(string? username) => username is not null && username.Length is >= 3 and <= 32 &&
        username.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}
