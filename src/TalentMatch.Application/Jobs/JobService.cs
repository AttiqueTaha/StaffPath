namespace TalentMatch.Application.Jobs;

// Creating and changing jobs. Every change is recorded with who made it.
public class JobService(
    ChecklistReader checklists, IJobRepository jobs, IJobBudgetRepository budgets, IUserRepository users, ICurrentUser user, TimeProvider time)
{
    private DateOnly Today => time.Today();

    public async Task<List<JobListItem>> ListAsync(CancellationToken ct)
    {
        var stages = await jobs.CountStagesAsync(ct);
        var names = (await users.ListAsync(ct)).ToDictionary(u => u.Id, u => u.Name);
        return (await jobs.ListAsync(ct)).Select(j => new JobListItem(
            j, j.AcceptsPeople(Today), j.HiringManagerId is { } id ? names.GetValueOrDefault(id) : null,
            stages.GetValueOrDefault(j.Id, []))).ToList();
    }

    public async Task<Job> CreateAsync(JobDetails details, bool asDraft, CancellationToken ct)
    {
        details = Check(details, null);
        var requirements = await checklists.ReadAsync(details.Title, details.Description, 1, ct);

        var job = Apply(new Job(Guid.NewGuid().ToString("N"), "", "", DateTime.UtcNow, requirements, null), details) with
        {
            Status = asDraft ? JobStatus.Draft : JobStatus.Open,
        };
        await jobs.AddAsync(job, ct);
        await jobs.AddEventAsync(job.Id, user.Id, asDraft ? "Created as a draft" : "Created and opened", ct);
        await SaveBudgetAsync(job.Id, details.Budget, ct);
        return job;
    }

    // Leaves the checklist alone, so saved checks stay valid. See RebuildRequirementsAsync.
    public async Task<Job?> UpdateAsync(string id, JobDetails details, CancellationToken ct)
    {
        if (await jobs.GetAsync(id, ct) is not { } job) return null;

        var updated = Apply(job, Check(details, job));
        if (updated != job)
        {
            await jobs.UpdateDetailsAsync(updated, ct);
            await jobs.AddEventAsync(id, user.Id, "Details changed", ct);
        }

        await SaveBudgetAsync(id, details.Budget, ct);
        return updated;
    }

    public async Task<bool> SetStatusAsync(string id, JobStatus status, CancellationToken ct)
    {
        if (await jobs.GetAsync(id, ct) is not { } job) return false;
        if (job.Status == status) return true;

        if (status == JobStatus.Draft) throw new RejectedException("A job can't go back to being a draft. Put it on hold instead.");
        if (job.Status == JobStatus.Draft && status == JobStatus.OnHold) throw new RejectedException("Open the job first.");
        if (status == JobStatus.Open && job.ClosingDate < Today)
            throw new RejectedException("The closing date has passed. Change it first, then open the job.");

        await jobs.SetStatusAsync(id, status, ct);
        await jobs.AddEventAsync(id, user.Id, status switch
        {
            JobStatus.Open when job.Status == JobStatus.Draft => "Opened",
            JobStatus.Open => "Reopened",
            JobStatus.OnHold => "Put on hold",
            _ => "Closed",
        }, ct);
        return true;
    }

    public async Task<bool> SetRankedGroupsAsync(
        string id, List<CandidateGroup> groups, List<string>? libraryCategoryIds, CancellationToken ct)
    {
        if (groups.Count == 0) throw new RejectedException("Choose at least one group to rank.");
        if (await jobs.GetAsync(id, ct) is null) return false;

        await jobs.SetRankedGroupsAsync(id, groups.Distinct().Order().ToList(), libraryCategoryIds, ct);
        return true;
    }

    // Changes priorities or drops requirements. New or reworded ones are ignored, because saved
    // checks wouldn't cover them. Scores are computed on read, so no AI calls follow.
    public async Task<Job?> UpdateRequirementsAsync(string id, List<Requirement> wanted, CancellationToken ct)
    {
        if (await jobs.GetAsync(id, ct) is not { } job) return null;

        var updated = job.Requirements
            .Select(r => wanted.FirstOrDefault(u => u.Id == r.Id) is { } u ? r with { Priority = u.Priority } : null)
            .OfType<Requirement>()
            .OrderBy(r => r.Priority).ThenBy(Number)
            .ToList();
        if (updated.Count == 0) throw new RejectedException("Keep at least one requirement.");

        await jobs.UpdateRequirementsAsync(id, updated, ct);
        return job with { Requirements = updated };
    }

    // Reads the checklist again from the current description. Everyone has to be checked again.
    public async Task<Job?> RebuildRequirementsAsync(string id, CancellationToken ct)
    {
        if (await jobs.GetAsync(id, ct) is not { } job) return null;

        var requirements = await checklists.ReadAsync(job.Title, job.Description, job.Requirements.Max(Number) + 1, ct);
        await jobs.ReplaceRequirementsAsync(id, requirements, ct);
        await jobs.AddEventAsync(id, user.Id, "Checklist read again from the description", ct);
        return job with { Requirements = requirements };
    }

    private static int Number(Requirement r) => int.Parse(r.Id[1..]);

    // The history says that the budget changed, not to what.
    private async Task SaveBudgetAsync(string id, JobBudget? budget, CancellationToken ct)
    {
        if (await budgets.SetAsync(id, budget, ct))
            await jobs.AddEventAsync(id, user.Id, budget is null ? "Maximum budget removed" : "Maximum budget set", ct);
    }

    private static Job Apply(Job job, JobDetails d) => job with
    {
        Title = d.Title, Description = d.Description, CategoryId = d.CategoryId, Seniority = d.Seniority,
        DepartmentId = d.DepartmentId, Location = d.Location, WorkMode = d.WorkMode, JobTypeId = d.JobTypeId,
        Hours = d.Hours, Openings = d.Openings, ClosingDate = d.ClosingDate, HiringManagerId = d.HiringManagerId,
    };

    private JobDetails Check(JobDetails d, Job? current)
    {
        d = d with
        {
            Title = d.Title.Trim(), Description = d.Description.Trim(),
            CategoryId = Optional(d.CategoryId), DepartmentId = Optional(d.DepartmentId), JobTypeId = Optional(d.JobTypeId),
            HiringManagerId = Optional(d.HiringManagerId),
            Location = Optional(d.Location), Hours = Optional(d.Hours),
            Budget = d.Budget is { } b ? b with { Currency = (b.Currency ?? "").Trim().ToUpperInvariant() } : null,
        };
        if (d.Title == "") throw new RejectedException("Give the job a title.");
        if (d.Title.Length > 120) throw new RejectedException("Keep the title under 120 characters.");
        if (d.Description.Length < 40) throw new RejectedException("Paste a fuller job description, at least a sentence or two.");
        if (d.Description.Length > 20_000) throw new RejectedException("Keep the job description under 20,000 characters.");
        if (new[] { d.Location, d.Hours }.Any(t => t?.Length > 100))
            throw new RejectedException("Keep the location and hours under 100 characters each.");
        if (d.Openings is < 1 or > 999) throw new RejectedException("The number of openings goes from 1 to 999.");
        if (d.ClosingDate < Today && d.ClosingDate != current?.ClosingDate)
            throw new RejectedException("Choose a closing date that hasn't passed.");
        if (d.Budget is { Amount: <= 0 or > 1_000_000_000_000 }) throw new RejectedException("Enter a budget above zero, or leave it empty.");
        if (d.Budget is { } budget && !(budget.Currency.Length == 3 && budget.Currency.All(char.IsAsciiLetterUpper)))
            throw new RejectedException("Use a three-letter currency code for the budget, such as USD.");
        return d;

        static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
