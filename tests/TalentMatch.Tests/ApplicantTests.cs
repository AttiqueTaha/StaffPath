using System.Net;
using Microsoft.Data.Sqlite;
using TalentMatch.Application.Hiring;
using TalentMatch.Application.Jobs;
using static TalentMatch.Tests.HttpExtensions;
using static TalentMatch.Tests.TestApp;

namespace TalentMatch.Tests;

public sealed class ApplicantTests : IAsyncLifetime
{
    private const string Updated = "amara-okafor-updated.pdf";

    private readonly TestApp _app = new();
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await _app.SetupAdminAsync();

    public Task DisposeAsync()
    {
        _app.Dispose();
        return Task.CompletedTask;
    }

    private async Task<JobListItem> Listed(Job job) =>
        (await _client.GetAsync<List<JobListItem>>("/api/jobs")).Single(j => j.Job.Id == job.Id);

    private Task<HttpResponseMessage> RankOnly(Job job, params CandidateGroup[] groups) =>
        _client.PutAsync($"/api/jobs/{job.Id}/ranked-groups", new { groups });

    private async Task<string[]> Ranked(Job job) =>
        (await _client.RankAsync(job)).Results.Where(r => r.Rank is not null).Select(r => r.Candidate.Profile.Name).Order().ToArray();

    [Fact]
    public async Task A_resume_sent_to_a_job_takes_its_category_and_a_known_person_keeps_theirs()
    {
        var nurse = await _client.AddToListAsync(ListKind.Categories, "Nurse");
        var chef = await _client.AddToListAsync(ListKind.Categories, "Chef");
        var first = await _client.CreateJobAsync(new JobDetails("Nurse", Description, nurse.Id));
        var second = await _client.CreateJobAsync(new JobDetails("Chef", Description, chef.Id));
        _app.Ai.Category = "Chef";

        await (await _client.AddSampleAsync(Amara, first)).ShouldSucceedAsync();
        var amara = (await _client.PeopleAsync()).Single();
        Assert.Equal((nurse.Id, Seniority.Senior), (amara.CategoryId, amara.Seniority!.Value));

        // The same file sent to another job, and the same person added from the library.
        await (await _client.AddSampleAsync(Amara, second)).ShouldSucceedAsync();
        var third = await _client.CreateJobAsync(new JobDetails("Chef 2", Description, chef.Id));
        await (await _client.PostAsync($"/api/jobs/{third.Id}/applicants", new { ids = new[] { amara.Id } })).ShouldSucceedAsync();

        Assert.Equal(nurse.Id, (await _client.PeopleAsync()).Single().CategoryId);
        Assert.Equal(["Amara Okafor"], await Ranked(second));
        Assert.Equal(["Amara Okafor"], await Ranked(third));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.AddSampleAsync(Amara, second)).StatusCode);
    }

    [Fact]
    public async Task Each_job_chooses_which_groups_are_ranked()
    {
        var nurse = await _client.AddToListAsync(ListKind.Categories, "Nurse");
        var chef = await _client.AddToListAsync(ListKind.Categories, "Chef");
        var job = await _client.CreateJobAsync(new JobDetails("Nurse", Description, nurse.Id));
        await (await _client.AddSampleAsync(Diego, job)).ShouldSucceedAsync();
        await (await _client.ReferAsync(job, Updated)).ShouldSucceedAsync();
        _app.Ai.Category = "Nurse";
        await (await _client.AddSampleAsync(Oliver)).ShouldSucceedAsync();
        _app.Ai.Category = "Chef";
        await (await _client.AddSampleAsync(Amara)).ShouldSucceedAsync(); // In the library, but another category.

        Assert.Equal(["Amara Okafor", "Diego Santamaria"], await Ranked(job)); // The default.
        await (await RankOnly(job, CandidateGroup.Referrals)).ShouldSucceedAsync();
        Assert.Equal(["Amara Okafor"], await Ranked(job));
        await (await RankOnly(job, CandidateGroup.Library)).ShouldSucceedAsync();
        Assert.Equal(["Oliver Hughes"], await Ranked(job));
        await (await RankOnly(job, CandidateGroup.Applicants, CandidateGroup.Library)).ShouldSucceedAsync();
        Assert.Equal(["Diego Santamaria", "Oliver Hughes"], await Ranked(job));
        Assert.Equal(HttpStatusCode.BadRequest, (await RankOnly(job)).StatusCode);

        var sources = (await _client.SavedRankingAsync(job)).Results.ToDictionary(r => r.Candidate.Profile.Name, r => r.Application);
        Assert.Equal(ApplicationSource.Applied, sources["Diego Santamaria"]!.Source);
        Assert.Equal((ApplicationSource.Referred, "Ada Admin"), (sources["Amara Okafor"]!.Source, sources["Amara Okafor"]!.ReferredBy));
        Assert.Null(sources["Oliver Hughes"]);

        // Inactive people are never ranked.
        var oliver = (await _client.PeopleAsync()).Single(c => c.FileName == Oliver).Id;
        await (await _client.PutAsync("/api/candidates/active", new { ids = new[] { oliver }, active = false })).ShouldSucceedAsync();
        Assert.Equal(["Diego Santamaria"], await Ranked(job));
    }

    [Fact]
    public async Task The_library_is_limited_to_the_chosen_categories()
    {
        var nurse = await _client.AddToListAsync(ListKind.Categories, "Nurse");
        var chef = await _client.AddToListAsync(ListKind.Categories, "Chef");
        foreach (var (sample, category) in new[] { (Amara, "Nurse"), (Diego, "Chef"), (Oliver, "None") })
        {
            _app.Ai.Category = category;
            await (await _client.AddSampleAsync(sample)).ShouldSucceedAsync();
        }
        Task<HttpResponseMessage> Choose(Job job, params string[] libraryCategoryIds) =>
            _client.PutAsync($"/api/jobs/{job.Id}/ranked-groups", new { groups = new[] { CandidateGroup.Library }, libraryCategoryIds });

        // A job without a category ranks nobody from the library until one is chosen, and asks the AI nothing.
        var any = await _client.CreateJobWithAsync();
        await (await RankOnly(any, CandidateGroup.Library)).ShouldSucceedAsync();
        var calls = _app.Ai.Calls;
        Assert.Empty(await Ranked(any));
        Assert.Equal(calls, _app.Ai.Calls);

        var job = await _client.CreateJobAsync(new JobDetails("Nurse", Description, nurse.Id));
        await (await RankOnly(job, CandidateGroup.Library)).ShouldSucceedAsync();
        Assert.Equal(["Amara Okafor"], await Ranked(job));
        await (await Choose(job, nurse.Id, chef.Id)).ShouldSucceedAsync();
        Assert.Equal(["Amara Okafor", "Diego Santamaria"], await Ranked(job));
        await (await Choose(job, chef.Id)).ShouldSucceedAsync();
        await (await RankOnly(job, CandidateGroup.Applicants, CandidateGroup.Library)).ShouldSucceedAsync(); // Keeps the choice.
        Assert.Equal(["Diego Santamaria"], await Ranked(job));

        // Merging moves the choice along, also when the job already had both.
        await (await Choose(job, nurse.Id, chef.Id)).ShouldSucceedAsync();
        await (await _client.PostAsync($"/api/lists/categories/{chef.Id}/merge", new { intoId = nurse.Id })).ShouldSucceedAsync();
        Assert.Equal(["Amara Okafor", "Diego Santamaria"], await Ranked(job));
    }

    [Fact]
    public async Task Moving_someone_from_the_library_makes_them_an_applicant()
    {
        var job = await _client.CreateJobWithAsync();
        await (await _client.AddSampleAsync(Amara)).ShouldSucceedAsync();
        var id = (await _client.PeopleAsync()).Single().Id;
        Assert.Empty(await Ranked(job));

        await (await _client.MoveAsync(job, Stage.Shortlisted, null, id)).ShouldSucceedAsync();

        var application = (await _client.SavedRankingAsync(job)).Results.Single().Application!;
        Assert.Equal((Stage.Shortlisted, ApplicationSource.Library), (application.Stage, application.Source));
        Assert.Equal(["Amara Okafor"], await Ranked(job));
        Assert.Equal(1, (await Listed(job)).Stages[Stage.Shortlisted]);

        // Going back to New keeps them in the process. Only then can they be taken off the job.
        async Task<int> Remove() => (await (await _client.PostAsync($"/api/jobs/{job.Id}/applicants/remove", new { ids = new[] { id } })).ReadAsync<Dictionary<string, int>>())["removed"];
        Assert.Equal(0, await Remove());
        await (await _client.MoveAsync(job, Stage.New, null, id)).ShouldSucceedAsync();
        Assert.Equal(Stage.New, (await _client.SavedRankingAsync(job)).Results.Single().Application!.Stage);
        Assert.Equal(1, await Remove());
        Assert.Empty((await _client.SavedRankingAsync(job)).Results);
        Assert.Single(await _client.PeopleAsync());
    }

    [Fact]
    public async Task Employees_choose_an_open_job_and_see_only_that_one()
    {
        var open = await _client.CreateJobAsync(new JobDetails("Open job", Description));
        var draft = await _client.CreateJobAsync(new JobDetails("Draft job", Description), asDraft: true);
        await (await _client.AddSampleAsync(Amara)).ShouldSucceedAsync();
        var (employee, _) = await _app.AddUserAsync(_client, Role.Employee);

        Assert.Equal(["Open job"], (await employee.GetAsync<List<OpenJob>>("/api/my/jobs")).Select(j => j.Title));
        Assert.Equal(HttpStatusCode.BadRequest, (await employee.ReferAsync(draft, Updated)).StatusCode);
        await (await employee.ReferAsync(open, Updated)).ShouldSucceedAsync();

        var referral = (await employee.GetAsync<List<Referral>>("/api/my/referrals")).Single();
        Assert.Equal(new ReferralStage("Open job", Stage.New), referral.Stages.Single());
    }

    [Fact]
    public async Task A_referral_added_to_another_job_stays_a_referral()
    {
        var first = await _client.CreateJobAsync(new JobDetails("First", Description));
        var second = await _client.CreateJobAsync(new JobDetails("Second", Description));
        var third = await _client.CreateJobAsync(new JobDetails("Third", Description));
        var (employee, _) = await _app.AddUserAsync(_client, Role.Employee);
        await (await employee.ReferAsync(first, Updated)).ShouldSucceedAsync();
        var id = (await _client.PeopleAsync()).Single().Id;

        await (await _client.PostAsync($"/api/jobs/{second.Id}/applicants", new { ids = new[] { id } })).ShouldSucceedAsync();
        await (await _client.MoveAsync(third, Stage.Shortlisted, null, id)).ShouldSucceedAsync();

        foreach (var job in new[] { first, second, third })
        {
            var application = (await _client.SavedRankingAsync(job)).Results.Single().Application!;
            Assert.Equal((ApplicationSource.Referred, "Test Employee"), (application.Source, application.ReferredBy));
        }

        var stages = (await employee.GetAsync<List<Referral>>("/api/my/referrals")).Single().Stages.OrderBy(s => s.JobTitle);
        Assert.Equal([new("First", Stage.New), new("Second", Stage.New), new("Third", Stage.Shortlisted)], stages);
    }

    [Fact]
    public async Task Someone_can_be_referred_without_a_job_and_waits_for_HR()
    {
        var job = await _client.CreateJobWithAsync();
        var (employee, _) = await _app.AddUserAsync(_client, Role.Employee);
        await (await employee.ReferAsync(null, Updated)).ShouldSucceedAsync();

        var person = (await _client.PeopleAsync()).Single();
        Assert.Equal("Test Employee", person.ReferredBy);
        Assert.Empty((await employee.GetAsync<List<Referral>>("/api/my/referrals")).Single().Stages);
        async Task<List<WaitingReferral>> Waiting() => (await _client.GetAsync<Dashboard>("/api/dashboard")).WaitingReferrals;
        Assert.Equal((person.Id, "Amara Okafor", "Test Employee"), ((await Waiting()).Single().CandidateId, (await Waiting()).Single().Name, (await Waiting()).Single().ReferredBy));

        // Sending the same file again without a job changes nothing and explains what to do.
        var again = await employee.ReferAsync(null, Updated);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("choose a job", await again.Content.ReadAsStringAsync());

        await (await _client.PostAsync($"/api/jobs/{job.Id}/applicants", new { ids = new[] { person.Id } })).ShouldSucceedAsync();
        Assert.Empty(await Waiting());
        Assert.Equal(ApplicationSource.Referred, (await _client.SavedRankingAsync(job)).Results.Single().Application!.Source);
        Assert.Equal(new ReferralStage("Engineer", Stage.New), (await employee.GetAsync<List<Referral>>("/api/my/referrals")).Single().Stages.Single());
    }

    [Fact]
    public async Task Someone_already_in_the_library_shows_who_referred_them_later()
    {
        await (await _client.UploadAsync("/api/candidates", Updated)).ShouldSucceedAsync();
        Assert.Null((await _client.PeopleAsync()).Single().ReferredBy);
        var job = await _client.CreateJobWithAsync();
        var (employee, _) = await _app.AddUserAsync(_client, Role.Employee);

        await (await employee.ReferAsync(job, Updated)).ShouldSucceedAsync();

        Assert.Equal("Test Employee", (await _client.PeopleAsync()).Single().ReferredBy);
    }

    [Fact]
    public async Task Keeping_the_newer_resume_in_the_same_job_keeps_the_stage_and_the_referrer()
    {
        var job = await _client.CreateJobWithAsync();
        var (employee, _) = await _app.AddUserAsync(_client, Role.Employee);
        await (await employee.ReferAsync(job, Updated)).ShouldSucceedAsync();
        var older = (await _client.PeopleAsync()).Single();
        await (await _client.MoveAsync(job, Stage.Interview, null, older.Id)).ShouldSucceedAsync();

        var newer = await (await _client.AddSampleAsync(Amara, job)).ReadAsync<Candidate>();
        Assert.Equal(older.Id, newer.DuplicateOf);
        await (await _client.PostAsync($"/api/candidates/{newer.Id}/duplicate", new { keep = "new" })).ShouldSucceedAsync();

        var kept = (await _client.SavedRankingAsync(job)).Results.Single();
        Assert.Equal((newer.Id, Stage.Interview, ApplicationSource.Referred, "Test Employee"),
            (kept.Candidate.Id, kept.Application!.Stage, kept.Application.Source, kept.Application.ReferredBy));
    }

    [Fact]
    public async Task Sorting_reads_resumes_without_names_and_sets_category_and_seniority()
    {
        foreach (var sample in new[] { Amara, Diego }) await (await _client.AddSampleAsync(sample)).ShouldSucceedAsync();
        var ids = (await _client.PeopleAsync()).Select(c => c.Id).ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/api/candidates/categorize", new { ids })).StatusCode);

        var nurse = await _client.AddToListAsync(ListKind.Categories, "Nurse");
        _app.Ai.Category = "Nurse";
        _app.Ai.Sent.Clear();
        await (await _client.PostAsync("/api/candidates/categorize", new { ids })).ShouldSucceedAsync();

        Assert.All(await _client.PeopleAsync(), c => Assert.Equal((nurse.Id, Seniority.Mid), (c.CategoryId, c.Seniority!.Value)));
        var sent = Assert.Single(_app.Ai.Sent);
        Assert.DoesNotContain("Amara", sent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@example.com", sent);

        // If nothing fits, the old category stays.
        _app.Ai.Category = "None";
        await (await _client.PostAsync("/api/candidates/categorize", new { ids })).ShouldSucceedAsync();
        Assert.All(await _client.PeopleAsync(), c => Assert.Equal(nurse.Id, c.CategoryId));
    }

    // ---- Upgrade ----

    // The database as it was before the job portal: one role per user, and a job ranked the library.
    [Fact]
    public async Task Upgrading_keeps_roles_checks_stages_and_referrals()
    {
        var job = await _client.CreateJobWithAsync(Amara, Diego, Oliver);
        await _client.RankAsync(job);
        var people = (await _client.PeopleAsync()).ToDictionary(c => c.FileName, c => c.Id);
        await using (var conn = new SqliteConnection($"Data Source={_app.Database}"))
        {
            await conn.OpenAsync();
            var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                ALTER TABLE Users ADD COLUMN Role TEXT NOT NULL DEFAULT 'Admin'; DROP TABLE UserRoles;
                DROP TABLE JobBudgets; DROP TABLE JobEvents; DROP TABLE Applications;
                CREATE TABLE Applications (JobId TEXT NOT NULL, CandidateId TEXT NOT NULL, Stage TEXT NOT NULL, RejectReason TEXT, PRIMARY KEY (JobId, CandidateId));
                INSERT INTO Applications VALUES ('{job.Id}', '{people[Diego]}', 'Interview', NULL);
                UPDATE Candidates SET ReferredById = (SELECT Id FROM Users) WHERE Id = '{people[Diego]}';
                DELETE FROM Evaluations WHERE CandidateId = '{people[Oliver]}';
                PRAGMA user_version = 0;
                """;
            await cmd.ExecuteNonQueryAsync();
        }

        await using var upgraded = _app.Create();
        var client = upgraded.CreateClient();
        await SignInAsync(client, await client.PostAsync("/api/auth/login", new { email = "admin@example.com", password = Password }));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users")).StatusCode);
        var ranking = await client.SavedRankingAsync(job);
        Assert.Equal((2, 2), (ranking.TotalCandidates, ranking.CheckedCandidates));
        var found = ranking.Results.ToDictionary(r => r.Candidate.Id, r => (r.Application!.Stage, r.Application.Source));
        Assert.Equal((Stage.New, ApplicationSource.Applied), found[people[Amara]]);
        Assert.Equal((Stage.Interview, ApplicationSource.Referred), found[people[Diego]]);
        Assert.Equal(3, (await client.PeopleAsync()).Count);
    }

    // The upgrade to version 1 fills in who referred people. Running it again would undo later changes.
    [Fact]
    public async Task Upgrading_from_version_1_leaves_existing_records_alone()
    {
        await (await _client.UploadAsync("/api/candidates", Updated)).ShouldSucceedAsync();
        var job = await _client.CreateJobWithAsync();
        await (await _client.ReferAsync(job, Updated)).ShouldSucceedAsync();
        var before = (await _client.SavedRankingAsync(job)).Results.Single().Application;
        await using (var conn = new SqliteConnection($"Data Source={_app.Database}"))
        {
            await conn.OpenAsync();
            var cmd = conn.CreateCommand();
            cmd.CommandText = "DROP TABLE JobLibraryCategories; PRAGMA user_version = 1;";
            await cmd.ExecuteNonQueryAsync();
        }

        await using var upgraded = _app.Create();
        var client = upgraded.CreateClient();
        await SignInAsync(client, await client.PostAsync("/api/auth/login", new { email = "admin@example.com", password = Password }));

        Assert.Equal(ApplicationSource.Referred, before!.Source);
        Assert.Equal(before, (await client.SavedRankingAsync(job)).Results.Single().Application);
    }
}
