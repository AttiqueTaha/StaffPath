using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

public class UserRepository(AppDatabase db) : IUserRepository
{
    private const int SqliteConstraint = 19;
    private const string Columns = "Id, Name, Email, IsActive, MustChangePassword, PasswordHash, SessionVersion, CreatedAt";
    private const string Select = $"SELECT {Columns}, (SELECT group_concat(Role) FROM UserRoles WHERE UserId = Users.Id) FROM Users";

    public async Task<bool> AnyAsync(CancellationToken ct) =>
        (await db.QueryAsync("SELECT 1 FROM Users LIMIT 1", r => r.GetInt32(0), ct)).Count > 0;

    public Task<List<User>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"{Select} ORDER BY Name", Read, ct);

    public async Task<User?> GetAsync(string id, CancellationToken ct) =>
        (await db.QueryAsync($"{Select} WHERE Id = $id", Read, ct, ("$id", id))).FirstOrDefault();

    public async Task<User?> FindByEmailAsync(string email, CancellationToken ct) =>
        (await db.QueryAsync($"{Select} WHERE Email = $email", Read, ct, ("$email", email))).FirstOrDefault();

    public Task<bool> TryAddAsync(User user, bool onlyIfFirst, CancellationToken ct) => SaveAsync(user, $"""
        INSERT OR IGNORE INTO Users ({Columns})
        SELECT $id, $name, $email, $active, $mustChange, $hash, $version, $created
        WHERE $onlyIfFirst = 0 OR NOT EXISTS (SELECT 1 FROM Users)
        """, ct, ("$onlyIfFirst", onlyIfFirst));

    public Task<bool> TryUpdateAsync(User user, CancellationToken ct) => SaveAsync(user, """
        UPDATE Users SET Name = $name, Email = $email, IsActive = $active, MustChangePassword = $mustChange, PasswordHash = $hash, SessionVersion = $version
        WHERE Id = $id
        """, ct);

    // Every table that records who did something refers to Users, so the database itself refuses to
    // delete someone with a history. Tables added later are covered without a change here.
    public async Task<bool> TryDeleteAsync(string id, CancellationToken ct)
    {
        try
        {
            return await db.ExecuteAsync("DELETE FROM Users WHERE Id = $id", ct, ("$id", id)) > 0;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraint)
        {
            return false;
        }
    }

    // Undone if nothing was saved, or if it would leave no active admin.
    private async Task<bool> SaveAsync(User user, string sql, CancellationToken ct, params (string, object?)[] extra)
    {
        await using var conn = await db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        if (await Run(sql, [.. extra, .. Values(user)]) == 0) return false;
        await Run("DELETE FROM UserRoles WHERE UserId = $id", ("$id", user.Id));
        foreach (var role in user.Roles)
            await Run("INSERT INTO UserRoles (UserId, Role) VALUES ($id, $role)", ("$id", user.Id), ("$role", role.ToString()));

        await using var admins = AppDatabase.Command(conn,
            "SELECT 1 FROM Users JOIN UserRoles ON UserId = Id WHERE Role = 'Admin' AND IsActive = 1 LIMIT 1");
        admins.Transaction = tx;
        if (await admins.ExecuteScalarAsync(ct) is null) return false;

        await tx.CommitAsync(ct);
        return true;

        async Task<int> Run(string statement, params (string, object?)[] args)
        {
            await using var cmd = AppDatabase.Command(conn, statement, args);
            cmd.Transaction = tx;
            return await cmd.ExecuteNonQueryAsync(ct);
        }
    }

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
        ("$id", u.Id), ("$name", u.Name), ("$email", u.Email), ("$active", u.IsActive),
        ("$mustChange", u.MustChangePassword), ("$hash", u.PasswordHash), ("$version", u.SessionVersion), ("$created", Stored(u.CreatedAt)),
    ];

    private static string Stored(DateTime t) => t.ToString("o", CultureInfo.InvariantCulture);

    private static DateTime Parse(string s) => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private static User Read(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(8).Split(',').Select(Enum.Parse<Role>).Order().ToList(),
        r.GetBoolean(3), r.GetBoolean(4), r.GetString(5), r.GetString(6), Parse(r.GetString(7)));
}
