using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using TalentMatch.Application.Accounts;
using TalentMatch.Application.Jobs;

namespace TalentMatch.Tests;

// The real API and a real database, reached over HTTP. Only the AI provider is replaced.
public sealed class TestApp : IDisposable
{
    public const string Password = "correct horse battery";
    public const string Amara = "amara-okafor.pdf", Diego = "diego-santamaria.pdf", Oliver = "oliver-hughes.pdf";

    private readonly string _folder = Directory.CreateTempSubdirectory("talentmatch-").FullName;
    private readonly WebApplicationFactory<Program> _factory;

    public TestApp() => _factory = Create();

    public WebApplicationFactory<Program> Factory => _factory;
    public FakeProvider Ai { get; } = new();
    public string Database => Path.Combine(_folder, "test.db");

    public WebApplicationFactory<Program> Create(string apiKey = "test-key") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseEnvironment("Testing")
            .UseSetting("Chat:ApiKey", apiKey)
            .UseSetting("Storage:SqlitePath", Database)
            .ConfigureTestServices(services =>
                services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Ai))));

    public static string SetupCodeOf(WebApplicationFactory<Program> app) => app.Services.GetRequiredService<SetupCode>().Value;

    public HttpClient Anonymous() => _factory.CreateClient();

    public async Task<HttpClient> SetupAdminAsync()
    {
        var client = Anonymous();
        var response = await client.PostAsJsonAsync("/api/auth/setup", new { code = SetupCodeOf(_factory), name = "Ada Admin", email = "admin@example.com", password = Password });
        return await SignInAsync(client, response);
    }

    // Creates an account the way an admin does, then signs in and replaces the temporary password.
    public async Task<(HttpClient Client, string Id)> AddUserAsync(HttpClient admin, params Role[] roles)
    {
        var email = $"{string.Join('-', roles)}@example.com";
        var user = await (await admin.PostAsync("/api/users", new { name = $"Test {string.Join(' ', roles)}", email, roles, password = "temporary one" })).ReadAsync<UserView>();

        var client = Anonymous();
        await SignInAsync(client, await client.PostAsJsonAsync("/api/auth/login", new { email, password = "temporary one" }));
        await SignInAsync(client, await client.PostAsync("/api/auth/password", new { currentPassword = "temporary one", newPassword = Password }));
        return (client, user.Id);
    }

    public static async Task<HttpClient> SignInAsync(HttpClient client, HttpResponseMessage response)
    {
        var session = await response.ReadAsync<Session>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }

    public void Dispose()
    {
        _factory.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}

public static class HttpExtensions
{
    public static Task<HttpResponseMessage> PostAsync(this HttpClient client, string path, object body) =>
        client.PostAsJsonAsync(path, body, AppJson.Options);

    public static Task<HttpResponseMessage> PutAsync(this HttpClient client, string path, object body) =>
        client.PutAsJsonAsync(path, body, AppJson.Options);

    public static async Task<T> GetAsync<T>(this HttpClient client, string path) => await (await client.GetAsync(path)).ReadAsync<T>();

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        await response.ShouldSucceedAsync();
        return (await response.Content.ReadFromJsonAsync<T>(AppJson.Options))!;
    }

    public static async Task ShouldSucceedAsync(this HttpResponseMessage response) =>
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

    public static Task<HttpResponseMessage> UploadAsync(this HttpClient client, string path, string testFile) =>
        client.PostAsync(path, Pdf(testFile));

    private static MultipartFormDataContent Pdf(string testFile, params (string Name, string Value)[] fields)
    {
        var file = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", testFile)));
        var form = new MultipartFormDataContent { { file, "file", testFile } };
        foreach (var (name, value) in fields) form.Add(new StringContent(value), name);
        return form;
    }

    public const string Description = "We need someone who knows C#. Experience with Kafka is a plus.";

    public static async Task<Job> CreateJobAsync(this HttpClient client, JobDetails details, bool asDraft = false) =>
        await (await client.PostAsync("/api/jobs", new { details, asDraft })).ReadAsync<Job>();

    // To the job if there is one, otherwise only to the library.
    public static Task<HttpResponseMessage> AddSampleAsync(this HttpClient client, string sample, Job? job = null) =>
        client.PostAsync($"/api/samples/{sample}{(job is null ? "" : $"?jobId={job.Id}")}", null);

    public static Task<HttpResponseMessage> ReferAsync(this HttpClient client, Job? job, string testFile) =>
        client.PostAsync("/api/my/referrals", job is null ? Pdf(testFile) : Pdf(testFile, ("jobId", job.Id)));

    public static Task<List<Candidate>> PeopleAsync(this HttpClient client) => client.GetAsync<List<Candidate>>("/api/candidates");

    public static async Task<ListItem> AddToListAsync(this HttpClient client, ListKind kind, string name) =>
        await (await client.PostAsync($"/api/lists/{kind}", new { name })).ReadAsync<ListItem>();

    // A new job with these people as applicants.
    public static async Task<Job> CreateJobWithAsync(this HttpClient client, params string[] samples)
    {
        var job = await client.CreateJobAsync(new JobDetails("Engineer", Description));
        foreach (var sample in samples) await (await client.AddSampleAsync(sample, job)).ShouldSucceedAsync();
        return job;
    }

    public static async Task<Ranking> RankAsync(this HttpClient client, Job job, int topN = 5) =>
        await (await client.PostAsync($"/api/jobs/{job.Id}/ranking", new { topN })).ReadAsync<Ranking>();

    public static Task<Ranking> SavedRankingAsync(this HttpClient client, Job job, int topN = 5) =>
        client.GetAsync<Ranking>($"/api/jobs/{job.Id}/ranking?topN={topN}");

    public static Task<HttpResponseMessage> MoveAsync(this HttpClient client, Job job, Stage stage, string? reason, params string[] ids) =>
        client.PutAsync($"/api/jobs/{job.Id}/stage", new { ids, stage, reason });
}

// Answers like the provider does, deciding each verdict by looking for the word in the resume.
public class FakeProvider : HttpMessageHandler
{
    private static readonly string[] Names = ["Amara Okafor", "Diego Santamaria", "Oliver Hughes"];
    private int _calls;

    public int Calls => _calls;
    public int ImagesReceived { get; private set; }

    // Everything the app sent to the provider.
    public ConcurrentQueue<string> Sent { get; } = new();
    public string? FailChecksContaining { get; set; }
    public string Category { get; set; } = "None";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        using var body = JsonDocument.Parse(await Record(request, ct));
        var root = body.RootElement;

        object reply = request.RequestUri!.AbsolutePath.EndsWith("/embeddings")
            ? new { data = root.GetProperty("input").EnumerateArray().Select((_, i) => new { index = i, embedding = new[] { 1f, i, 0f } }).ToList() }
            : !root.GetProperty("tools")[0].GetProperty("function").GetProperty("name").GetString()!.StartsWith("submit_")
            ? Chat(root)
            : ToolCall(
                root.GetProperty("tools")[0].GetProperty("function").GetProperty("name").GetString()!,
                TextOf(root.GetProperty("messages")[1].GetProperty("content")));

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(reply) };
    }

    private async Task<string> Record(HttpRequestMessage request, CancellationToken ct)
    {
        var body = await request.Content!.ReadAsStringAsync(ct);
        Sent.Enqueue(body);
        return body;
    }

    // As the assistant: uses every tool it is offered once, then answers.
    private static object Chat(JsonElement root)
    {
        if (root.GetProperty("messages").EnumerateArray().Any(m => m.GetProperty("role").GetString() == "tool"))
            return new { choices = new[] { new { message = new { content = "Done." } } } };

        var arguments = JsonSerializer.Serialize(new { query = "C#", candidate = "Amara Okafor", candidates = new[] { "Amara Okafor", "Diego Santamaria" }, top_n = 5 });
        var calls = root.GetProperty("tools").EnumerateArray()
            .Select((t, i) => new { id = $"{i}", function = new { name = t.GetProperty("function").GetProperty("name").GetString(), arguments } }).ToList();
        return new { choices = new[] { new { message = new { content = (string?)null, tool_calls = calls } } } };
    }

    private string TextOf(JsonElement content)
    {
        if (content.ValueKind == JsonValueKind.String) return content.GetString()!;
        ImagesReceived += content.EnumerateArray().Count(p => p.GetProperty("type").GetString() == "image_url");
        return content[0].GetProperty("text").GetString()!;
    }

    private object ToolCall(string tool, string prompt)
    {
        object arguments = tool switch
        {
            "submit_profile" => new
            {
                isResume = true, name = Names.Single(prompt.Contains), headline = "Engineer", location = "",
                yearsExperience = 5, skills = Array.Empty<string>(), summary = "", category = Category, seniority = "senior",
            },
            "submit_categories" => new
            {
                items = Enumerable.Range(1, prompt.Split("<resume person=").Length - 1).Select(i => new { person = i, category = Category, seniority = "mid" }),
            },
            "submit_transcript" => new { readable = true, text = "Oliver Hughes\nDeveloper, 2020 - Present\nBuilt booking services in C# for small businesses" },
            "submit_requirements" => new
            {
                requirements = new[] { new { text = "C#", priority = "must" }, new { text = "Kafka", priority = "nice" } },
            },
            _ when FailChecksContaining is { } text && prompt.Contains(text) => new { verdicts = Array.Empty<object>() },
            _ => new
            {
                verdicts = prompt.Split('\n').Select(line => line.Split(": ")).Where(p => p is [['r', >= '0' and <= '9', ..], _])
                    .Select(p => Verdict(p[0], p[1].Trim(), prompt)),
            },
        };

        var function = new { name = tool, arguments = JsonSerializer.Serialize(arguments) };
        return new { choices = new[] { new { message = new { content = (string?)null, tool_calls = new[] { new { id = "1", function } } } } } };
    }

    private static object Verdict(string id, string word, string prompt)
    {
        var found = prompt[prompt.IndexOf("<resume>", StringComparison.Ordinal)..].Contains(word);
        return new { requirementId = id, status = found ? "met" : "missing", evidence = found ? new[] { word } : [], note = "" };
    }
}
