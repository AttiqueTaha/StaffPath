using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using TalentMatch.Api.Models;

namespace TalentMatch.Api.Tests;

// Runs the real API and a real database over HTTP. Only the AI provider is replaced.
public sealed class ApiTests : IDisposable
{
    private const string Amara = "amara-okafor.pdf", Diego = "diego-santamaria.pdf", Oliver = "oliver-hughes.pdf";

    private readonly string _database = Path.Combine(Path.GetTempPath(), $"talentmatch-{Guid.NewGuid():N}.db");
    private readonly FakeProvider _ai = new();
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    public ApiTests()
    {
        _app = CreateApp("test-key");
        _client = _app.CreateClient();
    }

    private WebApplicationFactory<Program> CreateApp(string apiKey) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseEnvironment("Testing")
            .UseSetting("Chat:ApiKey", apiKey)
            .UseSetting("Storage:SqlitePath", _database)
            .ConfigureTestServices(services =>
                services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => _ai))));

    public void Dispose()
    {
        _app.Dispose();
        SqliteConnection.ClearAllPools();
        File.Delete(_database);
    }

    [Fact]
    public async Task A_missing_key_explains_how_to_set_one()
    {
        await using var app = CreateApp("");
        var response = await app.CreateClient().GetAsync("/api/candidates");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("Chat:ApiKey", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_same_resume_is_only_added_once_even_when_sent_twice_at_once()
    {
        var responses = await Task.WhenAll(AddSample(Amara), AddSample(Amara));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], responses.Select(r => r.StatusCode).Order());
        Assert.Single((await _client.GetFromJsonAsync<List<CandidateSummary>>("/api/candidates"))!);
    }

    [Fact]
    public async Task A_failed_check_is_reported_and_never_scored()
    {
        _ai.FailChecksContaining = "Banco Norte";
        var job = await CreateJobWith(Amara, Diego);

        var ranking = await Rank(job, topN: 5);

        Assert.Equal(["Diego Santamaria"], ranking.CouldNotCheck);
        Assert.Equal(["Amara Okafor"], ranking.Results.Select(r => r.Candidate.Profile.Name));
    }

    [Fact]
    public async Task Changing_a_priority_rescores_without_calling_the_AI()
    {
        var job = await CreateJobWith(Diego);
        Assert.Equal(25, (await Rank(job, 5)).Results.Single().Score);

        var calls = _ai.Calls;
        var swapped = job.Requirements.Select(r => r with { Priority = r.Priority == Priority.Must ? Priority.Nice : Priority.Must });
        (await _client.PutAsJsonAsync($"/api/jobs/{job.Id}/requirements", new { requirements = swapped })).EnsureSuccessStatusCode();

        Assert.Equal(75, (await Saved(job, 5)).Results.Single().Score);
        Assert.Equal(calls, _ai.Calls);
    }

    [Fact]
    public async Task Shortlisted_people_are_returned_even_below_the_cut()
    {
        var job = await CreateJobWith(Amara, Diego);
        var last = (await Rank(job, 5)).Results[^1];
        Assert.Single((await Saved(job, 1)).Results);

        (await _client.PutAsync($"/api/jobs/{job.Id}/shortlist/{last.Candidate.Id}", null)).EnsureSuccessStatusCode();

        var results = (await Saved(job, 1)).Results;
        Assert.Equal([1, 2], results.Select(r => r.Rank));
        Assert.True(results[1].Shortlisted);
    }

    [Fact]
    public async Task Deleting_a_candidate_removes_them_from_rankings()
    {
        var job = await CreateJobWith(Amara, Oliver);
        var first = (await Rank(job, 5)).Results[0];

        (await _client.DeleteAsync($"/api/candidates/{first.Candidate.Id}")).EnsureSuccessStatusCode();

        Assert.DoesNotContain((await Saved(job, 5)).Results, r => r.Candidate.Id == first.Candidate.Id);
    }

    private Task<HttpResponseMessage> AddSample(string name) => _client.PostAsync($"/api/samples/{name}", null);

    private async Task<Job> CreateJobWith(params string[] samples)
    {
        foreach (var sample in samples) (await AddSample(sample)).EnsureSuccessStatusCode();
        var response = await _client.PostAsJsonAsync("/api/jobs",
            new CreateJobRequest("Engineer", "We need someone who knows C#. Experience with Kafka is a plus."));
        return (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Job>())!;
    }

    private async Task<Ranking> Rank(Job job, int topN)
    {
        var response = await _client.PostAsJsonAsync($"/api/jobs/{job.Id}/ranking", new RankRequest(topN));
        return (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<Ranking>())!;
    }

    private async Task<Ranking> Saved(Job job, int topN) =>
        (await _client.GetFromJsonAsync<Ranking>($"/api/jobs/{job.Id}/ranking?topN={topN}"))!;

    // Answers like the provider does, deciding each verdict by looking for the word in the resume.
    private class FakeProvider : HttpMessageHandler
    {
        private static readonly string[] Names = ["Amara Okafor", "Diego Santamaria", "Oliver Hughes"];
        private int _calls;

        public int Calls => _calls;
        public string? FailChecksContaining { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            var root = body.RootElement;

            object reply = request.RequestUri!.AbsolutePath.EndsWith("/embeddings")
                ? new { data = root.GetProperty("input").EnumerateArray().Select((_, i) => new { index = i, embedding = new[] { 1f, i, 0f } }).ToList() }
                : ToolCall(
                    root.GetProperty("tools")[0].GetProperty("function").GetProperty("name").GetString()!,
                    root.GetProperty("messages")[1].GetProperty("content").GetString()!);

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(reply) };
        }

        private object ToolCall(string tool, string prompt)
        {
            object arguments = tool switch
            {
                "submit_profile" => new
                {
                    isResume = true, name = Names.Single(prompt.Contains), headline = "Engineer", location = "",
                    yearsExperience = 5, skills = Array.Empty<string>(), summary = "",
                },
                "submit_requirements" => new
                {
                    requirements = new[] { new { text = "C#", priority = "must" }, new { text = "Kafka", priority = "nice" } },
                },
                _ when FailChecksContaining is { } text && prompt.Contains(text) => new { verdicts = Array.Empty<object>() },
                _ => new { verdicts = new[] { Verdict("r1", "C#", prompt), Verdict("r2", "Kafka", prompt) } },
            };

            return new
            {
                choices = new[]
                {
                    new
                    {
                        message = new
                        {
                            content = (string?)null,
                            tool_calls = new[]
                            {
                                new { id = "1", function = new { name = tool, arguments = JsonSerializer.Serialize(arguments) } },
                            },
                        },
                    },
                },
            };
        }

        private static object Verdict(string id, string word, string prompt)
        {
            var found = prompt[prompt.IndexOf("<resume>", StringComparison.Ordinal)..].Contains(word);
            return new { requirementId = id, status = found ? "met" : "missing", evidence = found ? new[] { word } : [], note = "" };
        }
    }
}
