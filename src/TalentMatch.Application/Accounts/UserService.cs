using System.Security.Cryptography;

namespace TalentMatch.Application.Accounts;

// What an admin can do with accounts.
public class UserService(IUserRepository users, IPasswordHasher passwords, ICurrentUser me, TimeProvider time)
{
    public const string DemoEmployee = "employee@demo.example";
    public const string DemoManager = "manager@demo.example";

    private static readonly (string Name, string Email, Role Role)[] Demo =
    [
        ("Dana Admin", "admin@demo.example", Role.Admin),
        ("Morgan Manager", DemoManager, Role.HrManager),
        ("Harper HR", "hr@demo.example", Role.Hr),
        ("Emery Employee", DemoEmployee, Role.Employee),
    ];

    public async Task<UserView> CreateAsync(string name, string email, IEnumerable<Role> roles, string temporaryPassword, CancellationToken ct)
    {
        var user = NewUser(name, email, roles, temporaryPassword, mustChangePassword: true);
        if (!await users.TryAddAsync(user, onlyIfFirst: false, ct))
            throw new RejectedException($"{user.Email} already has an account.");
        return UserView.From(user);
    }

    // False if there is no such user. Changed roles or a deactivation applies at once.
    public async Task<bool> UpdateAsync(string id, string name, string email, IEnumerable<Role> roles, bool isActive, CancellationToken ct)
    {
        if (await users.GetAsync(id, ct) is not { } user) return false;

        email = Accounts.CheckEmail(email);
        if (await users.FindByEmailAsync(email, ct) is { } other && other.Id != id) throw new RejectedException($"{email} already has an account.");

        var updated = user with { Name = Accounts.CheckName(name), Email = email, Roles = Accounts.CheckRoles(roles), IsActive = isActive };
        var accessChanged = !updated.Roles.SequenceEqual(user.Roles) || updated.IsActive != user.IsActive;
        if (accessChanged) updated = updated with { SessionVersion = Accounts.NewId() };

        if (!await users.TryUpdateAsync(updated, ct)) throw new RejectedException("The app needs at least one active admin.");
        if (accessChanged) await users.DeleteRefreshTokensOfAsync(id, ct);
        return true;
    }

    // Only for accounts that were never used, such as one added by mistake. Anyone with a history is
    // deactivated instead, so past records keep their name. False if there is no such user.
    public async Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        if (id == me.Id) throw new RejectedException("You can't delete your own account.");
        if (await users.GetAsync(id, ct) is not { } user) return false;
        if (!await users.TryDeleteAsync(id, ct))
            throw new RejectedException(
                $"{user.Name} can't be deleted, because the app's history mentions them: for example in a note, an interview, a referral or a job. Deactivate the account instead.");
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
            var user = NewUser(name, email, [role], password, mustChangePassword: false);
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

    private User NewUser(string name, string email, IEnumerable<Role> roles, string password, bool mustChangePassword) =>
        Accounts.NewUser(name, email, roles, passwords.Hash(Accounts.CheckPassword(password)), mustChangePassword, time.GetUtcNow().UtcDateTime);
}
