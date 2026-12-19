using TalentMatch.Application.Ai;

namespace TalentMatch.Application.Jobs;

// Turns a job description into a checklist that resumes can be scored against.
public class JobService(StructuredOutput structured, IJobRepository store)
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

    public async Task<Job> CreateAsync(string title, string description, string? categoryId, CancellationToken ct)
    {
        title = title.Trim();
        description = description.Trim();
        if (title == "") throw new RejectedException("Give the job a title.");
        if (title.Length > 120) throw new RejectedException("Keep the title under 120 characters.");
        if (description.Length < 40) throw new RejectedException("Paste a fuller job description, at least a sentence or two.");
        if (description.Length > 20_000) throw new RejectedException("Keep the job description under 20,000 characters.");

        var data = await structured.GetAsync<RequirementsData>(
            $"""
            You turn job descriptions into a short checklist for reviewing resumes.
            List 5 to {MaxRequirements} separate requirements. Split combined ones. Keep stated
            thresholds such as "5+ years". Leave out benefits, company background and personality
            traits a resume can't show. Never include age, gender, nationality, religion, health,
            family status or any other protected characteristic, even if the description does.
            """,
            $"Job title: {title}\n\n<job_description>\n{description}\n</job_description>", SubmitRequirements,
            data => data.Requirements?.Any(r => !string.IsNullOrWhiteSpace(r.Text)) == true ? null : "No requirements were returned.", ct);

        var requirements = data.Requirements!
            .Where(r => !string.IsNullOrWhiteSpace(r.Text))
            .Take(MaxRequirements)
            .OrderBy(r => r.Priority)
            .Select((r, i) => new Requirement($"r{i + 1}", r.Text!.Trim(), r.Priority))
            .ToList();

        var job = new Job(Guid.NewGuid().ToString("N"), title, description, DateTime.UtcNow, requirements, categoryId);
        await store.AddAsync(job, ct);
        return job;
    }

    // Changes priorities or drops requirements. New or reworded ones are ignored, because saved
    // checks wouldn't cover them. Scores are computed on read, so no AI calls follow.
    public async Task<Job?> UpdateRequirementsAsync(string id, List<Requirement> wanted, CancellationToken ct)
    {
        if (await store.GetAsync(id, ct) is not { } job) return null;

        var updated = job.Requirements
            .Select(r => wanted.FirstOrDefault(u => u.Id == r.Id) is { } u ? r with { Priority = u.Priority } : null)
            .OfType<Requirement>()
            .OrderBy(r => r.Priority).ThenBy(r => int.Parse(r.Id[1..]))
            .ToList();
        if (updated.Count == 0) throw new RejectedException("Keep at least one requirement.");

        await store.UpdateRequirementsAsync(id, updated, ct);
        return job with { Requirements = updated };
    }
}
