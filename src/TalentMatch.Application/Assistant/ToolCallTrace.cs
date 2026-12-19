namespace TalentMatch.Application;

// One tool invocation the model made while answering, shown in the UI so you can see the
// model's actual decisions, not just its final answer.
public record ToolCallTrace(string ToolName, string Arguments, string Result);
