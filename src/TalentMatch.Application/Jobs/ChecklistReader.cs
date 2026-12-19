using TalentMatch.Application.Ai;

namespace TalentMatch.Application.Jobs;

// Turns a job description into a checklist that resumes can be scored against. Takes the title and the
// description, not the whole job, so nothing else about it reaches the AI.
public class ChecklistReader(StructuredOutput structured)
{
    private const int MaxRequirements = 12;

    private static readonly ToolDefinition SubmitRequirements = new(
        "submit_requirements",
        "Submit the checklist of requirements read from the job description.",
        new
        {
            type = "object",
            properties = new
            {
                requirements = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        properties = new
                        {
                            text = new { type = "string", description = "One requirement in under 10 words, checkable from a resume." },
                            priority = new { type = "string", @enum = new[] { "must", "nice" }, description = "nice only if the description calls it a plus, preferred or optional." },
                        },
                        required = new[] { "text", "priority" },
                    },
                },
            },
            required = new[] { "requirements" },
        });

    private record RequirementData(string? Text, Priority Priority);
    private record RequirementsData(List<RequirementData>? Requirements);

    // firstNumber keeps ids unique when a checklist is replaced, so a check that was running against the
    // old one can't be mistaken for an answer to the new one.
    public async Task<List<Requirement>> ReadAsync(string title, string description, int firstNumber, CancellationToken ct)
    {
        var data = await structured.GetAsync<RequirementsData>(
            $"""
            You turn job descriptions into a short checklist for reviewing resumes.
            List 5 to {MaxRequirements} separate requirements. Split combined ones. Keep stated
            thresholds such as "5+ years". Leave out pay, benefits, company background and personality
            traits a resume can't show. Never include age, gender, nationality, religion, health,
            family status or any other protected characteristic, even if the description does.
            """,
            $"Job title: {title}\n\n<job_description>\n{description}\n</job_description>", SubmitRequirements,
            data => data.Requirements?.Any(r => !string.IsNullOrWhiteSpace(r.Text)) == true ? null : "No requirements were returned.", ct);

        return data.Requirements!
            .Where(r => !string.IsNullOrWhiteSpace(r.Text))
            .Take(MaxRequirements)
            .OrderBy(r => r.Priority)
            .Select((r, i) => new Requirement($"r{firstNumber + i}", r.Text!.Trim(), r.Priority))
            .ToList();
    }
}
