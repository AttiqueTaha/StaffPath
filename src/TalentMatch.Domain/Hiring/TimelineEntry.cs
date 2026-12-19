namespace TalentMatch.Domain;

// JobTitle is null for notes, which are about the person rather than one job.
public record TimelineEntry(string Id, DateTime At, bool IsNote, string Text, string? JobTitle, string? AuthorId, string? AuthorName);
