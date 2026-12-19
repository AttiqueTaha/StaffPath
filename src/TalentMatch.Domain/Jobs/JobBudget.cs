namespace TalentMatch.Domain;

// The most the company will pay. Confidential to the hiring team.
//
// Deliberately not part of Job: employees, interviewers and everything that talks to the AI work with
// a Job, so none of them can pass the budget on by accident.
public record JobBudget(decimal Amount, string Currency, PayPeriod Period);
