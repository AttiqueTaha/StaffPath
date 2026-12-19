namespace TalentMatch.Application.Jobs;

// What any employee may see of a job, so they can refer someone. No budget, requirements or people.
public record OpenJob(
    string Id, string Title, string? Department, string? Location, WorkMode WorkMode, string? JobType, string Description);
