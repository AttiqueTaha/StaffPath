using TalentMatch.Application.Candidates;

namespace TalentMatch.Application.Company;

// Managing the company's own lists.
public class ListService(IListRepository lists)
{
    public async Task<ListItem> AddAsync(ListKind kind, string name, CancellationToken ct) =>
        await lists.AddAsync(kind, name = Check(kind, name), ct) ?? throw Taken(name);

    public async Task RenameAsync(ListKind kind, string id, string name, CancellationToken ct)
    {
        if (!await lists.RenameAsync(kind, id, name = Check(kind, name), ct)) throw Taken(name);
    }

    // Skips names that exist already.
    public async Task AddStarterAsync(ListKind kind, string starter, CancellationToken ct)
    {
        if (!ListStarters.For(kind).TryGetValue(starter, out var names)) throw new RejectedException($"There is no list called {starter}.");
        foreach (var name in names) await lists.AddAsync(kind, name, ct);
    }

    // False if either no longer exists.
    public async Task<bool> MergeAsync(ListKind kind, string id, string intoId, CancellationToken ct)
    {
        if (id == intoId) throw new RejectedException("Choose a different one to merge into.");
        return await lists.MergeAsync(kind, id, intoId, ct);
    }

    private static string Check(ListKind kind, string name)
    {
        name = name.Trim();
        if (name == "") throw new RejectedException("Type a name.");
        if (name.Length > 40) throw new RejectedException("Keep names under 40 characters.");

        // The AI answers with this word when no category fits.
        if (kind == ListKind.Categories && name.Equals(CategorizationService.NoneFits, StringComparison.OrdinalIgnoreCase))
            throw new RejectedException($"{name} can't be used as a category name.");
        return name;
    }

    private static RejectedException Taken(string name) => new($"{name} is already in the list.");
}
