namespace TalentMatch.Infrastructure.Persistence;

public class CategoryRepository(AppDatabase db) : ICategoryRepository
{
    public Task<List<Category>> ListAsync(CancellationToken ct) =>
        db.QueryAsync("SELECT Id, Name FROM Categories ORDER BY Name", r => new Category(r.GetString(0), r.GetString(1)), ct);

    // Null if the name is taken. Names are compared without case.
    public async Task<Category?> AddAsync(string name, CancellationToken ct)
    {
        var category = new Category(Guid.NewGuid().ToString("N"), name);
        return await db.ExecuteAsync("INSERT OR IGNORE INTO Categories (Id, Name) VALUES ($id, $name)", ct,
            ("$id", category.Id), ("$name", name)) > 0 ? category : null;
    }

    public async Task<bool> RenameAsync(string id, string name, CancellationToken ct) =>
        await db.ExecuteAsync("UPDATE OR IGNORE Categories SET Name = $name WHERE Id = $id", ct, ("$id", id), ("$name", name)) > 0;

    // Candidates and jobs in the category are kept, without one.
    public async Task<bool> DeleteAsync(string id, CancellationToken ct) =>
        await db.ExecuteAsync("DELETE FROM Categories WHERE Id = $id", ct, ("$id", id)) > 0;
}
