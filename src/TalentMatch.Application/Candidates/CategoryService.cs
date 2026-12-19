namespace TalentMatch.Application.Candidates;

public class CategoryService(ICategoryRepository categories)
{
    public async Task<Category> AddAsync(string name, CancellationToken ct) =>
        await categories.AddAsync(name = Check(name), ct) ?? throw Taken(name);

    public async Task RenameAsync(string id, string name, CancellationToken ct)
    {
        if (!await categories.RenameAsync(id, name = Check(name), ct)) throw Taken(name);
    }

    private static string Check(string name)
    {
        name = name.Trim();
        if (name == "") throw new RejectedException("Type a category name.");
        if (name.Length > 40) throw new RejectedException("Keep category names under 40 characters.");
        if (name.Equals(CategorizationService.NoneFits, StringComparison.OrdinalIgnoreCase))
            throw new RejectedException($"{name} can't be used as a category name.");
        return name;
    }

    private static RejectedException Taken(string name) => new($"There is already a category called {name}.");
}
