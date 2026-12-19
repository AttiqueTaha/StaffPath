namespace TalentMatch.Domain;

// One person in one job's process. ReferredBy is the employee who sent them for this job.
public record JobApplication(Stage Stage, string? RejectReason, ApplicationSource Source, DateTime AppliedAt, string? ReferredBy);
