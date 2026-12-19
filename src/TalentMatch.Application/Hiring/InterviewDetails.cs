namespace TalentMatch.Application;

public record InterviewDetails(
    string CandidateId, DateTime StartsAt, string? InterviewerId = null, string Feedback = "", int? Rating = null);
