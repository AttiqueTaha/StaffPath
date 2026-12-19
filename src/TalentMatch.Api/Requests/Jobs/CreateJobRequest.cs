namespace TalentMatch.Api;

public record CreateJobRequest(string Title, string Description, string? CategoryId = null);
