namespace TalentMatch.Application.Jobs;

// The job a resume is being sent for. UserId is the person sending it.
public record NewApplication(Job Job, ApplicationSource Source, string UserId);
