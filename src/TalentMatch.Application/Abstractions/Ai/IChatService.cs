namespace TalentMatch.Application.Abstractions;

// One request/response turn against a chat model that supports tool calling.
// Implementations only know how to make a single turn - deciding whether and when to
// run the tools the model asks for is RecruitingAssistant's job. That split is what lets
// the same agent loop run against a local model or a hosted one unchanged.
//
// requireToolCall makes the model answer with a tool call rather than text (see StructuredOutput).
public interface IChatService
{
    Task<ChatMessage> ChatAsync(
        List<ChatMessage> messages, List<ToolDefinition> tools, CancellationToken ct = default, bool requireToolCall = false);
}
