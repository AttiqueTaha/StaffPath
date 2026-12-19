using TalentMatch.Application.Candidates;

namespace TalentMatch.Application.Hiring;

public record MyInterview(Interview Interview, Candidate Candidate, string ResumeText, List<Requirement> Requirements, List<Verdict> Verdicts);

public record ReferralStage(string JobTitle, Stage Stage);

// Deliberately small: no score, reasons, notes or feedback.
public record Referral(string CandidateName, string FileName, DateTime AddedAt, List<ReferralStage> Stages);

// What every employee can do: interviews assigned to them, and people they referred. Everything
// is looked up by the signed-in user's id, so nobody can open someone else's.
public class MyWorkService(
    ICurrentUser user, IHiringRepository hiring, ICandidateRepository candidates, IJobRepository jobs, CandidateIngestionService ingestion)
{
    public Task<List<Interview>> ListInterviewsAsync(CancellationToken ct) => hiring.ListAssignedInterviewsAsync(user.Id, ct);

    // Null if it doesn't exist or belongs to someone else.
    public async Task<MyInterview?> GetInterviewAsync(string id, CancellationToken ct)
    {
        if (await FindMineAsync(id, ct) is not { } interview) return null;
        if (await candidates.GetAsync(interview.CandidateId, ct) is not { } detail) return null;
        if (await jobs.GetAsync(interview.JobId, ct) is not { } job) return null;

        var verdicts = (await jobs.GetEvaluationsAsync(job.Id, ct)).GetValueOrDefault(detail.Candidate.Id, []);
        return new MyInterview(interview, detail.Candidate, detail.ResumeText, job.Requirements, verdicts);
    }

    public async Task<bool> GiveFeedbackAsync(string id, string feedback, int rating, CancellationToken ct)
    {
        if (await FindMineAsync(id, ct) is not { } i) return false;
        if (feedback.Trim() == "") throw new RejectedException("Write a few words of feedback.");

        return await hiring.UpdateInterviewAsync(id,
            HiringService.Check(new InterviewDetails(i.CandidateId, i.StartsAt, user.Id, feedback, rating)), ct);
    }

    public Task<List<Referral>> ListReferralsAsync(CancellationToken ct) => hiring.ListReferralsAsync(user.Id, ct);

    public Task ReferAsync(string fileName, Stream pdf, CancellationToken ct) => ingestion.IngestAsync(fileName, pdf, user.Id, ct);

    private async Task<Interview?> FindMineAsync(string id, CancellationToken ct) =>
        (await hiring.ListAssignedInterviewsAsync(user.Id, ct)).FirstOrDefault(i => i.Id == id);
}
