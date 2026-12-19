using TalentMatch.Domain;

namespace TalentMatch.Api;

public record SetSeniorityRequest(List<string> Ids, Seniority? Seniority);
