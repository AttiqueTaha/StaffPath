namespace TalentMatch.Application;

public record JobProgress(string JobId, string Title, JobStatus Status, Dictionary<Stage, int> Stages);
