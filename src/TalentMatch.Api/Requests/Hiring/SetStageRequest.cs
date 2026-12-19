using TalentMatch.Domain;

namespace TalentMatch.Api;

public record SetStageRequest(List<string> Ids, Stage Stage, string? Reason = null);
