using System.Text;
using System.Text.Json;
using TalentMatch.Application.Jobs;

namespace TalentMatch.Application.Assistant;

// Text goes back to the model; Candidates goes to the UI, which links to the people mentioned.
public record ToolResult(string Text, List<CandidateRef> Candidates)
{
    public static ToolResult Message(string text) => new(text, []);
}

// The assistant's tools. None can change a stage, upload or delete anyone, so the worst a resume
// with hidden instructions can do is skew an answer.
//
// The design rules, which matter more than the number of tools:
//   - Each tool answers one recruiter question, so descriptions don't overlap.
//   - The open job is supplied by the server. The model never handles a job id it could get wrong.
//   - People are identified by name, as the user does. Unknown or ambiguous names come back as
//     a message listing the options, so the model can correct itself. People who share a name
//     get a number, such as "Sam Lee (resume 2)", which every tool accepts and returns.
//   - Scores come from RankingService, so chat and screen can't disagree.
//   - Tools that need a job aren't offered when no job is open.
public class AgentTools(
    IEmbeddingService embeddings, ICandidateRepository candidates, RankingService ranking, IHiringRepository hiring)
{
    private const int SearchLimit = 5;

    private static readonly object CandidateParameter = new { type = "string", description = "The candidate's name." };

    private static readonly ToolDefinition Search = new(
        "search_candidates",
        "Find people whose resumes mention a skill, technology, industry or kind of experience. " +
        "Use for open questions such as 'who has worked in healthcare?'. Not for choosing who is " +
        "best for the job - use rank_candidates for that.",
        new
        {
            type = "object",
            properties = new
            {
                query = new { type = "string", description = "What to look for, e.g. 'experience with payment systems'." },
                min_years = new { type = "number", description = "Only people with at least this many years of work experience. Leave out if the user gave no minimum." },
            },
            required = new[] { "query" },
        });

    private static readonly ToolDefinition Profile = new(
        "get_candidate_profile",
        "Read one person's full resume. Use for factual questions about a single named candidate, " +
        "such as where they worked or what they built.",
        new { type = "object", properties = new { candidate = CandidateParameter }, required = new[] { "candidate" } });

    private static readonly ToolDefinition Rank = new(
        "rank_candidates",
        "Get the top candidates for the open job, with scores and how many must-haves each meets. " +
        "Use when the user asks who is best, who to interview, or for a top-N list.",
        new
        {
            type = "object",
            properties = new { top_n = new { type = "integer", description = $"How many people to return, 1 to {RankingService.MaxTopN}. Use 5 if the user didn't say." } },
            required = new[] { "top_n" },
        });

    private static readonly ToolDefinition Compare = new(
        "compare_candidates",
        "Compare two or three named people on every requirement of the open job. Use when the user " +
        "asks how specific people differ or which of them is stronger.",
        new
        {
            type = "object",
            properties = new { candidates = new { type = "array", items = new { type = "string" }, description = "Two or three candidate names." } },
            required = new[] { "candidates" },
        });

    private static readonly ToolDefinition Gaps = new(
        "get_candidate_gaps",
        "List the open job's requirements that one person misses or only partly meets, and why. " +
        "Use before writing interview questions, or when asked about someone's weaknesses or risks.",
        new { type = "object", properties = new { candidate = CandidateParameter }, required = new[] { "candidate" } });

    private static readonly ToolDefinition Pipeline = new(
        "get_hiring_status",
        "List who is at each hiring stage for the open job (shortlisted, interview, offer, hired, " +
        "rejected) with reject reasons, interview times and ratings. Use for questions about progress, " +
        "such as 'who are we interviewing?' or 'why was this person rejected?'.",
        new { type = "object", properties = new { } });

    public static List<ToolDefinition> DefinitionsFor(Job? job) =>
        job is null ? [Search, Profile] : [Search, Profile, Rank, Compare, Gaps, Pipeline];

    // Bad arguments come back as normal text, not exceptions, so the model can fix the call.
    public async Task<ToolResult> ExecuteAsync(string name, JsonElement args, Job? job, CancellationToken ct) => name switch
    {
        "search_candidates" => await SearchAsync(Text(args, "query"), Number(args, "min_years") ?? 0, ct),
        "get_candidate_profile" => await ProfileAsync(Text(args, "candidate"), ct),
        "rank_candidates" or "compare_candidates" or "get_candidate_gaps" or "get_hiring_status" when job is null =>
            ToolResult.Message("No job is open. Ask the user to open or create one first."),
        "rank_candidates" => await RankAsync(job!, (int)Math.Clamp(Number(args, "top_n") ?? 5, 1, RankingService.MaxTopN), ct),
        "compare_candidates" => await CompareAsync(job!, Names(args), ct),
        "get_candidate_gaps" => await GapsAsync(job!, Text(args, "candidate"), ct),
        "get_hiring_status" => await PipelineAsync(job!, ct),
        _ => ToolResult.Message($"Unknown tool: {name}"),
    };

    private async Task<ToolResult> SearchAsync(string query, double minYears, CancellationToken ct)
    {
        if (query == "") return ToolResult.Message("The search query was empty.");

        var hits = await candidates.SearchAsync(await embeddings.EmbedAsync(query, ct), SearchLimit, minYears, ct);
        if (hits.Count == 0)
            return ToolResult.Message(minYears > 0
                ? $"Nobody has {minYears:0.#} or more years of experience."
                : "No resumes have been added yet.");

        var labels = Labels(await candidates.ListAsync(ct));

        // Nearest is not the same as relevant: a search always returns its closest passages.
        return new ToolResult(
            "Closest passages, best first. They may not actually match, so read each before naming the person.\n\n" +
            string.Join("\n\n", hits.Select(h =>
                $"{labels.GetValueOrDefault(h.CandidateId, h.Name)} ({h.Headline}, {h.YearsExperience:0.#} years, similarity {h.Score:F2})\n{h.Passage}")),
            hits.Select(h => new CandidateRef(h.CandidateId, labels.GetValueOrDefault(h.CandidateId, h.Name))).ToList());
    }

    private async Task<ToolResult> ProfileAsync(string name, CancellationToken ct)
    {
        var (found, label, problem) = await ResolveAsync(name, ct);
        if (found is null) return ToolResult.Message(problem);

        var detail = await candidates.GetAsync(found.Id, ct);
        if (detail is null) return ToolResult.Message($"{name} was just removed.");

        return new ToolResult(
            $"{label}, {detail.Candidate.Profile.Headline}, {detail.Candidate.Profile.YearsExperience:0.#} years\n\n<resume>\n{detail.ResumeText}\n</resume>",
            [new CandidateRef(found.Id, label)]);
    }

    private async Task<ToolResult> RankAsync(Job job, int topN, CancellationToken ct)
    {
        var result = await ranking.RankAsync(job, topN, ct);
        var top = result.Results.Where(r => r.Rank <= topN).ToList();
        if (result.TotalCandidates == 0) return ToolResult.Message("No resumes have been added yet.");

        var labels = Labels(await candidates.ListAsync(ct));
        string Label(Candidate c) => labels.GetValueOrDefault(c.Id, c.Profile.Name);

        var text = new StringBuilder($"Top {top.Count} of {result.TotalCandidates} for {job.Title}:\n");
        foreach (var r in top)
        {
            var notMet = job.Requirements
                .Where(q => q.Priority == Priority.Must && MatchScorer.StatusOf(q, r.Verdicts) != MatchStatus.Met)
                .Select(q => $"{q.Text} ({MatchScorer.StatusOf(q, r.Verdicts).ToString().ToLowerInvariant()})")
                .ToList();
            text.AppendLine(
                $"{r.Rank}. {Label(r.Candidate)} - {r.Score}/100, {r.MustHavesMet} of {r.MustHavesTotal} must-haves met" +
                (notMet.Count > 0 ? $". Not fully met: {string.Join("; ", notMet)}" : ""));
        }

        if (result.CouldNotCheck.Count > 0)
            text.AppendLine($"Not included because their check failed: {string.Join(", ", result.CouldNotCheck)}. Tell the user.");

        return new ToolResult(text.ToString(), top.Select(r => new CandidateRef(r.Candidate.Id, Label(r.Candidate))).ToList());
    }

    private async Task<ToolResult> CompareAsync(Job job, List<string> names, CancellationToken ct)
    {
        if (names.Count is < 2 or > 3)
            return ToolResult.Message("Give two or three names. For a longer list, use rank_candidates.");

        var people = new List<(Candidate Candidate, string Label, List<Verdict> Verdicts)>();
        foreach (var name in names)
        {
            var (found, label, problem) = await ResolveAsync(name, ct);
            if (found is null) return ToolResult.Message(problem);
            if (people.Any(p => p.Candidate.Id == found.Id))
                return ToolResult.Message($"'{name}' is the same person as another name in the list.");
            people.Add((found, label, await ranking.GetOrEvaluateAsync(job, found.Id, ct)));
        }

        var text = new StringBuilder();
        foreach (var (candidate, label, verdicts) in people)
            text.AppendLine($"{label}: {MatchScorer.Score(job.Requirements, verdicts)}/100, {candidate.Profile.YearsExperience:0.#} years");

        foreach (var requirement in job.Requirements)
        {
            text.AppendLine($"\n{requirement.Text} ({Importance(requirement)})");
            foreach (var (_, label, verdicts) in people)
                text.AppendLine($"  {label}: {Describe(requirement, verdicts)}");
        }

        return new ToolResult(text.ToString(), people.Select(p => new CandidateRef(p.Candidate.Id, p.Label)).ToList());
    }

    private async Task<ToolResult> GapsAsync(Job job, string name, CancellationToken ct)
    {
        var (found, label, problem) = await ResolveAsync(name, ct);
        if (found is null) return ToolResult.Message(problem);

        var verdicts = await ranking.GetOrEvaluateAsync(job, found.Id, ct);
        var gaps = job.Requirements.Where(r => MatchScorer.StatusOf(r, verdicts) != MatchStatus.Met).ToList();

        var text = gaps.Count == 0
            ? $"{label} meets every requirement for {job.Title}."
            : $"Gaps for {label} against {job.Title}:\n" +
              string.Join('\n', gaps.Select(r => $"- {r.Text} ({Importance(r)}): {Describe(r, verdicts)}"));

        return new ToolResult(text, [new CandidateRef(found.Id, label)]);
    }

    // Interviewers' written feedback stays out, so it is never sent to the AI provider.
    private async Task<ToolResult> PipelineAsync(Job job, CancellationToken ct)
    {
        var labels = Labels(await candidates.ListAsync(ct));
        var interviews = (await hiring.ListInterviewsAsync(job.Id, ct)).ToLookup(i => i.CandidateId);
        var people = (await ranking.GetSavedAsync(job, 1, ct)).Results.Where(r => r.Stage != Stage.New).OrderBy(r => r.Stage).ToList();
        if (people.Count == 0) return ToolResult.Message("Nobody has been moved past the New stage for this job yet.");

        var text = new StringBuilder($"Now: {DateTime.Now:yyyy-MM-dd HH:mm}\n");
        foreach (var p in people)
        {
            text.Append($"{p.Stage}: {labels[p.Candidate.Id]}{(p.Score is { } score ? $", {score}/100" : "")}");
            if (p.RejectReason is not null) text.Append($", reason: {p.RejectReason}");
            foreach (var i in interviews[p.Candidate.Id])
                text.Append($"; interview {i.StartsAt:yyyy-MM-dd HH:mm}{(i.InterviewerName is null ? "" : $" with {i.InterviewerName}")}{(i.Rating is { } r ? $", rated {r}/5" : ", not rated")}");
            text.AppendLine();
        }

        return new ToolResult(text.ToString(), people.Select(p => new CandidateRef(p.Candidate.Id, labels[p.Candidate.Id])).ToList());
    }

    private async Task<(Candidate? Found, string Label, string Problem)> ResolveAsync(string name, CancellationToken ct)
    {
        var all = await candidates.ListAsync(ct);
        if (all.Count == 0) return (null, "", "No resumes have been added yet.");
        if (name == "") return (null, "", "No candidate name was given.");

        var labels = Labels(all);
        var wanted = DuplicateFinder.NormalizeName(name);
        List<Candidate> Matching(Func<string, bool> test) =>
            all.Where(c => test(DuplicateFinder.NormalizeName(labels[c.Id]))).ToList();

        var matches = Matching(label => label == wanted);
        if (matches.Count == 0) matches = Matching(label => label.Contains(wanted));

        return matches.Count switch
        {
            1 => (matches[0], labels[matches[0].Id], ""),
            0 => (null, "", $"There is no candidate called '{name}'. The candidates are: {string.Join(", ", all.Take(50).Select(c => labels[c.Id]))}."),
            _ => (null, "", $"'{name}' matches several resumes: " +
                string.Join("; ", matches.Select(c => $"{labels[c.Id]}: {c.Profile.Headline}, {c.FileName}, added {c.UploadedAt:d MMM yyyy}")) +
                ". Use the exact name shown, including any number. If it isn't clear which is meant, ask the user."),
        };
    }

    // Candidate id -> the name to use. Only people who share a name get a number, oldest first.
    public static Dictionary<string, string> Labels(IEnumerable<Candidate> all) => all
        .GroupBy(c => DuplicateFinder.NormalizeName(c.Profile.Name))
        .SelectMany(g => g.OrderBy(c => c.UploadedAt).Select((c, i) =>
            (c.Id, Label: g.Count() == 1 ? c.Profile.Name : $"{c.Profile.Name} (resume {i + 1})")))
        .ToDictionary(x => x.Id, x => x.Label);

    private static string Describe(Requirement requirement, List<Verdict> verdicts)
    {
        var verdict = verdicts.FirstOrDefault(v => v.RequirementId == requirement.Id);
        var status = MatchScorer.StatusOf(requirement, verdicts).ToString().ToLowerInvariant();
        return verdict is null || verdict.Note == "" ? status : $"{status} - {verdict.Note}";
    }

    private static string Importance(Requirement r) => r.Priority == Priority.Must ? "must-have" : "nice-to-have";

    private static JsonElement? Argument(JsonElement args, string key, JsonValueKind kind) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(key, out var v) && v.ValueKind == kind ? v : null;

    private static string Text(JsonElement args, string key) =>
        Argument(args, key, JsonValueKind.String)?.GetString()?.Trim() ?? "";

    private static double? Number(JsonElement args, string key) =>
        Argument(args, key, JsonValueKind.Number)?.GetDouble();

    private static List<string> Names(JsonElement args) =>
        Argument(args, "candidates", JsonValueKind.Array) is { } list
            ? list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => e.GetString()!.Trim()).Where(s => s != "").ToList()
            : [];
}
