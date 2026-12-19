namespace TalentMatch.Domain;

// Where someone is in the hiring process for one job, in order. New means they are waiting for a decision.
public enum Stage { New, Shortlisted, Interview, Offer, Hired, Rejected }
