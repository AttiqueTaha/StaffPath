using TalentMatch.Domain;

namespace TalentMatch.Api;

// Without LibraryCategoryIds, the chosen categories stay as they are. An empty list means the job's own.
public record RankedGroupsRequest(List<CandidateGroup> Groups, List<string>? LibraryCategoryIds = null);
