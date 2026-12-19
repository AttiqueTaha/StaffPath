namespace TalentMatch.Domain;

// IsScan: the text was read from page images by the model, so it may contain reading mistakes.
// DuplicateOf: an older candidate who may be the same person, until the user decides.
// ReferredBy: the name of the employee who referred them first. Null if nobody did.
// IsActive: inactive people are kept but left out of rankings and the assistant's searches.
public record Candidate(
    string Id, string FileName, DateTime UploadedAt, CandidateProfile Profile, bool IsScan, string? DuplicateOf,
    string? Email, string? CategoryId, bool IsActive, string? ReferredBy = null,
    Seniority? Seniority = null);
