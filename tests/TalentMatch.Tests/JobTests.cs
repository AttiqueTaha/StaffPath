using System.Net;
using System.Reflection;
using Microsoft.Data.Sqlite;
using TalentMatch.Application.Assistant;
using TalentMatch.Application.Hiring;
using TalentMatch.Application.Jobs;
using static TalentMatch.Tests.HttpExtensions;
using static TalentMatch.Tests.TestApp;

namespace TalentMatch.Tests;

public sealed class JobTests : IAsyncLifetime
{
    private const string Updated = "amara-okafor-updated.pdf";
    private static readonly JobBudget Budget = new(987654.50m, "USD", PayPeriod.Year);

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

    private Task<HttpResponseMessage> SetStatus(Job job, JobStatus status) => _client.PutAsync($"/api/jobs/{job.Id}/status", new { status });

    // ---- Details ----

    [Fact]
    public async Task A_job_keeps_everything_entered_and_records_who_changed_it()
    {
        var category = await _client.AddToListAsync(ListKind.Categories, "Engineer");
        var department = await _client.AddToListAsync(ListKind.Departments, "Product");
        var jobType = await _client.AddToListAsync(ListKind.JobTypes, "Full-time");
        var (_, manager) = await _app.AddUserAsync(_client, Role.Employee);
        var details = new JobDetails(" Engineer ", Description, category.Id, Seniority.Senior, department.Id, "Lahore", WorkMode.Hybrid,
            jobType.Id, "40 a week", 2, new DateOnly(2099, 12, 31), manager, Budget);
        var job = await _client.CreateJobAsync(details, asDraft: true);

        var item = await Listed(job);
        Assert.Equal(
            ("Engineer", category.Id, Seniority.Senior, department.Id, "Lahore", WorkMode.Hybrid, jobType.Id),
            (item.Job.Title, item.Job.CategoryId, item.Job.Seniority!.Value, item.Job.DepartmentId, item.Job.Location, item.Job.WorkMode, item.Job.JobTypeId));
        Assert.Equal(("40 a week", 2, new DateOnly(2099, 12, 31), JobStatus.Draft, "Test Employee"),
            (item.Job.Hours, item.Job.Openings, item.Job.ClosingDate!.Value, item.Job.Status, item.HiringManager));
        Assert.Equal(Budget, await _client.GetAsync<JobBudget>($"/api/jobs/{job.Id}/budget"));

        await (await _client.PutAsync($"/api/jobs/{job.Id}", details with { Title = "Lead Engineer", Budget = null })).ShouldSucceedAsync();
        Assert.Equal("Lead Engineer", (await Listed(job)).Job.Title);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.GetAsync($"/api/jobs/{job.Id}/budget")).StatusCode);

        var history = await _client.GetAsync<List<JobEvent>>($"/api/jobs/{job.Id}/history");
        Assert.Equal(["Maximum budget removed", "Details changed", "Maximum budget set", "Created as a draft"], history.Select(e => e.Text));
        Assert.All(history, e => Assert.Equal("Ada Admin", e.UserName));
    }

    [Theory]
    [InlineData("", 1, null, null)]
    [InlineData("Engineer", 0, null, null)]
    [InlineData("Engineer", 1, "2020-01-01", null)]
    [InlineData("Engineer", 1, null, "RUPEES")]
    public async Task Bad_details_are_refused_before_the_AI_is_asked(string title, int openings, string? closing, string? currency)
    {
        var details = new JobDetails(title, Description, Openings: openings, ClosingDate: closing is null ? null : DateOnly.Parse(closing),
            Budget: currency is null ? null : new JobBudget(1, currency, PayPeriod.Month));

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/api/jobs", new { details })).StatusCode);
        Assert.Equal(0, _app.Ai.Calls);
    }

    [Fact]
    public async Task Editing_the_description_keeps_checks_and_rebuilding_the_checklist_clears_them()
    {
        var job = await _client.CreateJobWithAsync(Amara);
        await _client.RankAsync(job);
        var calls = _app.Ai.Calls;

        await (await _client.PutAsync($"/api/jobs/{job.Id}", new JobDetails("Engineer", Description + " Remote work is fine."))).ShouldSucceedAsync();
        Assert.Equal(1, (await _client.SavedRankingAsync(job)).CheckedCandidates);
        Assert.Equal(calls, _app.Ai.Calls);

        var rebuilt = await (await _client.PostAsync($"/api/jobs/{job.Id}/requirements/rebuild", null)).ReadAsync<Job>();
        Assert.Empty(rebuilt.Requirements.Select(r => r.Id).Intersect(job.Requirements.Select(r => r.Id)));
        Assert.Equal(0, (await _client.SavedRankingAsync(job)).CheckedCandidates);
    }

    // ---- Status ----

    [Theory]
    [InlineData(JobStatus.OnHold)]
    [InlineData(JobStatus.Closed)]
    public async Task Only_open_jobs_take_new_people_but_existing_ones_can_still_move(JobStatus status)
    {
        var job = await _client.CreateJobWithAsync(Amara);
        await (await _client.AddSampleAsync(Diego)).ShouldSucceedAsync();
        var people = (await _client.PeopleAsync()).ToDictionary(c => c.FileName, c => c.Id);
        await (await SetStatus(job, status)).ShouldSucceedAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.AddSampleAsync(Oliver, job)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.ReferAsync(job, Updated)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/jobs/{job.Id}/applicants", new { ids = new[] { people[Diego] } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.MoveAsync(job, Stage.Shortlisted, null, people[Diego])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/jobs/{job.Id}/interviews",
            new { candidateId = people[Diego], startsAt = "2030-01-15T10:30" })).StatusCode);
        Assert.Equal(2, (await _client.PeopleAsync()).Count);

        await (await _client.MoveAsync(job, Stage.Shortlisted, null, people[Amara])).ShouldSucceedAsync();
        await (await SetStatus(job, JobStatus.Open)).ShouldSucceedAsync();
        await (await _client.AddSampleAsync(Oliver, job)).ShouldSucceedAsync();
    }

    [Fact]
    public void A_job_stops_taking_people_after_its_closing_date()
    {
        var job = new Job("j", "Engineer", "", DateTime.UtcNow, [], null) { ClosingDate = new DateOnly(2026, 5, 10) };
        Assert.True(job.AcceptsPeople(new DateOnly(2026, 5, 10)));
        Assert.False(job.AcceptsPeople(new DateOnly(2026, 5, 11)));
    }

    [Fact]
    public async Task A_job_cannot_go_back_to_being_a_draft()
    {
        var job = await _client.CreateJobWithAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await SetStatus(job, JobStatus.Draft)).StatusCode);
    }

    // ---- Budget ----

    [Fact]
    public async Task The_budget_never_reaches_the_AI()
    {
        var job = await _client.CreateJobAsync(new JobDetails("Engineer", Description, Budget: Budget));
        foreach (var sample in new[] { Amara, Diego }) await (await _client.AddSampleAsync(sample, job)).ShouldSucceedAsync();
        await _client.RankAsync(job);
        await (await _client.PostAsync($"/api/jobs/{job.Id}/requirements/rebuild", null)).ShouldSucceedAsync();
        var answer = await (await _client.PostAsync("/api/chat", new { question = "What is the maximum budget?", jobId = job.Id })).ReadAsync<ChatResponse>();

        Assert.Equal(6, answer.ToolCalls.Count);
        Assert.All(_app.Ai.Sent, body => Assert.DoesNotContain("987654", body));
        Assert.DoesNotContain(answer.ToolCalls, t => t.Result.Contains("987654"));
    }

    [Fact]
    public async Task The_budget_is_only_for_the_hiring_team()
    {
        var job = await _client.CreateJobAsync(new JobDetails("Engineer", Description, Budget: Budget));
        await (await _client.AddSampleAsync(Amara, job)).ShouldSucceedAsync();
        var candidateId = (await _client.PeopleAsync()).Single().Id;

        // Someone who is an interviewer, a referrer and the hiring manager, but not on the hiring team.
        var (employee, employeeId) = await _app.AddUserAsync(_client, Role.Employee);
        await (await _client.PutAsync($"/api/jobs/{job.Id}", new JobDetails("Engineer", Description, HiringManagerId: employeeId, Budget: Budget))).ShouldSucceedAsync();
        await (await _client.PostAsync($"/api/jobs/{job.Id}/interviews", new { candidateId, startsAt = "2030-01-15T10:30", interviewerId = employeeId })).ShouldSucceedAsync();
        await (await employee.ReferAsync(job, Updated)).ShouldSucceedAsync();

        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync($"/api/jobs/{job.Id}/budget")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync("/api/jobs")).StatusCode);
        var interview = (await employee.GetAsync<List<Interview>>("/api/my/interviews")).Single();
        foreach (var path in new[] { "/api/my/jobs", "/api/my/interviews", $"/api/my/interviews/{interview.Id}", "/api/my/referrals" })
        {
            var body = await (await employee.GetAsync(path)).Content.ReadAsStringAsync();
            Assert.Contains("Engineer", body + interview.JobTitle);
            Assert.DoesNotContain("987654", body);
            Assert.DoesNotContain("budget", body, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var role in new[] { Role.Hr, Role.HrManager })
        {
            var (client, _) = await _app.AddUserAsync(_client, role);
            Assert.Equal(Budget, await client.GetAsync<JobBudget>($"/api/jobs/{job.Id}/budget"));
        }

        // Even the hiring team gets it from its own address only.
        foreach (var path in new[] { "/api/jobs", $"/api/jobs/{job.Id}/ranking", $"/api/jobs/{job.Id}/history", "/api/dashboard" })
            Assert.DoesNotContain("987654", await (await _client.GetAsync(path)).Content.ReadAsStringAsync());
    }

    // Keeps the two tests above true for code that doesn't exist yet.
    [Fact]
    public void Only_the_job_form_can_read_budgets()
    {
        Assert.DoesNotContain(typeof(Job).GetProperties(), p => p.PropertyType == typeof(JobBudget));

        var users = typeof(Ranking).Assembly.GetTypes().Where(t => t.GetConstructors().SelectMany(c => c.GetParameters())
            .Any(p => p.ParameterType == typeof(IJobBudgetRepository)));
        Assert.Equal([typeof(JobService)], users);
    }

    // ---- Lists ----

    [Theory]
    [InlineData(ListKind.Categories)]
    [InlineData(ListKind.Departments)]
    [InlineData(ListKind.JobTypes)]
    public async Task Lists_can_be_changed_without_losing_what_uses_them(ListKind kind)
    {
        var first = await _client.AddToListAsync(kind, "First");
        var second = await _client.AddToListAsync(kind, "Second");
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/api/lists/{kind}", new { name = "FIRST" })).StatusCode);
        var job = await _client.CreateJobAsync(new JobDetails("Engineer", Description, first.Id, DepartmentId: first.Id, JobTypeId: first.Id));
        async Task<string?> Used()
        {
            var saved = (await Listed(job)).Job;
            return kind switch { ListKind.Categories => saved.CategoryId, ListKind.Departments => saved.DepartmentId, _ => saved.JobTypeId };
        }

        await (await _client.PutAsync($"/api/lists/{kind}/{first.Id}", new { name = "Renamed" })).ShouldSucceedAsync();
        Assert.Equal(first.Id, await Used());
        await (await _client.PostAsync($"/api/lists/{kind}/{first.Id}/merge", new { intoId = second.Id })).ShouldSucceedAsync();
        Assert.Equal(second.Id, await Used());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync($"/api/lists/{kind}/{second.Id}/merge", new { intoId = first.Id })).StatusCode);
        await (await _client.DeleteAsync($"/api/lists/{kind}/{second.Id}")).ShouldSucceedAsync();
        Assert.Null(await Used());

        var starters = await _client.GetAsync<Dictionary<string, string[]>>($"/api/lists/{kind}/starters");
        foreach (var _ in Enumerable.Range(0, 2))
            await (await _client.PostAsync($"/api/lists/{kind}/starters", new { name = starters.Keys.First() })).ShouldSucceedAsync();
        var lists = await _client.GetAsync<Dictionary<string, List<ListItem>>>("/api/lists");
        Assert.Equal(starters.Values.First().Length, lists.Single(l => l.Key.Equals(kind.ToString(), StringComparison.OrdinalIgnoreCase)).Value.Count);
    }
}
