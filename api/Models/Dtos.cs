using System.Text.Json.Serialization;

namespace TalentMatch.Api.Models;

[JsonConverter(typeof(JsonStringEnumConverter<Priority>))]
public enum Priority
{
    [JsonStringEnumMemberName("must")] Must,
    [JsonStringEnumMemberName("nice")] Nice,
}

[JsonConverter(typeof(JsonStringEnumConverter<MatchStatus>))]
public enum MatchStatus
{
    [JsonStringEnumMemberName("missing")] Missing,
    [JsonStringEnumMemberName("partial")] Partial,
    [JsonStringEnumMemberName("met")] Met,
}

// ---- Candidates ----

public record CandidateProfile(
    string Name, string Headline, string Location, double YearsExperience, List<string> Skills, string Summary);

// IsScan: the text was read from page images by the model, so it may contain reading mistakes.
// DuplicateOf: an older candidate who may be the same person, until the user decides.
public record CandidateSummary(
    string Id, string FileName, DateTime UploadedAt, CandidateProfile Profile, bool IsScan, string? DuplicateOf);

public record CandidateDetail(string Id, string FileName, DateTime UploadedAt, CandidateProfile Profile, bool IsScan, string ResumeText);

public record CandidateHit(string CandidateId, string Name, string Headline, double YearsExperience, string Passage, double Score);

// ---- Jobs and rankings ----

public record Requirement(string Id, string Text, Priority Priority);

public record Job(string Id, string Title, string Description, DateTime CreatedAt, List<Requirement> Requirements);

// One requirement checked against one resume. EvidenceVerified is set by our code, not the
// model: it means the quotes really do appear in the resume.
public record Verdict(string RequirementId, MatchStatus Status, List<string> Evidence, string Note, bool EvidenceVerified);

public record RankedCandidate(
    int Rank, CandidateSummary Candidate, int Score, int MustHavesMet, int MustHavesTotal,
    List<Verdict> Verdicts, bool Shortlisted);

// CouldNotCheck names people whose check failed in this run. They are left out, not scored 0.
public record Ranking(
    string JobId, int TotalCandidates, int CheckedCandidates, List<RankedCandidate> Results, List<string> CouldNotCheck);

// ---- Requests ----

[JsonConverter(typeof(JsonStringEnumConverter<DuplicateChoice>))]
public enum DuplicateChoice
{
    [JsonStringEnumMemberName("new")] New,
    [JsonStringEnumMemberName("old")] Old,
    [JsonStringEnumMemberName("both")] Both,
}

public record ResolveDuplicateRequest(DuplicateChoice Keep);

public record CreateJobRequest(string Title, string Description);

public record UpdateRequirementsRequest(List<Requirement> Requirements);

public record RankRequest(int TopN);

public record SampleSet(string JobTitle, string JobDescription, List<string> Resumes);

// ---- Assistant ----

// ConversationId is null on the first question; the server issues one and the client sends it
// back to keep the thread. JobId is the job open on screen, which every job-specific tool uses.
public record ChatRequest(string Question, string? JobId = null, string? ConversationId = null);

public record CandidateRef(string Id, string Name);

// One tool invocation the model made while answering, shown in the UI so you can see the
// model's actual decisions, not just its final answer.
public record ToolCallTrace(string ToolName, string Arguments, string Result);

public record ChatResponse(
    string Answer, List<CandidateRef> Candidates, List<ToolCallTrace> ToolCalls, string ConversationId);
