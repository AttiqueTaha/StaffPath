namespace TalentMatch.Application.Jobs;

// The one rule about when a job takes new people, with the message for when it doesn't.
public static class AcceptingPeople
{
    // Closing dates mean the server's local day.
    public static DateOnly Today(this TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public static void RequireAcceptsPeople(this Job job, DateOnly today)
    {
        if (job.AcceptsPeople(today)) return;
        throw new RejectedException(job.Status switch
        {
            JobStatus.Draft => $"{job.Title} is a draft. Open it before adding people.",
            JobStatus.OnHold => $"{job.Title} is on hold, so it isn't accepting new people.",
            JobStatus.Closed => $"{job.Title} is closed, so it isn't accepting new people.",
            _ => $"The closing date of {job.Title} has passed, so it isn't accepting new people.",
        });
    }
}
