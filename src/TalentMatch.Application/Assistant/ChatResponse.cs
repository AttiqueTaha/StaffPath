namespace TalentMatch.Application;

public record ChatResponse(
    string Answer, List<CandidateRef> Candidates, List<ToolCallTrace> ToolCalls, string ConversationId);
