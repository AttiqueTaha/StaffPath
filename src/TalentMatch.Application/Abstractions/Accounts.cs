namespace TalentMatch.Application.Abstractions;

public interface IUserRepository
{
    Task<bool> AnyAsync(CancellationToken ct);
    Task<List<User>> ListAsync(CancellationToken ct);
    Task<User?> GetAsync(string id, CancellationToken ct);
    Task<User?> FindByEmailAsync(string email, CancellationToken ct);

    // False if the email is taken or, for the first user, if any account already exists.
    Task<bool> TryAddAsync(User user, bool onlyIfFirst, CancellationToken ct);

    // False if this would leave no active admin.
    Task<bool> TryUpdateAsync(User user, CancellationToken ct);

    Task SaveRefreshTokenAsync(string tokenHash, string userId, DateTime expiresAt, CancellationToken ct);

    // Marks the token used and returns it as it was before, or null if unknown.
    Task<RefreshToken?> UseRefreshTokenAsync(string tokenHash, DateTime now, CancellationToken ct);
    Task DeleteRefreshTokenAsync(string tokenHash, CancellationToken ct);
    Task DeleteRefreshTokensOfAsync(string userId, CancellationToken ct);
}

public record RefreshToken(string UserId, DateTime ExpiresAt, DateTime? UsedAt);

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string hash, string password);
}

public interface IAccessTokenIssuer
{
    (string Token, DateTime ExpiresAt) Issue(User user);
}

// Whoever is making the current request.
public interface ICurrentUser
{
    string Id { get; }
    Role Role { get; }
}
