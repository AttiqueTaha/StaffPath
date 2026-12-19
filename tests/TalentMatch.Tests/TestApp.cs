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

namespace TalentMatch.Tests;

// The real API and a real database, reached over HTTP. Only the AI provider is replaced.
public sealed class TestApp : IDisposable
{
    public const string Password = "correct horse battery";
    public const string Amara = "amara-okafor.pdf", Diego = "diego-santamaria.pdf", Oliver = "oliver-hughes.pdf";

    private readonly string _folder = Directory.CreateTempSubdirectory("talentmatch-").FullName;
    private readonly WebApplicationFactory<Program> _factory;

    public TestApp() => _factory = Create();

    public FakeProvider Ai { get; } = new();
    public string Database => Path.Combine(_folder, "test.db");

    public WebApplicationFactory<Program> Create(string apiKey = "test-key") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseEnvironment("Testing")
            .UseSetting("Chat:ApiKey", apiKey)
            .UseSetting("Storage:SqlitePath", Database)
            .ConfigureTestServices(services =>
                services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Ai))));

    public HttpClient Anonymous() => _factory.CreateClient();

    public async Task<HttpClient> SetupAdminAsync()
    {
        var client = Anonymous();
        var response = await client.PostAsJsonAsync("/api/auth/setup", new { name = "Ada Admin", email = "admin@example.com", password = Password });
        return await SignInAsync(client, response);
    }

    // Creates an account the way an admin does, then signs in and replaces the temporary password.
    public async Task<(HttpClient Client, string Id)> AddUserAsync(HttpClient admin, Role role)
    {
        var email = $"{role}@example.com";
        var user = await (await admin.PostAsync("/api/users", new { name = $"Test {role}", email, role, password = "temporary one" })).ReadAsync<UserView>();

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

    public static Task<HttpResponseMessage> UploadAsync(this HttpClient client, string path, string testFile)
    {
        var file = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", testFile)));
        return client.PostAsync(path, new MultipartFormDataContent { { file, "file", testFile } });
    }

    public static async Task<Job> CreateJobWithAsync(this HttpClient client, params string[] samples)
    {
        foreach (var sample in samples) await (await client.PostAsync($"/api/samples/{sample}", null)).ShouldSucceedAsync();
        return await (await client.PostAsync("/api/jobs",
            new { title = "Engineer", description = "We need someone who knows C#. Experience with Kafka is a plus." })).ReadAsync<Job>();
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
    public string? FailChecksContaining { get; set; }
    public string Category { get; set; } = ".NET";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
        var root = body.RootElement;

        object reply = request.RequestUri!.AbsolutePath.EndsWith("/embeddings")
            ? new { data = root.GetProperty("input").EnumerateArray().Select((_, i) => new { index = i, embedding = new[] { 1f, i, 0f } }).ToList() }
            : ToolCall(
                root.GetProperty("tools")[0].GetProperty("function").GetProperty("name").GetString()!,
                TextOf(root.GetProperty("messages")[1].GetProperty("content")));

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(reply) };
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
                yearsExperience = 5, skills = Array.Empty<string>(), summary = "", category = Category,
            },
            "submit_categories" => new { items = prompt.Split('\n').Select((_, i) => new { person = i + 1, category = "Java" }) },
            "submit_transcript" => new { readable = true, text = "Oliver Hughes\nDeveloper, 2020 - Present\nBuilt booking services in C# for small businesses" },
            "submit_requirements" => new
            {
                requirements = new[] { new { text = "C#", priority = "must" }, new { text = "Kafka", priority = "nice" } },
            },
            _ when FailChecksContaining is { } text && prompt.Contains(text) => new { verdicts = Array.Empty<object>() },
            _ => new { verdicts = new[] { Verdict("r1", "C#", prompt), Verdict("r2", "Kafka", prompt) } },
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
