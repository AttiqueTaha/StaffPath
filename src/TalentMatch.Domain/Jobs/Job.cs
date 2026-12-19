namespace TalentMatch.Domain;

// CategoryId limits the job to candidates in that category. Null means everyone.
public record Job(
    string Id, string Title, string Description, DateTime CreatedAt, List<Requirement> Requirements, string? CategoryId)
{
    public bool IsOpenTo(Candidate candidate, Stage stage) =>
        candidate.IsActive && stage != Stage.Rejected && (CategoryId is null || CategoryId == candidate.CategoryId);
}
