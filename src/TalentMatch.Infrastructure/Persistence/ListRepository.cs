using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

// Every list has the same table shape, so one class serves them all. Table names come from the switch
// below, never from a request.
public class ListRepository(AppDatabase db) : IListRepository
{
    // The table, the column that refers to it, and the tables that have that column.
    private static (string Table, string Column, string[] UsedBy) Describe(ListKind kind) => kind switch
    {
        ListKind.Categories => ("Categories", "CategoryId", ["Candidates", "Jobs"]),
        ListKind.Departments => ("Departments", "DepartmentId", ["Jobs"]),
        ListKind.JobTypes => ("JobTypes", "JobTypeId", ["Jobs"]),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public Task<List<ListItem>> ListAsync(ListKind kind, CancellationToken ct) => db.QueryAsync(
        $"SELECT Id, Name FROM {Describe(kind).Table} ORDER BY Name COLLATE NOCASE", r => new ListItem(r.GetString(0), r.GetString(1)), ct);

    public async Task<ListItem?> AddAsync(ListKind kind, string name, CancellationToken ct)
    {
        var item = new ListItem(Guid.NewGuid().ToString("N"), name);
        return await db.ExecuteAsync($"INSERT OR IGNORE INTO {Describe(kind).Table} (Id, Name) VALUES ($id, $name)", ct,
            ("$id", item.Id), ("$name", name)) > 0 ? item : null;
    }

    public async Task<bool> RenameAsync(ListKind kind, string id, string name, CancellationToken ct) => await db.ExecuteAsync(
        $"UPDATE OR IGNORE {Describe(kind).Table} SET Name = $name WHERE Id = $id", ct, ("$id", id), ("$name", name)) > 0;

    public async Task<bool> MergeAsync(ListKind kind, string id, string intoId, CancellationToken ct)
    {
        var (table, column, usedBy) = Describe(kind);
        await using var conn = await db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);
        await using var cmd = AppDatabase.Command(conn, $"SELECT COUNT(*) FROM {table} WHERE Id IN ($id, $into)", ("$id", id), ("$into", intoId));
        cmd.Transaction = tx;
        if (Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) != 2) return false;

        cmd.CommandText = string.Concat(usedBy.Select(user => $"UPDATE {user} SET {column} = $into WHERE {column} = $id;"))
            + $"DELETE FROM {table} WHERE Id = $id;";

        // A job may already have both, so this one can't be a plain update.
        if (kind == ListKind.Categories)
            cmd.CommandText = "INSERT OR IGNORE INTO JobLibraryCategories SELECT JobId, $into FROM JobLibraryCategories WHERE CategoryId = $id;" + cmd.CommandText;
        await cmd.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(ListKind kind, string id, CancellationToken ct) =>
        await db.ExecuteAsync($"DELETE FROM {Describe(kind).Table} WHERE Id = $id", ct, ("$id", id)) > 0;
}
