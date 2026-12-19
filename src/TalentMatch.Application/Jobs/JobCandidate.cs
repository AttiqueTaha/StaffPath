namespace TalentMatch.Application;

// Rank is null for people who aren't competing: rejected, inactive, in another category or not
// checked yet. Score is null until they have been checked.
public record JobCandidate(
    int? Rank, Candidate Candidate, Stage Stage, string? RejectReason,
    int? Score, int MustHavesMet, int MustHavesTotal, List<Verdict> Verdicts);
