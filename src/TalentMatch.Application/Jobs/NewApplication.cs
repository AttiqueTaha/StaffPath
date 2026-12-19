namespace TalentMatch.Application.Jobs;

// Why a resume is being sent. UserId is the person sending it. Without a job it is a referral that HR
// finds a job for later: the person only joins the library.
public record NewApplication(Job? Job, ApplicationSource Source, string UserId);
