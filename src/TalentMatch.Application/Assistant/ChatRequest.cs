namespace TalentMatch.Application;

// ConversationId is null on the first question; the server issues one and the client sends it
// back to keep the thread. JobId is the job open on screen, which every job-specific tool uses.
public record ChatRequest(string Question, string? JobId = null, string? ConversationId = null);
