namespace TalentMatch.Application.Assistant;

// Text goes back to the model; Candidates goes to the UI, which links to the people mentioned.
public record ToolResult(string Text, List<CandidateRef> Candidates)
{
    public static ToolResult Message(string text) => new(text, []);
}
