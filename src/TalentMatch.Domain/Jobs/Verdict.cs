namespace TalentMatch.Domain;

// One requirement checked against one resume. EvidenceVerified is set by our code, not the
// model: it means the quotes really do appear in the resume.
public record Verdict(string RequirementId, MatchStatus Status, List<string> Evidence, string Note, bool EvidenceVerified);
