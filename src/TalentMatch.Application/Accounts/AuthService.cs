using System.Security.Cryptography;
using System.Text;

namespace TalentMatch.Application.Accounts;

public record UserView(string Id, string Name, string Email, Role Role, bool IsActive, bool MustChangePassword)
{
    public static UserView From(User u) => new(u.Id, u.Name, u.Email, u.Role, u.IsActive, u.MustChangePassword);
}

public record Session(string AccessToken, DateTime ExpiresAt, UserView User);

// Sign-in with two tokens: a short-lived JWT sent with every request, and a long-lived random
// refresh token that only buys a new JWT. Refresh tokens are stored as hashes and replaced on
// every use, so a stolen copy stops working once either side uses it.
public class AuthService(IUserRepository users, IPasswordHasher passwords, IAccessTokenIssuer tokens, TimeProvider time)
{
    public static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(7);

    // Two tabs can send the same token at the same moment. That isn't theft.
    private static readonly TimeSpan ReuseGrace = TimeSpan.FromSeconds(30);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    public async Task<(Session, string RefreshToken)> SetupAsync(string name, string email, string password, CancellationToken ct)
    {
        var admin = Accounts.NewUser(name, email, Role.Admin, passwords.Hash(Accounts.CheckPassword(password)), mustChangePassword: false, Now);
        if (!await users.TryAddAsync(admin, onlyIfFirst: true, ct))
            throw new RejectedException("This app is already set up. Sign in instead.");
        return await StartSessionAsync(admin, ct);
    }

    public async Task<(Session, string RefreshToken)> LoginAsync(string email, string password, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email.Trim(), ct);

        // Hash something even for unknown emails, so response time doesn't reveal who has an account.
        var matches = user is null ? passwords.Hash(password) == "" : passwords.Verify(user.PasswordHash, password);
        if (user is null || !matches || !user.IsActive)
            throw new NotSignedInException("That email and password don't match an active account.");

        return await StartSessionAsync(user, ct);
    }

    public async Task<(Session, string RefreshToken)> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        var found = refreshToken is null ? null : await users.UseRefreshTokenAsync(HashToken(refreshToken), Now, ct);
        var user = found is null ? null : await users.GetAsync(found.UserId, ct);
        if (found is null || user is null || !user.IsActive || found.ExpiresAt <= Now) throw Expired();

        if (found.UsedAt is { } usedAt && Now - usedAt > ReuseGrace)
        {
            // Someone is replaying an old token, so end every session this person has.
            await users.DeleteRefreshTokensOfAsync(user.Id, ct);
            throw Expired();
        }

        return await StartSessionAsync(user, ct);
    }

    public Task LogoutAsync(string? refreshToken, CancellationToken ct) =>
        refreshToken is null ? Task.CompletedTask : users.DeleteRefreshTokenAsync(HashToken(refreshToken), ct);

    public async Task<(Session, string RefreshToken)> ChangePasswordAsync(
        string userId, string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await users.GetAsync(userId, ct) ?? throw Expired();
        if (!passwords.Verify(user.PasswordHash, currentPassword)) throw new RejectedException("Your current password isn't right.");
        if (currentPassword == newPassword) throw new RejectedException("Choose a password you haven't just used.");

        user = user with
        {
            PasswordHash = passwords.Hash(Accounts.CheckPassword(newPassword)),
            MustChangePassword = false,
            SessionVersion = Accounts.NewId(),
        };
        await users.TryUpdateAsync(user, ct);
        await users.DeleteRefreshTokensOfAsync(user.Id, ct);
        return await StartSessionAsync(user, ct);
    }

    private async Task<(Session, string)> StartSessionAsync(User user, CancellationToken ct)
    {
        var refreshToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await users.SaveRefreshTokenAsync(HashToken(refreshToken), user.Id, Now + RefreshLifetime, ct);

        var (token, expiresAt) = tokens.Issue(user);
        return (new Session(token, expiresAt, UserView.From(user)), refreshToken);
    }

    // A plain hash is enough here: the token is 256 random bits, so it can't be guessed.
    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static NotSignedInException Expired() => new("Your session has ended. Sign in again.");
}
