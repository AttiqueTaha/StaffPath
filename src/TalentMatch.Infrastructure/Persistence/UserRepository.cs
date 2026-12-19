using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

public class UserRepository(AppDatabase db) : IUserRepository
{
    private const string Columns = "Id, Name, Email, Role, IsActive, MustChangePassword, PasswordHash, SessionVersion, CreatedAt";

    public async Task<bool> AnyAsync(CancellationToken ct) =>
        (await db.QueryAsync("SELECT 1 FROM Users LIMIT 1", r => r.GetInt32(0), ct)).Count > 0;

    public Task<List<User>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"SELECT {Columns} FROM Users ORDER BY Name", Read, ct);

    public async Task<User?> GetAsync(string id, CancellationToken ct) =>
        (await db.QueryAsync($"SELECT {Columns} FROM Users WHERE Id = $id", Read, ct, ("$id", id))).FirstOrDefault();

    public async Task<User?> FindByEmailAsync(string email, CancellationToken ct) =>
        (await db.QueryAsync($"SELECT {Columns} FROM Users WHERE Email = $email", Read, ct, ("$email", email))).FirstOrDefault();

    public async Task<bool> TryAddAsync(User user, bool onlyIfFirst, CancellationToken ct) => await db.ExecuteAsync($"""
        INSERT OR IGNORE INTO Users ({Columns})
        SELECT $id, $name, $email, $role, $active, $mustChange, $hash, $version, $created
        WHERE $onlyIfFirst = 0 OR NOT EXISTS (SELECT 1 FROM Users)
        """, ct, [("$onlyIfFirst", onlyIfFirst), .. Values(user)]) > 0;

    public async Task<bool> TryUpdateAsync(User user, CancellationToken ct) => await db.ExecuteAsync("""
        UPDATE Users SET Name = $name, Role = $role, IsActive = $active, MustChangePassword = $mustChange,
            PasswordHash = $hash, SessionVersion = $version
        WHERE Id = $id AND (($role = 'Admin' AND $active = 1)
            OR EXISTS (SELECT 1 FROM Users WHERE Id <> $id AND Role = 'Admin' AND IsActive = 1))
        """, ct, Values(user)) > 0;

    // Old tokens are cleared here because this runs at every sign-in.
    public Task SaveRefreshTokenAsync(string tokenHash, string userId, DateTime expiresAt, CancellationToken ct) => db.ExecuteAsync("""
        DELETE FROM RefreshTokens WHERE ExpiresAt < $now;
        INSERT INTO RefreshTokens (TokenHash, UserId, ExpiresAt) VALUES ($hash, $user, $expires);
        """, ct, ("$hash", tokenHash), ("$user", userId), ("$expires", Stored(expiresAt)), ("$now", Stored(DateTime.UtcNow)));

    public async Task<RefreshToken?> UseRefreshTokenAsync(string tokenHash, DateTime now, CancellationToken ct)
    {
        await using var conn = await db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        RefreshToken? found = null;
        await using (var find = AppDatabase.Command(conn, "SELECT UserId, ExpiresAt, UsedAt FROM RefreshTokens WHERE TokenHash = $hash", ("$hash", tokenHash)))
        {
            find.Transaction = tx;
            await using var r = await find.ExecuteReaderAsync(ct);
            if (await r.ReadAsync(ct)) found = new RefreshToken(r.GetString(0), Parse(r.GetString(1)), r.IsDBNull(2) ? null : Parse(r.GetString(2)));
        }

        await using var mark = AppDatabase.Command(conn,
            "UPDATE RefreshTokens SET UsedAt = $now WHERE TokenHash = $hash AND UsedAt IS NULL", ("$hash", tokenHash), ("$now", Stored(now)));
        mark.Transaction = tx;
        await mark.ExecuteNonQueryAsync(ct);

        await tx.CommitAsync(ct);
        return found;
    }

    public Task DeleteRefreshTokenAsync(string tokenHash, CancellationToken ct) =>
        db.ExecuteAsync("DELETE FROM RefreshTokens WHERE TokenHash = $hash", ct, ("$hash", tokenHash));

    public Task DeleteRefreshTokensOfAsync(string userId, CancellationToken ct) =>
        db.ExecuteAsync("DELETE FROM RefreshTokens WHERE UserId = $user", ct, ("$user", userId));

    private static (string, object?)[] Values(User u) =>
    [
        ("$id", u.Id), ("$name", u.Name), ("$email", u.Email), ("$role", u.Role.ToString()), ("$active", u.IsActive),
        ("$mustChange", u.MustChangePassword), ("$hash", u.PasswordHash), ("$version", u.SessionVersion), ("$created", Stored(u.CreatedAt)),
    ];

    private static string Stored(DateTime t) => t.ToString("o", CultureInfo.InvariantCulture);

    private static DateTime Parse(string s) => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private static User Read(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetString(2), Enum.Parse<Role>(r.GetString(3)),
        r.GetBoolean(4), r.GetBoolean(5), r.GetString(6), r.GetString(7), Parse(r.GetString(8)));
}
