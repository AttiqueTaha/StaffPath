namespace TalentMatch.Domain;

// The lists a company fills in for itself. The app never depends on what is in them.
// Categories: the kind of work someone does. Candidates and jobs have one.
// Departments: where a job sits in the company.
// JobTypes: the terms someone is employed on, such as full-time.
//
// Each has its own table, because later modules add settings to some of them: what a job type pays
// and which leave it gives, or who heads a department.
public enum ListKind { Categories, Departments, JobTypes }
