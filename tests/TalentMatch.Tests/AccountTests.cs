using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application.Accounts;
using TalentMatch.Application.Hiring;
using static TalentMatch.Tests.TestApp;

namespace TalentMatch.Tests;

public sealed class AccountTests : IAsyncLifetime
{
    private readonly TestApp _app = new();
    private HttpClient _admin = null!;

    public async Task InitializeAsync() => _admin = await _app.SetupAdminAsync();

    public Task DisposeAsync()
    {
        _app.Dispose();
        return Task.CompletedTask;
    }

    private static async Task<HttpStatusCode> Status(Task<HttpResponseMessage> request) => (await request).StatusCode;

    private Task<HttpResponseMessage> Login(HttpClient client, string email, string password) =>
        client.PostAsync("/api/auth/login", new { email, password });

    [Fact]
    public async Task Setup_works_once()
    {
        var again = await _app.Anonymous().PostAsync("/api/auth/setup",
            new { code = SetupCodeOf(_app.Factory), name = "Eve", email = "eve@example.com", password = Password });
        Assert.Contains("already set up", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Setup_needs_the_code_from_the_API_window()
    {
        using var fresh = new TestApp();
        var client = fresh.Anonymous();
        Task<HttpResponseMessage> Setup(string code) =>
            client.PostAsync("/api/auth/setup", new { code, name = "Ada", email = "ada@example.com", password = Password });

        Assert.Equal(HttpStatusCode.BadRequest, await Status(Setup("")));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(Setup("AAAA-AAAA")));
        await (await Setup(SetupCodeOf(fresh.Factory).Replace("-", " ").ToLowerInvariant())).ShouldSucceedAsync();
    }

    [Fact]
    public async Task Someone_with_several_roles_can_do_what_any_of_them_allows()
    {
        var (both, id) = await _app.AddUserAsync(_admin, Role.Employee, Role.Hr);
        Assert.Equal(HttpStatusCode.OK, await Status(both.GetAsync("/api/candidates")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(both.GetAsync("/api/users")));

        Assert.Equal(HttpStatusCode.BadRequest, await Status(_admin.PutAsync($"/api/users/{id}", new { name = "B", email = "b@example.com", roles = Array.Empty<Role>(), isActive = true })));
        await (await _admin.PutAsync($"/api/users/{id}", new { name = "B", email = "b@example.com", roles = new[] { Role.Employee }, isActive = true })).ShouldSucceedAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(both.GetAsync("/api/candidates")));
    }

    [Theory]
    [InlineData("/api/candidates")]
    [InlineData("/api/jobs")]
    [InlineData("/api/dashboard")]
    [InlineData("/api/users")]
    [InlineData("/api/my/interviews")]
    public async Task Nothing_is_readable_without_signing_in(string path) =>
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(_app.Anonymous().GetAsync(path)));

    // New controllers are safe by default, and the open ones are listed here on purpose.
    [Fact]
    public void Only_sign_in_endpoints_are_anonymous()
    {
        var open = typeof(Program).Assembly.GetTypes().Where(t => t.IsAssignableTo(typeof(ControllerBase)))
            .SelectMany(t => t.GetMethods()).Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                || m.DeclaringType!.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}").Order();
        Assert.Equal(["AuthController.Login", "AuthController.Logout", "AuthController.Refresh", "AuthController.Setup", "AuthController.Status"], open);
    }

    [Fact]
    public async Task A_temporary_password_must_be_changed_first()
    {
        await (await _admin.PostAsync("/api/users", new { name = "Hal", email = "hal@example.com", roles = new[] { "hr" }, password = "temporary one" })).ShouldSucceedAsync();
        var hal = _app.Anonymous();
        await SignInAsync(hal, await Login(hal, "hal@example.com", "temporary one"));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(hal.GetAsync("/api/candidates")));

        await SignInAsync(hal, await hal.PostAsync("/api/auth/password", new { currentPassword = "temporary one", newPassword = Password }));
        Assert.Equal(HttpStatusCode.OK, await Status(hal.GetAsync("/api/candidates")));
    }

    [Fact]
    public async Task Each_role_can_do_its_own_work_and_no_more()
    {
        var job = await _admin.CreateJobWithAsync(Amara);
        var id = (await _admin.GetAsync<List<Candidate>>("/api/candidates")).Single().Id;
        var (manager, _) = await _app.AddUserAsync(_admin, Role.HrManager);
        var (hr, _) = await _app.AddUserAsync(_admin, Role.Hr);
        var (employee, _) = await _app.AddUserAsync(_admin, Role.Employee);

        foreach (var path in new[] { "/api/candidates", $"/api/candidates/{id}", "/api/jobs", $"/api/jobs/{job.Id}/ranking", "/api/dashboard", "/api/lists", "/api/interviewers" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await Status(employee.GetAsync(path)));
            Assert.Equal(HttpStatusCode.OK, await Status(hr.GetAsync(path)));
        }

        Assert.Equal(HttpStatusCode.Forbidden, await Status(employee.PostAsync("/api/chat", new { question = "Who is best?" })));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(hr.PostAsync("/api/candidates/delete", new { ids = new[] { id } })));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(hr.DeleteAsync($"/api/jobs/{job.Id}")));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(hr.PostAsync("/api/lists/categories", new { name = "Rust" })));
        Assert.Equal(HttpStatusCode.Forbidden, await Status(manager.GetAsync("/api/users")));

        await (await hr.MoveAsync(job, Stage.Shortlisted, null, id)).ShouldSucceedAsync();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(hr.MoveAsync(job, Stage.Offer, null, id)));
        await (await manager.MoveAsync(job, Stage.Offer, null, id)).ShouldSucceedAsync();
        Assert.Equal(HttpStatusCode.Forbidden, await Status(hr.MoveAsync(job, Stage.Rejected, "Changed my mind", id)));
        await (await manager.PostAsync("/api/candidates/delete", new { ids = new[] { id } })).ShouldSucceedAsync();
    }

    [Fact]
    public async Task Employees_see_only_their_own_interviews()
    {
        var job = await _admin.CreateJobWithAsync(Amara);
        var candidateId = (await _admin.GetAsync<List<Candidate>>("/api/candidates")).Single().Id;
        var (employee, employeeId) = await _app.AddUserAsync(_admin, Role.Employee);
        var (other, _) = await _app.AddUserAsync(_admin, Role.Hr);
        await (await _admin.PostAsync($"/api/jobs/{job.Id}/interviews", new { candidateId, startsAt = "2030-01-15T10:30", interviewerId = employeeId })).ShouldSucceedAsync();

        var mine = (await employee.GetAsync<List<Interview>>("/api/my/interviews")).Single();
        Assert.Contains("Northgate Payments", (await employee.GetAsync<MyInterview>($"/api/my/interviews/{mine.Id}")).ResumeText);
        Assert.Empty(await other.GetAsync<List<Interview>>("/api/my/interviews"));
        Assert.Equal(HttpStatusCode.NotFound, await Status(other.GetAsync($"/api/my/interviews/{mine.Id}")));
        Assert.Equal(HttpStatusCode.NotFound, await Status(other.PutAsync($"/api/my/interviews/{mine.Id}/feedback", new { feedback = "Hi", rating = 5 })));

        Assert.Equal(HttpStatusCode.BadRequest, await Status(employee.PutAsync($"/api/my/interviews/{mine.Id}/feedback", new { feedback = "Strong", rating = 9 })));
        await (await employee.PutAsync($"/api/my/interviews/{mine.Id}/feedback", new { feedback = "Strong", rating = 4 })).ShouldSucceedAsync();
        var record = await _admin.GetAsync<HiringRecord>($"/api/candidates/{candidateId}/record");
        Assert.Equal((4, "Strong", "Test Employee"), (record.Interviews.Single().Rating, record.Interviews.Single().Feedback, record.Interviews.Single().InterviewerName));
    }

    [Fact]
    public async Task Employees_can_refer_people_and_follow_only_their_stage()
    {
        var job = await _admin.CreateJobWithAsync();
        var (employee, _) = await _app.AddUserAsync(_admin, Role.Employee);
        await (await employee.ReferAsync(job, "amara-okafor-updated.pdf")).ShouldSucceedAsync();

        var candidate = (await _admin.GetAsync<List<Candidate>>("/api/candidates")).Single();
        Assert.Equal("Test Employee", candidate.ReferredBy);
        await (await _admin.MoveAsync(job, Stage.Rejected, "Salary too high", candidate.Id)).ShouldSucceedAsync();

        var referral = (await employee.GetAsync<List<Referral>>("/api/my/referrals")).Single();
        Assert.Equal(new ReferralStage("Engineer", Stage.Rejected), referral.Stages.Single());
        Assert.DoesNotContain("Salary", await (await employee.GetAsync("/api/my/referrals")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Deactivating_someone_ends_their_session_at_once()
    {
        var (hr, id) = await _app.AddUserAsync(_admin, Role.Hr);
        await (await _admin.PutAsync($"/api/users/{id}", new { name = "Gone", email = "Hr@example.com", roles = new[] { "hr" }, isActive = false })).ShouldSucceedAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, await Status(hr.GetAsync("/api/candidates")));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(hr.PostAsync("/api/auth/refresh", null)));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Login(hr, "Hr@example.com", Password)));
    }

    [Fact]
    public async Task A_name_and_email_can_be_corrected()
    {
        var (hr, id) = await _app.AddUserAsync(_admin, Role.Hr);
        Task<HttpResponseMessage> Edit(string email) => _admin.PutAsync($"/api/users/{id}", new { name = "Hana Right", email, roles = new[] { "hr" }, isActive = true });

        Assert.Equal(HttpStatusCode.BadRequest, await Status(Edit("ADMIN@example.com")));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(Edit("not an email")));
        await (await Edit("hana@example.com")).ShouldSucceedAsync();

        // They stay signed in, and use the new email next time.
        Assert.Equal(HttpStatusCode.OK, await Status(hr.GetAsync("/api/candidates")));
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(Login(_app.Anonymous(), "Hr@example.com", Password)));
        Assert.Equal("Hana Right", (await (await Login(_app.Anonymous(), "hana@example.com", Password)).ReadAsync<Session>()).User.Name);
    }

    [Fact]
    public async Task Only_accounts_without_a_history_can_be_deleted()
    {
        await _admin.CreateJobWithAsync(Amara);
        var candidateId = (await _admin.PeopleAsync()).Single().Id;
        var (unused, unusedId) = await _app.AddUserAsync(_admin, Role.Employee);
        var (busy, busyId) = await _app.AddUserAsync(_admin, Role.Hr);
        await (await busy.PostAsync($"/api/candidates/{candidateId}/notes", new { text = "Great call" })).ShouldSucceedAsync();

        Assert.Equal(HttpStatusCode.Forbidden, await Status(busy.DeleteAsync($"/api/users/{unusedId}")));
        await (await _admin.DeleteAsync($"/api/users/{unusedId}")).ShouldSucceedAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(unused.GetAsync("/api/my/interviews")));
        Assert.Equal(HttpStatusCode.NotFound, await Status(_admin.DeleteAsync($"/api/users/{unusedId}")));

        Assert.Equal(HttpStatusCode.BadRequest, await Status(_admin.DeleteAsync($"/api/users/{busyId}")));
        Assert.Equal(HttpStatusCode.OK, await Status(busy.GetAsync("/api/candidates")));
        var record = await _admin.GetAsync<HiringRecord>($"/api/candidates/{candidateId}/record");
        Assert.Equal("Test Hr", record.Timeline.Single(t => t.IsNote).AuthorName);

        var me = (await (await Login(_app.Anonymous(), "admin@example.com", Password)).ReadAsync<Session>()).User;
        Assert.Equal(HttpStatusCode.BadRequest, await Status(_admin.DeleteAsync($"/api/users/{me.Id}")));
    }

    [Fact]
    public async Task The_last_admin_cannot_be_removed()
    {
        var me = (await (await Login(_app.Anonymous(), "admin@example.com", Password)).ReadAsync<Session>()).User;
        Assert.Equal(HttpStatusCode.BadRequest, await Status(_admin.PutAsync($"/api/users/{me.Id}", new { name = me.Name, email = me.Email, roles = new[] { "hr" }, isActive = true })));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(_admin.PutAsync($"/api/users/{me.Id}", new { name = me.Name, email = me.Email, roles = new[] { "admin" }, isActive = false })));
    }

    [Fact]
    public async Task Refreshing_gives_a_new_session_until_sign_out()
    {
        // The test client keeps the refresh cookie, like a browser.
        await (await _admin.PostAsync("/api/auth/refresh", null)).ShouldSucceedAsync();
        await (await _admin.PostAsync("/api/auth/refresh", null)).ShouldSucceedAsync();
        await (await _admin.PostAsync("/api/auth/logout", null)).ShouldSucceedAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, await Status(_admin.PostAsync("/api/auth/refresh", null)));
    }

    [Fact]
    public async Task The_refresh_cookie_is_hidden_from_scripts_and_other_sites()
    {
        var cookie = (await Login(_app.Anonymous(), "admin@example.com", Password)).Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);
    }

    [Fact]
    public async Task Password_guessing_is_slowed_down()
    {
        var client = _app.Anonymous();
        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 12; i++) answers.Add(await Status(Login(client, "admin@example.com", $"wrong guess {i}")));

        Assert.Equal(HttpStatusCode.Unauthorized, answers[0]);
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[^1]);
    }

    [Fact]
    public async Task Demo_data_exists_only_in_development()
    {
        Assert.Equal(HttpStatusCode.NotFound, await Status(_admin.PostAsync("/api/users/demo", null)));
        Assert.Equal(HttpStatusCode.NotFound, await Status(_admin.PostAsync("/api/users/demo/referrals", null)));
    }

    [Fact]
    public async Task A_missing_key_explains_how_to_set_one()
    {
        await using var app = _app.Create(apiKey: "");
        var client = app.CreateClient();
        await SignInAsync(client, await Login(client, "admin@example.com", Password));
        var response = await client.GetAsync("/api/candidates");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("Chat:ApiKey", await response.Content.ReadAsStringAsync());
    }
}
