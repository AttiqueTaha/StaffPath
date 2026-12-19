namespace TalentMatch.Application;

// Someone an employee referred who isn't in the process of any job, so nobody is looking at them.
public record WaitingReferral(string CandidateId, string Name, string ReferredBy, DateTime AddedAt);
