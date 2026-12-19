namespace TalentMatch.Application;

public record JobProgress(string JobId, string Title, Dictionary<Stage, int> Stages);
