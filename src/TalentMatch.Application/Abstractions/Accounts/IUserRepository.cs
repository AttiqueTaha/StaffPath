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

    // False if anything in the app still refers to them, such as a note or an interview.
    Task<bool> TryDeleteAsync(string id, CancellationToken ct);

    Task SaveRefreshTokenAsync(string tokenHash, string userId, DateTime expiresAt, CancellationToken ct);

    // Marks the token used and returns it as it was before, or null if unknown.
    Task<RefreshToken?> UseRefreshTokenAsync(string tokenHash, DateTime now, CancellationToken ct);
    Task DeleteRefreshTokenAsync(string tokenHash, CancellationToken ct);
    Task DeleteRefreshTokensOfAsync(string userId, CancellationToken ct);
}
