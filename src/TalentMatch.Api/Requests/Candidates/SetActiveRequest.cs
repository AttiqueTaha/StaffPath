namespace TalentMatch.Api;

public record SetActiveRequest(List<string> Ids, bool Active);
