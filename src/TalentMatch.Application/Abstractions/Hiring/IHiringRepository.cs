using TalentMatch.Application.Hiring;

namespace TalentMatch.Application.Abstractions;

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
