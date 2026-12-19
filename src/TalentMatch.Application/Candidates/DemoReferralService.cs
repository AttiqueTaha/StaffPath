using TalentMatch.Application.Accounts;
using TalentMatch.Application.Jobs;

namespace TalentMatch.Application.Candidates;

// Sample resumes referred by the demo users, for trying out referrals on a developer's machine. Goes
// through the same steps as a real referral.
public class DemoReferralService(
    IUserRepository users, IJobRepository jobs, ISampleLibrary samples, CandidateIngestionService ingestion, TimeProvider time)
{
    // Two people refer, so the filter by employee has something to show, and one referral has no job.
    private static readonly (string Resume, string Email, bool ForAJob)[] Demo =
    [
        ("priya-raman.pdf", UserService.DemoEmployee, true),
        ("oliver-hughes.pdf", UserService.DemoEmployee, false),
        ("lukas-brandt.pdf", UserService.DemoManager, true),
    ];

    // Returns how many were added. Ones that exist already are skipped.
    public async Task<int> AddAsync(CancellationToken ct)
    {
        var people = new Dictionary<string, string>();
        foreach (var email in Demo.Select(d => d.Email).Distinct())
            people[email] = (await users.FindByEmailAsync(email, ct))?.Id ?? throw new RejectedException("Add the demo users first.");
        var job = (await jobs.ListAsync(ct)).FirstOrDefault(j => j.AcceptsPeople(time.Today()))
            ?? throw new RejectedException("Open a job first, so people can be referred for it.");

        var added = 0;
        foreach (var (resume, email, forAJob) in Demo)
        {
            await using var pdf = samples.OpenResume(resume) ?? throw new RejectedException("The samples folder is missing.");
            try
            {
                await ingestion.IngestAsync(resume, pdf, new NewApplication(forAJob ? job : null, ApplicationSource.Referred, people[email]), ct);
                added++;
            }
            catch (RejectedException)
            {
                // Added before.
            }
        }

        return added;
    }
}
