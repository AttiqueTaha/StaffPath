namespace TalentMatch.Application.Abstractions;

// A tool the model is allowed to call. Parameters is a JSON Schema object describing
// the function's arguments - this is what tells the model what it can pass and how.
public record ToolDefinition(string Name, string Description, object Parameters);
