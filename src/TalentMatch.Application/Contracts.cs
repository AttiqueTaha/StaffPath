namespace TalentMatch.Application;

// Shapes that use cases accept and return. The things they describe live in Domain.

public record CandidateDetail(Candidate Candidate, string ResumeText);

public record CandidateHit(string CandidateId, string Name, string Headline, double YearsExperience, string Passage, double Score);

public enum DuplicateChoice { New, Old, Both }

// Rank is null for people who aren't competing: rejected, inactive, in another category or not
// checked yet. Score is null until they have been checked.
public record JobCandidate(
    int? Rank, Candidate Candidate, Stage Stage, string? RejectReason,
    int? Score, int MustHavesMet, int MustHavesTotal, List<Verdict> Verdicts);

// Results holds the top N plus everyone past the New stage. The totals count only people who
// are competing. CouldNotCheck names people whose check failed; they are left out, not scored 0.
public record Ranking(
    string JobId, int TotalCandidates, int CheckedCandidates, List<JobCandidate> Results, List<string> CouldNotCheck);

public record InterviewDetails(
    string CandidateId, DateTime StartsAt, string? InterviewerId = null, string Feedback = "", int? Rating = null);

public record HiringRecord(List<Interview> Interviews, List<TimelineEntry> Timeline);

public record JobProgress(string JobId, string Title, Dictionary<Stage, int> Stages);

public record Dashboard(List<JobProgress> Jobs, List<Interview> Upcoming, List<Interview> AwaitingFeedback);

public record SampleSet(string JobTitle, string JobDescription, List<string> Resumes);

// ConversationId is null on the first question; the server issues one and the client sends it
// back to keep the thread. JobId is the job open on screen, which every job-specific tool uses.
public record ChatRequest(string Question, string? JobId = null, string? ConversationId = null);

public record CandidateRef(string Id, string Name);

// One tool invocation the model made while answering, shown in the UI so you can see the
// model's actual decisions, not just its final answer.
public record ToolCallTrace(string ToolName, string Arguments, string Result);

public record ChatResponse(
    string Answer, List<CandidateRef> Candidates, List<ToolCallTrace> ToolCalls, string ConversationId);
