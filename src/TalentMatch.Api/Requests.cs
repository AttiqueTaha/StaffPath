using TalentMatch.Application;
using TalentMatch.Domain;

namespace TalentMatch.Api;

// HTTP request bodies. Changes to candidates take a list of ids, so one person and fifty go
// through the same code.

public record IdsRequest(List<string> Ids);
public record SetCategoryRequest(List<string> Ids, string? CategoryId);
public record SetActiveRequest(List<string> Ids, bool Active);
public record SetStageRequest(List<string> Ids, Stage Stage, string? Reason = null);
public record ResolveDuplicateRequest(DuplicateChoice Keep);
public record NoteRequest(string Text);
public record NameRequest(string Name);

public record CreateJobRequest(string Title, string Description, string? CategoryId = null);
public record UpdateRequirementsRequest(List<Requirement> Requirements);
public record JobCategoryRequest(string? CategoryId);
public record RankRequest(int TopN);
