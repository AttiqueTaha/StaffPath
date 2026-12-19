namespace TalentMatch.Domain;

// Where someone is in the hiring process for one job, in order. New means nothing has been decided.
public enum Stage { New, Shortlisted, Interview, Offer, Hired, Rejected }
