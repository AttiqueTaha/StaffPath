using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging.Abstractions;
using TalentMatch.Application.Ai;
using TalentMatch.Application.Assistant;

namespace TalentMatch.Tests;

public class MatchingTests
{
    private static readonly Requirement Must = new("r1", "5+ years of C#", Priority.Must);
    private static readonly Requirement Nice = new("r2", "Docker", Priority.Nice);

    private static Verdict V(string id, MatchStatus status) => new(id, status, [], "", false);

    [Theory]
    [InlineData(MatchStatus.Met, MatchStatus.Met, 100)]
    [InlineData(MatchStatus.Met, MatchStatus.Missing, 75)]
    [InlineData(MatchStatus.Partial, MatchStatus.Met, 63)]
    [InlineData(MatchStatus.Missing, MatchStatus.Met, 25)]
    [InlineData(MatchStatus.Missing, MatchStatus.Missing, 0)]
    public void Must_haves_count_three_times_as_much(MatchStatus must, MatchStatus nice, int expected) =>
        Assert.Equal(expected, MatchScorer.Score([Must, Nice], [V("r1", must), V("r2", nice)]));

    [Fact]
    public void A_requirement_without_a_verdict_scores_as_missing() =>
        Assert.Equal(75, MatchScorer.Score([Must, Nice], [V("r1", MatchStatus.Met)]));

    [Fact]
    public void Verdicts_for_removed_requirements_are_ignored() =>
        Assert.Equal(0, MatchScorer.Score([Must], [V("r1", MatchStatus.Missing), V("r9", MatchStatus.Met)]));

    [Theory]
    [InlineData("built REST APIs in C#", true)]
    [InlineData("Built REST  APIs\nin C#.", true)]
    [InlineData("Built GraphQL APIs", false)]
    [InlineData("", false)]
    [InlineData("...", false)]
    public void Quotes_must_appear_in_the_resume(string quote, bool expected) =>
        Assert.Equal(expected, MatchScorer.ContainsQuote("Built REST APIs in C#,\nbacked by PostgreSQL", quote));

    [Theory]
    [InlineData(MatchStatus.Met, MatchStatus.Partial)]
    [InlineData(MatchStatus.Partial, MatchStatus.Missing)]
    public void An_invented_quote_costs_one_level(MatchStatus claimed, MatchStatus expected)
    {
        var result = MatchScorer.Verify("r1", claimed, ["Led Kubernetes rollout"], "", "Built REST APIs");
        Assert.Equal(expected, result.Status);
        Assert.False(result.EvidenceVerified);
    }

    [Fact]
    public void Invented_quotes_are_dropped_when_a_real_one_supports_the_claim()
    {
        var result = MatchScorer.Verify("r1", MatchStatus.Met, ["Built REST APIs", "Led Kubernetes rollout"], "", "Built REST APIs");
        Assert.Equal(MatchStatus.Met, result.Status);
        Assert.Equal(["Built REST APIs"], result.Evidence);
    }

    [Fact]
    public async Task An_incomplete_answer_is_retried_then_rejected_never_returned()
    {
        var chat = new StubChat("""{"items":[]}""", """{"items":["a"]}""");
        var structured = new StructuredOutput(chat, NullLogger<StructuredOutput>.Instance);
        var tool = new ToolDefinition("submit", "", new { });
        string? Check(Items i) => i.List.Count > 0 ? null : "empty";

        Assert.Equal(["a"], (await structured.GetAsync<Items>("", "", tool, Check, default)).List);
        Assert.Equal(2, chat.Calls);

        var alwaysEmpty = new StructuredOutput(new StubChat("""{"items":[]}"""), NullLogger<StructuredOutput>.Instance);
        await Assert.ThrowsAsync<ModelOutputException>(() => alwaysEmpty.GetAsync<Items>("", "", tool, Check, default));
    }

    private record Items([property: JsonPropertyName("items")] List<string> List);

    // Replies with each set of arguments in turn, repeating the last.
    private class StubChat(params string[] replies) : IChatService
    {
        public int Calls { get; private set; }

        public Task<ChatMessage> ChatAsync(
            List<ChatMessage> messages, List<ToolDefinition> tools, CancellationToken ct, bool requireToolCall)
        {
            var json = replies[Math.Min(Calls++, replies.Length - 1)];
            return Task.FromResult(new ChatMessage
            {
                Role = "assistant",
                ToolCalls = [new ToolCall("1", "submit", JsonDocument.Parse(json).RootElement)],
            });
        }
    }

    [Fact]
    public void Redaction_hides_identity_but_keeps_dates()
    {
        var text = ResumeRedactor.Redact(
            "AMARA  OKAFOR\namara@example.com | +44 20 7946 0123 | (555) 010-1234\nEngineer, 2019 - 2023", "Amara Okafor");
        Assert.Equal("[candidate]\n[email] | [phone] | [phone]\nEngineer, 2019 - 2023", text);
    }

    [Fact]
    public void An_email_match_beats_a_name_match_and_names_ignore_case_and_spacing()
    {
        var sameEmail = DuplicateFinder.Person.From("1", "A. Okafor", "Amara@Example.com");
        var sameName = DuplicateFinder.Person.From("2", "AMARA  OKAFOR", "other@example.com");
        var other = DuplicateFinder.Person.From("3", "Mei Tanaka", "");
        var added = DuplicateFinder.Person.From("4", "Amara Okafor", "amara@example.com");

        Assert.Equal("1", DuplicateFinder.Find(added, [sameName, sameEmail]));
        Assert.Equal("2", DuplicateFinder.Find(added, [other, sameName]));
        Assert.Null(DuplicateFinder.Find(added, [other]));
    }

    [Fact]
    public void Only_people_who_share_a_name_get_a_number()
    {
        Candidate Person(string id, string name, int day) =>
            new(id, "cv.pdf", new DateTime(2026, 1, day), new(name, "", "", 1, [], ""), false, null, null, null, true);

        var labels = AgentTools.Labels([Person("b", "SAM LEE", 2), Person("a", "Sam Lee", 1), Person("c", "Mei Tanaka", 3)]);
        Assert.Equal(("Sam Lee (resume 1)", "SAM LEE (resume 2)", "Mei Tanaka"), (labels["a"], labels["b"], labels["c"]));
    }

    [Fact]
    public void Job_tools_are_only_offered_when_a_job_is_open()
    {
        var job = new Job("j", "Engineer", "", DateTime.UtcNow, [Must], null);
        Assert.Equal(["search_candidates", "get_candidate_profile"], AgentTools.DefinitionsFor(null).Select(t => t.Name));
        Assert.Equal(6, AgentTools.DefinitionsFor(job).Count);
    }

    [Theory]
    [InlineData(Role.Hr, Stage.New, Stage.Shortlisted, true)]
    [InlineData(Role.Hr, Stage.Interview, Stage.Rejected, true)]
    [InlineData(Role.Hr, Stage.Interview, Stage.Offer, false)]
    [InlineData(Role.Hr, Stage.Hired, Stage.New, false)]
    [InlineData(Role.HrManager, Stage.Offer, Stage.Hired, true)]
    [InlineData(Role.Employee, Stage.New, Stage.Shortlisted, false)]
    public void Offers_and_hires_are_manager_decisions(Role role, Stage from, Stage to, bool allowed) =>
        Assert.Equal(allowed, new[] { role }.CanMove(from, to));

    // The compiler stops most wrong references. This catches a project reference added by mistake.
    [Fact]
    public void Dependencies_point_inwards()
    {
        string[] References(Type type) => type.Assembly.GetReferencedAssemblies()
            .Select(a => a.Name!).Where(n => n.StartsWith("TalentMatch")).Order().ToArray();

        Assert.Empty(References(typeof(Job)));
        Assert.Equal(["TalentMatch.Domain"], References(typeof(Ranking)));
        Assert.Equal(["TalentMatch.Application", "TalentMatch.Domain"], References(typeof(Infrastructure.DependencyInjection)));
    }
}
