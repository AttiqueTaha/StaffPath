namespace TalentMatch.Domain;

// StartsAt is the local time the user typed, with no time zone.
public record Interview(
    string Id, string JobId, string JobTitle, string CandidateId, string CandidateName,
    DateTime StartsAt, string? InterviewerId, string? InterviewerName, string Feedback, int? Rating);
