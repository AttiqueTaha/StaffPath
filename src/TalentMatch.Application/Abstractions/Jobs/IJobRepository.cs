namespace TalentMatch.Application.Abstractions;

public interface IJobRepository
{
    Task AddAsync(Job job, CancellationToken ct);

    // Newest first.
    Task<List<Job>> ListAsync(CancellationToken ct);
    Task<Job?> GetAsync(string id, CancellationToken ct);
    Task<bool> DeleteAsync(string id, CancellationToken ct);

    // Everything on the job's form. Requirements, status and ranked groups have their own methods.
    Task UpdateDetailsAsync(Job job, CancellationToken ct);
    Task SetStatusAsync(string id, JobStatus status, CancellationToken ct);

    // Null leaves the library categories as they are. Ones that no longer exist are skipped.
    Task SetRankedGroupsAsync(
        string id, IReadOnlyList<CandidateGroup> groups, IReadOnlyCollection<string>? libraryCategoryIds, CancellationToken ct);

    Task UpdateRequirementsAsync(string id, List<Requirement> requirements, CancellationToken ct);

    // Saves a new checklist and drops the checks made against the old one.
    Task ReplaceRequirementsAsync(string id, List<Requirement> requirements, CancellationToken ct);

    Task AddEventAsync(string id, string userId, string text, CancellationToken ct);
    Task<List<JobEvent>> ListEventsAsync(string id, CancellationToken ct);

    // Saves nothing if the checklist was replaced while the check was running.
    Task SaveEvaluationAsync(string jobId, string candidateId, List<Verdict> verdicts, CancellationToken ct);
    Task<Dictionary<string, List<Verdict>>> GetEvaluationsAsync(string jobId, CancellationToken ct);

    // Everyone in the job's process, by candidate id.
    Task<Dictionary<string, JobApplication>> GetApplicationsAsync(string jobId, CancellationToken ct);
    Task<Dictionary<string, Dictionary<Stage, int>>> CountStagesAsync(CancellationToken ct);

    // Adds people at the New stage and records it in their timeline. Returns how many weren't in the
    // process already. userId is whoever added them, and the referrer if the source is Referred.
    Task<int> AddApplicantsAsync(string jobId, IEnumerable<string> candidateIds, ApplicationSource source, string userId, CancellationToken ct);

    // Undoes adding someone. Only people at the New stage without an interview; returns how many.
    Task<int> RemoveApplicantsAsync(string jobId, IEnumerable<string> candidateIds, string userId, CancellationToken ct);

    // Moves people to a stage and records each real change in their timeline. Someone from the library
    // joins the process first.
    Task SetStageAsync(string jobId, IEnumerable<string> candidateIds, Stage stage, string? rejectReason, string userId, CancellationToken ct);
}
