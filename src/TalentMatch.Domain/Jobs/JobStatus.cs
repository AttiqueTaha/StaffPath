namespace TalentMatch.Domain;

// Only open jobs accept new people. The others keep the applicants they have.
public enum JobStatus { Draft, Open, OnHold, Closed }
