using TalentMatch.Application.Candidates;

namespace TalentMatch.Application.Jobs;

// Bringing people into a job's process: resumes sent for it, referrals, and people from the library.
public class ApplicantService(
    IJobRepository jobs, IListRepository lists, CandidateIngestionService ingestion, ICurrentUser user, TimeProvider time)
{
    // Both return null if there is no such job.
    public Task<Candidate?> UploadAsync(string jobId, string fileName, Stream pdf, CancellationToken ct) =>
        SendAsync(jobId, fileName, pdf, ApplicationSource.Applied, ct);

    public Task<Candidate?> ReferAsync(string jobId, string fileName, Stream pdf, CancellationToken ct) =>
        SendAsync(jobId, fileName, pdf, ApplicationSource.Referred, ct);

    // Their category stays as it is. Returns how many were added, or null if there is no such job.
    public async Task<int?> AddFromLibraryAsync(string jobId, List<string> candidateIds, CancellationToken ct)
    {
        if (await jobs.GetAsync(jobId, ct) is not { } job) return null;
        job.RequireAcceptsPeople(time.Today());
        return await jobs.AddApplicantsAsync(jobId, candidateIds, ApplicationSource.Library, user.Id, ct);
    }

    public Task<int> RemoveAsync(string jobId, List<string> candidateIds, CancellationToken ct) =>
        jobs.RemoveApplicantsAsync(jobId, candidateIds, user.Id, ct);

    public async Task<List<OpenJob>> ListOpenAsync(CancellationToken ct)
    {
        var departments = await lists.ListAsync(ListKind.Departments, ct);
        var jobTypes = await lists.ListAsync(ListKind.JobTypes, ct);
        string? Name(List<ListItem> list, string? id) => list.FirstOrDefault(x => x.Id == id)?.Name;

        return (await jobs.ListAsync(ct))
            .Where(j => j.AcceptsPeople(time.Today()))
            .OrderBy(j => j.Title)
            .Select(j => new OpenJob(
                j.Id, j.Title, Name(departments, j.DepartmentId), j.Location, j.WorkMode, Name(jobTypes, j.JobTypeId), j.Description))
            .ToList();
    }

    // For when an employee knows someone good but no open job fits. HR decides what to do with them.
    public Task<Candidate> ReferWithoutJobAsync(string fileName, Stream pdf, CancellationToken ct) =>
        ingestion.IngestAsync(fileName, pdf, new NewApplication(null, ApplicationSource.Referred, user.Id), ct);

    private async Task<Candidate?> SendAsync(string jobId, string fileName, Stream pdf, ApplicationSource source, CancellationToken ct)
    {
        if (await jobs.GetAsync(jobId, ct) is not { } job) return null;
        job.RequireAcceptsPeople(time.Today());
        return await ingestion.IngestAsync(fileName, pdf, new NewApplication(job, source, user.Id), ct);
    }
}
