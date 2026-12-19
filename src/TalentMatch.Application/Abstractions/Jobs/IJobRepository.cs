namespace TalentMatch.Application.Abstractions;

public interface IJobRepository
{
    Task AddAsync(Job job, CancellationToken ct);
    Task<List<Job>> ListAsync(CancellationToken ct);
    Task<Job?> GetAsync(string id, CancellationToken ct);
    Task UpdateRequirementsAsync(string id, List<Requirement> requirements, CancellationToken ct);
    Task<bool> SetCategoryAsync(string id, string? categoryId, CancellationToken ct);
    Task<bool> DeleteAsync(string id, CancellationToken ct);

    Task SaveEvaluationAsync(string jobId, string candidateId, List<Verdict> verdicts, CancellationToken ct);
    Task<Dictionary<string, List<Verdict>>> GetEvaluationsAsync(string jobId, CancellationToken ct);

    // Only people past the New stage have an entry.
    Task<Dictionary<string, JobApplication>> GetApplicationsAsync(string jobId, CancellationToken ct);

    // Moves people to a stage and records each real change in their timeline.
    Task SetStageAsync(string jobId, IEnumerable<string> candidateIds, Stage stage, string? rejectReason, string userId, CancellationToken ct);
}
