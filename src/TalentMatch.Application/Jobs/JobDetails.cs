namespace TalentMatch.Application.Jobs;

// What people fill in when they create or edit a job.
public record JobDetails(
    string Title, string Description, string? CategoryId = null, Seniority? Seniority = null,
    string? DepartmentId = null, string? Location = null, WorkMode WorkMode = WorkMode.OnSite,
    string? JobTypeId = null, string? Hours = null, int Openings = 1,
    DateOnly? ClosingDate = null, string? HiringManagerId = null, JobBudget? Budget = null);
