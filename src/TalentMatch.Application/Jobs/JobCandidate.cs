namespace TalentMatch.Application;

// Application is null for people in the library who aren't in this job's process. Rank is null for
// people who aren't competing (rejected, inactive, or in a group the job doesn't rank) or not checked
// yet. Score is null until they have been checked.
public record JobCandidate(
    int? Rank, Candidate Candidate, JobApplication? Application,
    int? Score, int MustHavesMet, int MustHavesTotal, List<Verdict> Verdicts);
