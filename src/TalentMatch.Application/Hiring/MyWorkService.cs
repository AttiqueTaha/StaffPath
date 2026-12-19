using TalentMatch.Application.Jobs;

namespace TalentMatch.Application.Hiring;

// What every employee can do: interviews assigned to them, and people they referred. Everything
// is looked up by the signed-in user's id, so nobody can open someone else's.
public class MyWorkService(
    ICurrentUser user, IHiringRepository hiring, ICandidateRepository candidates, IJobRepository jobs, ApplicantService applicants)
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

    public Task<List<OpenJob>> ListOpenJobsAsync(CancellationToken ct) => applicants.ListOpenAsync(ct);

    // Without a job, HR decides. False if there is no such job.
    public async Task<bool> ReferAsync(string? jobId, string fileName, Stream pdf, CancellationToken ct) =>
        (string.IsNullOrEmpty(jobId)
            ? await applicants.ReferWithoutJobAsync(fileName, pdf, ct)
            : await applicants.ReferAsync(jobId, fileName, pdf, ct)) is not null;

    private async Task<Interview?> FindMineAsync(string id, CancellationToken ct) =>
        (await hiring.ListAssignedInterviewsAsync(user.Id, ct)).FirstOrDefault(i => i.Id == id);
}
