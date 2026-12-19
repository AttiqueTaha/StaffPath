namespace TalentMatch.Application.Abstractions;

public interface IListRepository
{
    // By name.
    Task<List<ListItem>> ListAsync(ListKind kind, CancellationToken ct);

    // Null or false if the name is taken. Names are compared without case.
    Task<ListItem?> AddAsync(ListKind kind, string name, CancellationToken ct);
    Task<bool> RenameAsync(ListKind kind, string id, string name, CancellationToken ct);

    // Moves everything that uses the first to the other, then deletes the first. False if either is gone.
    Task<bool> MergeAsync(ListKind kind, string id, string intoId, CancellationToken ct);

    // Whatever used it is kept, without one.
    Task<bool> DeleteAsync(ListKind kind, string id, CancellationToken ct);
}
