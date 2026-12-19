using System.Net;
using Microsoft.Data.Sqlite;
using static TalentMatch.Tests.TestApp;

namespace TalentMatch.Tests;

public sealed class HiringTests : IAsyncLifetime
{
    private readonly TestApp _app = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await _app.SetupAdminAsync();

    public Task DisposeAsync()
    {
        _app.Dispose();
        return Task.CompletedTask;
    }

    private Task<List<Candidate>> People() => _client.GetAsync<List<Candidate>>("/api/candidates");

    [Fact]
    public async Task The_same_resume_is_only_added_once_even_when_sent_twice_at_once()
    {
        var responses = await Task.WhenAll(_client.PostAsync($"/api/samples/{Amara}", null), _client.PostAsync($"/api/samples/{Amara}", null));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.BadRequest], responses.Select(r => r.StatusCode).Order());
        Assert.Single(await People());
    }

    [Fact]
    public async Task A_failed_check_is_reported_and_never_scored()
    {
        _app.Ai.FailChecksContaining = "Banco Norte";
        var ranking = await _client.RankAsync(await _client.CreateJobWithAsync(Amara, Diego));

        Assert.Equal(["Diego Santamaria"], ranking.CouldNotCheck);
        Assert.Equal(["Amara Okafor"], ranking.Results.Select(r => r.Candidate.Profile.Name));
    }

    [Fact]
    public async Task Changing_a_priority_rescores_without_calling_the_AI()
    {
        var job = await _client.CreateJobWithAsync(Diego);
        Assert.Equal(25, (await _client.RankAsync(job)).Results.Single().Score);

        var calls = _app.Ai.Calls;
        var requirements = job.Requirements.Select(r => r with { Priority = r.Priority == Priority.Must ? Priority.Nice : Priority.Must });
        await (await _client.PutAsync($"/api/jobs/{job.Id}/requirements", new { requirements })).ShouldSucceedAsync();

        Assert.Equal(75, (await _client.SavedRankingAsync(job)).Results.Single().Score);
        Assert.Equal(calls, _app.Ai.Calls);
    }

    [Fact]
    public async Task People_in_the_process_are_returned_even_below_the_cut()
    {
        var job = await _client.CreateJobWithAsync(Amara, Diego);
        var last = (await _client.RankAsync(job)).Results[^1];
        Assert.Single((await _client.SavedRankingAsync(job, 1)).Results);

        await (await _client.MoveAsync(job, Stage.Shortlisted, null, last.Candidate.Id)).ShouldSucceedAsync();

        var results = (await _client.SavedRankingAsync(job, 1)).Results;
        Assert.Equal([1, 2], results.Select(r => r.Rank));
        Assert.Equal(Stage.Shortlisted, results[1].Stage);
    }

    [Fact]
    public async Task Rejecting_needs_a_reason_and_frees_the_place_for_the_next_person()
    {
        var job = await _client.CreateJobWithAsync(Amara, Diego);
        var first = (await _client.RankAsync(job)).Results[0];

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.MoveAsync(job, Stage.Rejected, " ", first.Candidate.Id)).StatusCode);
        await (await _client.MoveAsync(job, Stage.Rejected, "Not enough Kafka", first.Candidate.Id)).ShouldSucceedAsync();

        var ranking = await _client.SavedRankingAsync(job, 1);
        Assert.Equal(1, ranking.TotalCandidates);
        Assert.NotEqual(first.Candidate.Id, ranking.Results.Single(r => r.Rank == 1).Candidate.Id);
        var rejected = ranking.Results.Single(r => r.Stage == Stage.Rejected);
        Assert.Equal((null, "Not enough Kafka"), (rejected.Rank, rejected.RejectReason));
    }

    [Fact]
    public async Task Bulk_changes_apply_to_everyone_selected()
    {
        var job = await _client.CreateJobWithAsync(Amara, Diego, Oliver);
        var ids = (await People()).Select(c => c.Id).ToArray();

        await (await _client.PutAsync("/api/candidates/active", new { ids = ids[..2], active = false })).ShouldSucceedAsync();
        Assert.Equal(1, (await _client.RankAsync(job)).TotalCandidates);

        await (await _client.MoveAsync(job, Stage.Shortlisted, null, ids)).ShouldSucceedAsync();
        Assert.Equal(3, (await _client.SavedRankingAsync(job)).Results.Count(r => r.Stage == Stage.Shortlisted));

        await (await _client.PostAsync("/api/candidates/delete", new { ids })).ShouldSucceedAsync();
        Assert.Empty(await People());
        Assert.Empty((await _client.SavedRankingAsync(job)).Results);
    }

    [Fact]
    public async Task New_resumes_get_a_category_and_a_job_can_be_limited_to_one()
    {
        var job = await _client.CreateJobWithAsync(Amara);
        _app.Ai.Category = "Java";
        await (await _client.PostAsync($"/api/samples/{Diego}", null)).ShouldSucceedAsync();

        var java = (await _client.GetAsync<List<Category>>("/api/categories")).Single(c => c.Name == "Java");
        await (await _client.PutAsync($"/api/jobs/{job.Id}/category", new { categoryId = java.Id })).ShouldSucceedAsync();
        Assert.Equal(["Diego Santamaria"], (await _client.RankAsync(job)).Results.Select(r => r.Candidate.Profile.Name));

        // Deleting a category keeps its people. They can then be sorted again.
        await (await _client.DeleteAsync($"/api/categories/{java.Id}")).ShouldSucceedAsync();
        Assert.Single(await People(), c => c.CategoryId is null);
        var added = await (await _client.PostAsync("/api/categories", new { name = "Java" })).ReadAsync<Category>();
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/api/categories", new { name = "JAVA" })).StatusCode);
        await (await _client.PostAsync("/api/candidates/categorize", null)).ShouldSucceedAsync();
        Assert.Single(await People(), c => c.CategoryId == added.Id);
    }

    [Fact]
    public async Task Planning_an_interview_moves_someone_forward_but_never_back()
    {
        var job = await _client.CreateJobWithAsync(Amara);
        var candidateId = (await People()).Single().Id;
        var interview = new { candidateId, startsAt = "2030-01-15T10:30" };

        await (await _client.PostAsync($"/api/jobs/{job.Id}/interviews", interview)).ShouldSucceedAsync();
        Assert.Equal(Stage.Interview, (await _client.SavedRankingAsync(job)).Results.Single().Stage);

        await (await _client.MoveAsync(job, Stage.Offer, null, candidateId)).ShouldSucceedAsync();
        await (await _client.PostAsync($"/api/jobs/{job.Id}/interviews", interview)).ShouldSucceedAsync();
        Assert.Equal(Stage.Offer, (await _client.SavedRankingAsync(job)).Results.Single().Stage);

        var record = await _client.GetAsync<HiringRecord>($"/api/candidates/{candidateId}/record");
        Assert.Equal(new DateTime(2030, 1, 15, 10, 30, 0), record.Interviews[0].StartsAt);
        Assert.Equal(["Moved to Offer", "Moved to Interview"], record.Timeline.Select(t => t.Text));
        Assert.All(record.Timeline, t => Assert.Equal("Ada Admin", t.AuthorName));

        var dashboard = await _client.GetAsync<Dashboard>("/api/dashboard");
        Assert.Equal(1, dashboard.Jobs.Single().Stages[Stage.Offer]);
        Assert.Equal(2, dashboard.Upcoming.Count);
    }

    [Fact]
    public async Task Keeping_the_newer_resume_moves_everything_recorded_to_it()
    {
        var job = await _client.CreateJobWithAsync(Amara);
        var older = (await _client.RankAsync(job)).Results.Single().Candidate;
        await (await _client.MoveAsync(job, Stage.Shortlisted, null, older.Id)).ShouldSucceedAsync();
        await (await _client.PostAsync($"/api/candidates/{older.Id}/notes", new { text = "Great call" })).ShouldSucceedAsync();

        var newer = await (await _client.UploadAsync("/api/candidates", "amara-okafor-updated.pdf")).ReadAsync<Candidate>();
        Assert.Equal(older.Id, newer.DuplicateOf);
        await (await _client.PostAsync($"/api/candidates/{newer.Id}/duplicate", new { keep = "new" })).ShouldSucceedAsync();

        var kept = (await _client.SavedRankingAsync(job)).Results.Single();
        Assert.Equal((newer.Id, Stage.Shortlisted, null), (kept.Candidate.Id, kept.Stage, kept.Score));
        Assert.Contains((await _client.GetAsync<HiringRecord>($"/api/candidates/{newer.Id}/record")).Timeline, t => t.Text == "Great call");
    }

    [Theory]
    [InlineData("old", 1)]
    [InlineData("both", 2)]
    public async Task Other_duplicate_answers_keep_the_right_resumes(string keep, int expected)
    {
        await (await _client.PostAsync($"/api/samples/{Amara}", null)).ShouldSucceedAsync();
        var newer = await (await _client.UploadAsync("/api/candidates", "amara-okafor-updated.pdf")).ReadAsync<Candidate>();
        await (await _client.PostAsync($"/api/candidates/{newer.Id}/duplicate", new { keep })).ShouldSucceedAsync();

        var left = await People();
        Assert.Equal(expected, left.Count);
        Assert.All(left, c => Assert.Null(c.DuplicateOf));
        Assert.Contains(left, c => c.FileName == Amara);
    }

    [Fact]
    public async Task A_scan_is_read_from_its_page_images_and_only_added_once()
    {
        var scan = await (await _client.UploadAsync("/api/candidates", "scanned.pdf")).ReadAsync<Candidate>();

        Assert.True(scan.IsScan);
        Assert.Equal("Oliver Hughes", scan.Profile.Name);
        Assert.Equal(1, _app.Ai.ImagesReceived);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.UploadAsync("/api/candidates", "scanned.pdf")).StatusCode);
    }

    [Fact]
    public async Task A_database_from_before_stages_and_accounts_is_upgraded()
    {
        var job = await _client.CreateJobWithAsync(Amara);
        var amara = (await People()).Single();
        await (await _client.UploadAsync("/api/candidates", "amara-okafor-updated.pdf")).ShouldSucceedAsync();
        await using (var conn = new SqliteConnection($"Data Source={_app.Database}"))
        {
            await conn.OpenAsync();
            var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                DROP TABLE Interviews; DROP TABLE Timeline; DROP TABLE Applications;
                ALTER TABLE Candidates DROP COLUMN DuplicateOf; ALTER TABLE Candidates DROP COLUMN IsScan;
                ALTER TABLE Candidates DROP COLUMN Email; ALTER TABLE Candidates DROP COLUMN IsActive;
                ALTER TABLE Candidates DROP COLUMN CategoryId; ALTER TABLE Candidates DROP COLUMN ReferredById;
                ALTER TABLE Jobs DROP COLUMN CategoryId;
                DROP TABLE Categories; DROP TABLE RefreshTokens; DROP TABLE Users;
                CREATE TABLE Shortlist (JobId TEXT NOT NULL, CandidateId TEXT NOT NULL, PRIMARY KEY (JobId, CandidateId));
                INSERT INTO Shortlist VALUES ('{job.Id}', '{amara.Id}');
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        await using var upgraded = _app.Create();
        var client = upgraded.CreateClient();
        await SignInAsync(client, await client.PostAsync("/api/auth/setup", new { name = "Ada", email = "a@example.com", password = Password }));

        var people = await client.GetAsync<List<Candidate>>("/api/candidates");
        Assert.Equal(amara.Id, people.Single(c => c.FileName != Amara).DuplicateOf);
        Assert.All(people, c => Assert.Equal((true, "amara.okafor@example.com"), (c.IsActive, c.Email)));
        Assert.Equal(Stage.Shortlisted, (await client.SavedRankingAsync(job)).Results.Single().Stage);
        Assert.NotEmpty(await client.GetAsync<List<Category>>("/api/categories"));
    }
}
