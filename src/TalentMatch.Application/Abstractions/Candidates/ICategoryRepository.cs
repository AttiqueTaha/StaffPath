namespace TalentMatch.Application.Abstractions;

public interface ICategoryRepository
{
    Task<List<Category>> ListAsync(CancellationToken ct);

    // Null or false if the name is taken. Names are compared without case.
    Task<Category?> AddAsync(string name, CancellationToken ct);
    Task<bool> RenameAsync(string id, string name, CancellationToken ct);

    // Candidates and jobs in the category are kept, without one.
    Task<bool> DeleteAsync(string id, CancellationToken ct);
}
