namespace TalentMatch.Application;

public record Dashboard(
    List<JobProgress> Jobs, List<Interview> Upcoming, List<Interview> AwaitingFeedback, List<WaitingReferral> WaitingReferrals);
