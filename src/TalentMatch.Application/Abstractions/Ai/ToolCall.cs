using System.Text.Json;

namespace TalentMatch.Application.Abstractions;

// A single function call the model asked for: a name plus raw JSON arguments
// (left as JsonElement - the caller knows the shape of each tool's own arguments).
//
// ProviderExtra is an opaque bag a provider can stash data in when it returns a tool
// call, to be replayed verbatim when that call is echoed back in a later turn - e.g.
// Gemini's OpenAI-compat endpoint requires its tool_calls[].extra_content.google
// "thought signature" back unchanged or multi-round tool calls fail with 400. Nothing
// but the provider that set it ever reads it; the agent loop just carries it along.
public record ToolCall(string Id, string Name, JsonElement Arguments, JsonElement? ProviderExtra = null);
