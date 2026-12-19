namespace TalentMatch.Application.Jobs;

// AcceptsPeople is false for a job that is open but past its closing date.
public record JobListItem(Job Job, bool AcceptsPeople, string? HiringManager, Dictionary<Stage, int> Stages);
