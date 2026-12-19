using System.Net.Mail;
using System.Security.Cryptography;

namespace TalentMatch.Application.Accounts;

public record DemoUsers(string Password, List<UserView> Users);

public static class Accounts
{
    private const int MinPasswordLength = 10;

    public static string NewId() => Guid.NewGuid().ToString("N");

    public static User NewUser(string name, string email, Role role, string passwordHash, bool mustChangePassword, DateTime now) =>
        new(NewId(), CheckName(name), CheckEmail(email), role, true, mustChangePassword, passwordHash, NewId(), now);

    public static string CheckName(string name) =>
        name.Trim() is { Length: > 0 and <= 100 } n ? n : throw new RejectedException("Enter a name of up to 100 characters.");

    // Length matters more than symbols, so there are no rules about character types.
    public static string CheckPassword(string password) =>
        password.Length is >= MinPasswordLength and <= 200
            ? password
            : throw new RejectedException($"Use a password of at least {MinPasswordLength} characters.");

    private static string CheckEmail(string email) =>
        MailAddress.TryCreate(email.Trim(), out var a) && a.Address == email.Trim() && a.Address.Length <= 200
            ? a.Address
            : throw new RejectedException("Enter a valid email address.");
}

// What an admin can do with accounts.
public class UserService(IUserRepository users, IPasswordHasher passwords, TimeProvider time)
{
    private static readonly (string Name, string Email, Role Role)[] Demo =
    [
        ("Dana Admin", "admin@demo.example", Role.Admin),
        ("Morgan Manager", "manager@demo.example", Role.HrManager),
        ("Harper HR", "hr@demo.example", Role.Hr),
        ("Emery Employee", "employee@demo.example", Role.Employee),
    ];

    public async Task<UserView> CreateAsync(string name, string email, Role role, string temporaryPassword, CancellationToken ct)
    {
        var user = NewUser(name, email, role, temporaryPassword, mustChangePassword: true);
        if (!await users.TryAddAsync(user, onlyIfFirst: false, ct))
            throw new RejectedException($"{user.Email} already has an account.");
        return UserView.From(user);
    }

    // False if there is no such user. A changed role or a deactivation applies at once.
    public async Task<bool> UpdateAsync(string id, string name, Role role, bool isActive, CancellationToken ct)
    {
        if (await users.GetAsync(id, ct) is not { } user) return false;

        var updated = user with { Name = Accounts.CheckName(name), Role = role, IsActive = isActive };
        var accessChanged = updated.Role != user.Role || updated.IsActive != user.IsActive;
        if (accessChanged) updated = updated with { SessionVersion = Accounts.NewId() };

        if (!await users.TryUpdateAsync(updated, ct)) throw new RejectedException("The app needs at least one active admin.");
        if (accessChanged) await users.DeleteRefreshTokensOfAsync(id, ct);
        return true;
    }

    public async Task<bool> ResetPasswordAsync(string id, string temporaryPassword, CancellationToken ct)
    {
        if (await users.GetAsync(id, ct) is not { } user) return false;

        await users.TryUpdateAsync(user with
        {
            PasswordHash = passwords.Hash(Accounts.CheckPassword(temporaryPassword)),
            MustChangePassword = true,
            SessionVersion = Accounts.NewId(),
        }, ct);
        await users.DeleteRefreshTokensOfAsync(id, ct);
        return true;
    }

    // One account per role with a random password, shown once. Asking again sets a new password.
    public async Task<DemoUsers> CreateDemoUsersAsync(CancellationToken ct)
    {
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
        var result = new List<UserView>();

        foreach (var (name, email, role) in Demo)
        {
            var user = NewUser(name, email, role, password, mustChangePassword: false);
            if (!await users.TryAddAsync(user, onlyIfFirst: false, ct))
            {
                var existing = (await users.FindByEmailAsync(email, ct))!;
                user = user with { Id = existing.Id, CreatedAt = existing.CreatedAt };
                await users.TryUpdateAsync(user, ct);
                await users.DeleteRefreshTokensOfAsync(user.Id, ct);
            }

            result.Add(UserView.From(user));
        }

        return new DemoUsers(password, result);
    }

    private User NewUser(string name, string email, Role role, string password, bool mustChangePassword) =>
        Accounts.NewUser(name, email, role, passwords.Hash(Accounts.CheckPassword(password)), mustChangePassword, time.GetUtcNow().UtcDateTime);
}
