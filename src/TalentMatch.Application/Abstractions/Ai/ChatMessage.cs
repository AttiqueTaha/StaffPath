namespace TalentMatch.Application.Abstractions;

// One turn in the conversation. Role is "system" | "user" | "assistant" | "tool".
// An assistant turn may carry ToolCalls instead of (or alongside) Content.
// A tool turn carries the result of executing one of those calls, tagged with the
// ToolCallId of the call it answers - that id is how the model pairs a result back to
// the request it made, which matters when it asks for several tools in one turn.
public class ChatMessage
{
    public required string Role { get; init; }
    public string Content { get; init; } = "";
    public List<ToolCall>? ToolCalls { get; init; }
    public string? ToolCallId { get; init; }

    // JPEG page images, for user turns only.
    public IReadOnlyList<byte[]>? Images { get; init; }
}
