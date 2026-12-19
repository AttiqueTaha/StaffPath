namespace TalentMatch.Domain;

// CategoryId is the kind of work. Null means it has none.
// The maximum budget is stored separately: see JobBudget.
public record Job(
    string Id, string Title, string Description, DateTime CreatedAt, List<Requirement> Requirements, string? CategoryId)
{
    public static readonly IReadOnlyList<CandidateGroup> DefaultGroups = [CandidateGroup.Applicants, CandidateGroup.Referrals];

    public Seniority? Seniority { get; init; }
    public string? DepartmentId { get; init; }
    public string? Location { get; init; }
    public WorkMode WorkMode { get; init; }
    public string? JobTypeId { get; init; }
    public string? Hours { get; init; }
    public int Openings { get; init; } = 1;

    // The last day people can be added.
    public DateOnly? ClosingDate { get; init; }
    public string? HiringManagerId { get; init; }
    public JobStatus Status { get; init; } = JobStatus.Open;
    public IReadOnlyList<CandidateGroup> RankedGroups { get; init; } = DefaultGroups;

    // The categories of the library chosen for ranking. Empty means the job's own.
    public IReadOnlyList<string> LibraryCategoryIds { get; init; } = [];

    // Without any category the library adds nobody. Ranking everyone would spend an AI check on people
    // who do a different kind of work.
    public IReadOnlyList<string> RankedCategoryIds =>
        LibraryCategoryIds.Count > 0 ? LibraryCategoryIds : CategoryId is null ? [] : [CategoryId];

    public bool AcceptsPeople(DateOnly today) => Status == JobStatus.Open && !(ClosingDate < today);

    // A null application means the person isn't in this job's process.
    public bool Ranks(Candidate candidate, JobApplication? application) =>
        candidate.IsActive && application?.Stage != Stage.Rejected && RankedGroups.Contains(GroupOf(application))
        && (application is not null || (candidate.CategoryId is { } category && RankedCategoryIds.Contains(category)));

    private static CandidateGroup GroupOf(JobApplication? application) => application?.Source switch
    {
        null => CandidateGroup.Library,
        ApplicationSource.Referred => CandidateGroup.Referrals,
        _ => CandidateGroup.Applicants,
    };
}
