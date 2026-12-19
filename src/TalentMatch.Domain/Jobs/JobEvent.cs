namespace TalentMatch.Domain;

// Who changed a job and when.
public record JobEvent(DateTime At, string Text, string? UserName);
