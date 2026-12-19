namespace TalentMatch.Domain;

// Who a job ranks, in any combination.
// Applicants: everyone in the job's process who wasn't referred to it.
// Referrals: people an employee sent for this job.
// Library: active people in the job's chosen categories who aren't in its process.
public enum CandidateGroup { Applicants, Referrals, Library }
