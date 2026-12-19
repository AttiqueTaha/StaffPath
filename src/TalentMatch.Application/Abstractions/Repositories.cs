using TalentMatch.Application.Hiring;

namespace TalentMatch.Application.Abstractions;

public interface ICandidateRepository
{
    // Newest first.
    Task<List<Candidate>> ListAsync(CancellationToken ct);
    Task<CandidateDetail?> GetAsync(string id, CancellationToken ct);
    Task<bool> ExistsWithHashAsync(string contentHash, CancellationToken ct);

    // Saves the candidate and marks a possible duplicate, in one step. Null if this exact resume
    // was already added. contentHash identifies it.
    Task<Candidate?> TryAddAsync(
        CandidateDetail candidate, string contentHash, List<string> chunks, List<float[]> vectors, string? referrerId, CancellationToken ct);

    Task DeleteAsync(IEnumerable<string> ids, CancellationToken ct);
    Task SetCategoryAsync(IEnumerable<string> ids, string? categoryId, CancellationToken ct);
    Task SetActiveAsync(IEnumerable<string> ids, bool active, CancellationToken ct);

    // Applies the user's answer about a possible duplicate. False if there is no open question.
    Task<bool> ResolveDuplicateAsync(string id, DuplicateChoice keep, CancellationToken ct);

    // Active people only, with the best passage for each.
    Task<List<CandidateHit>> SearchAsync(float[] query, int limit, double minYears, CancellationToken ct);

    // First-pass order for a job: how well each resume's best passage matches each requirement,
    // averaged. Cheap, so it can run over everyone to decide who gets the detailed check.
    Task<List<string>> OrderByRequirementFitAsync(List<float[]> requirements, CancellationToken ct);
}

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

public interface ICategoryRepository
{
    Task<List<Category>> ListAsync(CancellationToken ct);

    // Null or false if the name is taken. Names are compared without case.
    Task<Category?> AddAsync(string name, CancellationToken ct);
    Task<bool> RenameAsync(string id, string name, CancellationToken ct);

    // Candidates and jobs in the category are kept, without one.
    Task<bool> DeleteAsync(string id, CancellationToken ct);
}

// What people did, as opposed to what the AI worked out.
public interface IHiringRepository
{
    Task<HiringRecord> GetRecordAsync(string candidateId, CancellationToken ct);
    Task<bool> AddNoteAsync(string candidateId, string text, string userId, CancellationToken ct);

    // Stage changes are a record of what happened, so only notes can be deleted. With an
    // authorId, only that person's own.
    Task<bool> DeleteNoteAsync(string id, string? authorId, CancellationToken ct);

    Task<List<Interview>> ListInterviewsAsync(string jobId, CancellationToken ct);
    Task<List<Interview>> ListAssignedInterviewsAsync(string userId, CancellationToken ct);
    Task<List<Referral>> ListReferralsAsync(string userId, CancellationToken ct);
    Task<bool> AddInterviewAsync(string jobId, InterviewDetails details, CancellationToken ct);
    Task<bool> UpdateInterviewAsync(string id, InterviewDetails details, CancellationToken ct);
    Task<bool> DeleteInterviewAsync(string id, CancellationToken ct);
    Task<Dashboard> GetDashboardAsync(DateTime now, CancellationToken ct);
}

public interface IConversationStore
{
    List<ChatMessage> GetHistory(string conversationId);
    void Append(string conversationId, ChatMessage question, ChatMessage answer);
}
