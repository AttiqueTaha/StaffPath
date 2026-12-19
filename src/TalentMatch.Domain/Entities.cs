namespace TalentMatch.Domain;

public enum Priority { Must, Nice }

public enum MatchStatus { Missing, Partial, Met }

// Where someone is in the hiring process for one job, in order. New means nothing has been decided.
public enum Stage { New, Shortlisted, Interview, Offer, Hired, Rejected }

// ---- Candidates ----

public record Category(string Id, string Name);

public record CandidateProfile(
    string Name, string Headline, string Location, double YearsExperience, List<string> Skills, string Summary);

// IsScan: the text was read from page images by the model, so it may contain reading mistakes.
// DuplicateOf: an older candidate who may be the same person, until the user decides.
// ReferredBy: the name of the employee who uploaded them as a referral.
// IsActive: inactive people are kept but left out of rankings and the assistant's searches.
public record Candidate(
    string Id, string FileName, DateTime UploadedAt, CandidateProfile Profile, bool IsScan, string? DuplicateOf,
    string? Email, string? CategoryId, bool IsActive, string? ReferredBy = null);

// ---- Jobs ----

public record Requirement(string Id, string Text, Priority Priority);

// CategoryId limits the job to candidates in that category. Null means everyone.
public record Job(
    string Id, string Title, string Description, DateTime CreatedAt, List<Requirement> Requirements, string? CategoryId)
{
    public bool IsOpenTo(Candidate candidate, Stage stage) =>
        candidate.IsActive && stage != Stage.Rejected && (CategoryId is null || CategoryId == candidate.CategoryId);
}

// One requirement checked against one resume. EvidenceVerified is set by our code, not the
// model: it means the quotes really do appear in the resume.
public record Verdict(string RequirementId, MatchStatus Status, List<string> Evidence, string Note, bool EvidenceVerified);

// ---- Hiring ----

public record JobApplication(Stage Stage, string? RejectReason);

// StartsAt is the local time the user typed, with no time zone.
public record Interview(
    string Id, string JobId, string JobTitle, string CandidateId, string CandidateName,
    DateTime StartsAt, string? InterviewerId, string? InterviewerName, string Feedback, int? Rating);

// JobTitle is null for notes, which are about the person rather than one job.
public record TimelineEntry(string Id, DateTime At, bool IsNote, string Text, string? JobTitle, string? AuthorId, string? AuthorName);
