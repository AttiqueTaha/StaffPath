using TalentMatch.Application.Jobs;

namespace TalentMatch.Application.Hiring;

// The rules for stages, interviews and notes.
public class HiringService(IHiringRepository hiring, IJobRepository jobs, ICurrentUser user, TimeProvider time)
{
    public async Task SetStageAsync(string jobId, List<string> candidateIds, Stage stage, string? reason, CancellationToken ct)
    {
        reason = stage == Stage.Rejected ? reason?.Trim() : null;
        if (stage == Stage.Rejected && string.IsNullOrEmpty(reason)) throw new RejectedException("Give a reason for rejecting.");
        if (reason?.Length > 500) throw new RejectedException("Keep the reason under 500 characters.");

        var current = await jobs.GetApplicationsAsync(jobId, ct);
        if (candidateIds.Any(id => !user.Roles.CanMove(current.GetValueOrDefault(id)?.Stage ?? Stage.New, stage)))
            throw new ForbiddenException("Only an HR manager can make or change offers and hires.");
        if (candidateIds.Any(id => !current.ContainsKey(id))) await RequireAcceptsPeopleAsync(jobId, ct);

        await jobs.SetStageAsync(jobId, candidateIds, stage, reason, user.Id, ct);
    }

    // False if the job or candidate no longer exists.
    public async Task<bool> AddInterviewAsync(string jobId, InterviewDetails details, CancellationToken ct)
    {
        details = Check(details);
        var application = (await jobs.GetApplicationsAsync(jobId, ct)).GetValueOrDefault(details.CandidateId);
        if (application is null) await RequireAcceptsPeopleAsync(jobId, ct);
        if (!await hiring.AddInterviewAsync(jobId, details, ct)) return false;

        // Planning an interview moves someone forward, but never back from a later stage.
        if ((application?.Stage ?? Stage.New) < Stage.Interview) await jobs.SetStageAsync(jobId, [details.CandidateId], Stage.Interview, null, user.Id, ct);
        return true;
    }

    // Someone from the library joins the process when they are moved, which only an open job allows.
    private async Task RequireAcceptsPeopleAsync(string jobId, CancellationToken ct)
    {
        if (await jobs.GetAsync(jobId, ct) is { } job) job.RequireAcceptsPeople(time.Today());
    }

    public Task<bool> UpdateInterviewAsync(string id, InterviewDetails details, CancellationToken ct) =>
        hiring.UpdateInterviewAsync(id, Check(details), ct);

    public Task<bool> AddNoteAsync(string candidateId, string text, CancellationToken ct)
    {
        text = text.Trim();
        if (text == "") throw new RejectedException("Write a note first.");
        if (text.Length > 4000) throw new RejectedException("Keep notes under 4,000 characters.");
        return hiring.AddNoteAsync(candidateId, text, user.Id, ct);
    }

    // Managers can delete any note, everyone else their own.
    public Task<bool> DeleteNoteAsync(string id, CancellationToken ct) =>
        hiring.DeleteNoteAsync(id, user.Roles.CanManageHiring() ? null : user.Id, ct);

    public static InterviewDetails Check(InterviewDetails d)
    {
        if (d.StartsAt == default) throw new RejectedException("Choose a date and time for the interview.");
        if (d.Rating is < 1 or > 5) throw new RejectedException("Ratings go from 1 to 5.");
        if (d.Feedback.Length > 4000) throw new RejectedException("Keep feedback under 4,000 characters.");
        return d with { Feedback = d.Feedback.Trim() };
    }
}
