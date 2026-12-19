namespace TalentMatch.Application;

// Results holds the top N plus everyone in the job's process. The totals count only people who
// are competing. CouldNotCheck names people whose check failed; they are left out, not scored 0.
public record Ranking(
    string JobId, int TotalCandidates, int CheckedCandidates, List<JobCandidate> Results, List<string> CouldNotCheck);
