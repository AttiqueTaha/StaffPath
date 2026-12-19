using TalentMatch.Application.Jobs;

namespace TalentMatch.Application.Abstractions;

public interface ICandidateRepository
{
    // Newest first.
    Task<List<Candidate>> ListAsync(CancellationToken ct);
    Task<CandidateDetail?> GetAsync(string id, CancellationToken ct);
    Task<Candidate?> FindByHashAsync(string contentHash, CancellationToken ct);

    // Saves the candidate, marks a possible duplicate and adds them to the job they were sent for, in
    // one step. Null if this exact resume was already added. contentHash identifies it.
    Task<Candidate?> TryAddAsync(
        CandidateDetail candidate, string contentHash, List<string> chunks, List<float[]> vectors, NewApplication? application, CancellationToken ct);

    Task DeleteAsync(IEnumerable<string> ids, CancellationToken ct);
    Task SetCategoryAsync(IEnumerable<string> ids, string? categoryId, CancellationToken ct);
    Task SetSeniorityAsync(IEnumerable<string> ids, Seniority? seniority, CancellationToken ct);
    Task SetActiveAsync(IEnumerable<string> ids, bool active, CancellationToken ct);

    // Applies the user's answer about a possible duplicate. False if there is no open question.
    Task<bool> ResolveDuplicateAsync(string id, DuplicateChoice keep, CancellationToken ct);

    // Active people only, with the best passage for each.
    Task<List<CandidateHit>> SearchAsync(float[] query, int limit, double minYears, CancellationToken ct);

    // First-pass order for a job: how well each resume's best passage matches each requirement,
    // averaged. Cheap, so it can run over everyone to decide who gets the detailed check.
    Task<List<string>> OrderByRequirementFitAsync(List<float[]> requirements, CancellationToken ct);
}
