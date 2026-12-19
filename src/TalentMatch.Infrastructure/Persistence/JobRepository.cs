using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

// Jobs, the saved checks of each resume against them, and who is in each job's process.
public class JobRepository(AppDatabase db) : IJobRepository
{
    private const string Columns = """
        Id, Title, Description, CreatedAt, RequirementsJson, CategoryId, Seniority, DepartmentId, Location, WorkMode,
        JobTypeId, Hours, Openings, ClosingDate, HiringManagerId, Status, RankedGroups
        """;

    private const string Select = $"SELECT {Columns}, (SELECT group_concat(CategoryId) FROM JobLibraryCategories WHERE JobId = Jobs.Id) FROM Jobs";

    // Anything that no longer exists is stored as none.
    private const string CategoryValue = "(SELECT Id FROM Categories WHERE Id = $category)";
    private const string DepartmentValue = "(SELECT Id FROM Departments WHERE Id = $department)";
    private const string JobTypeValue = "(SELECT Id FROM JobTypes WHERE Id = $jobType)";
    private const string ManagerValue = "(SELECT Id FROM Users WHERE Id = $manager)";

    public Task AddAsync(Job job, CancellationToken ct) => db.ExecuteAsync($"""
        INSERT INTO Jobs ({Columns})
        VALUES ($id, $title, $desc, $at, $reqs, {CategoryValue}, $seniority, {DepartmentValue}, $location, $workMode,
            {JobTypeValue}, $hours, $openings, $closing, {ManagerValue}, $status, $groups)
        """, ct,
        [.. Details(job), ("$at", job.CreatedAt.ToString("o")), ("$reqs", Json(job.Requirements)),
            ("$status", job.Status.ToString()), ("$groups", string.Join(',', job.RankedGroups))]);

    public Task UpdateDetailsAsync(Job job, CancellationToken ct) => db.ExecuteAsync($"""
        UPDATE Jobs SET Title = $title, Description = $desc, CategoryId = {CategoryValue}, Seniority = $seniority,
            DepartmentId = {DepartmentValue}, Location = $location, WorkMode = $workMode, JobTypeId = {JobTypeValue}, Hours = $hours,
            Openings = $openings, ClosingDate = $closing, HiringManagerId = {ManagerValue}
        WHERE Id = $id
        """, ct, Details(job));

    public Task<List<Job>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"{Select} ORDER BY CreatedAt DESC", ReadJob, ct);

    public async Task<Job?> GetAsync(string id, CancellationToken ct) =>
        (await db.QueryAsync($"{Select} WHERE Id = $id", ReadJob, ct, ("$id", id))).FirstOrDefault();

    public async Task<bool> DeleteAsync(string id, CancellationToken ct) =>
        await db.ExecuteAsync("DELETE FROM Jobs WHERE Id = $id", ct, ("$id", id)) > 0;

    public Task SetStatusAsync(string id, JobStatus status, CancellationToken ct) =>
        db.ExecuteAsync("UPDATE Jobs SET Status = $status WHERE Id = $id", ct, ("$id", id), ("$status", status.ToString()));

    public Task SetRankedGroupsAsync(
        string id, IReadOnlyList<CandidateGroup> groups, IReadOnlyCollection<string>? libraryCategoryIds, CancellationToken ct) =>
        InTransactionAsync(async (_, _, run) =>
        {
            await run("UPDATE Jobs SET RankedGroups = $groups WHERE Id = $id", [("$id", id), ("$groups", string.Join(',', groups))]);
            if (libraryCategoryIds is null) return;

            await run("DELETE FROM JobLibraryCategories WHERE JobId = $id", [("$id", id)]);
            await run("""
                INSERT INTO JobLibraryCategories (JobId, CategoryId) SELECT j.Id, c.Id FROM Jobs j, Categories c
                WHERE j.Id = $id AND c.Id IN (SELECT value FROM json_each($categories))
                """, [("$id", id), ("$categories", AppDatabase.IdList(libraryCategoryIds))]);
        }, ct);

    public Task UpdateRequirementsAsync(string id, List<Requirement> requirements, CancellationToken ct) =>
        db.ExecuteAsync("UPDATE Jobs SET RequirementsJson = $reqs WHERE Id = $id", ct, ("$id", id), ("$reqs", Json(requirements)));

    public Task ReplaceRequirementsAsync(string id, List<Requirement> requirements, CancellationToken ct) => InTransactionAsync(async (_, _, run) =>
    {
        await run("UPDATE Jobs SET RequirementsJson = $reqs WHERE Id = $id", [("$id", id), ("$reqs", Json(requirements))]);
        await run("DELETE FROM Evaluations WHERE JobId = $id", [("$id", id)]);
    }, ct);

    public Task AddEventAsync(string id, string userId, string text, CancellationToken ct) => db.ExecuteAsync(
        "INSERT INTO JobEvents (JobId, UserId, At, Text) SELECT Id, $user, $at, $text FROM Jobs WHERE Id = $id", ct,
        ("$id", id), ("$user", userId), ("$at", DateTime.UtcNow.ToString("o")), ("$text", text));

    public Task<List<JobEvent>> ListEventsAsync(string id, CancellationToken ct) => db.QueryAsync(
        "SELECT e.At, e.Text, u.Name FROM JobEvents e LEFT JOIN Users u ON u.Id = e.UserId WHERE e.JobId = $id ORDER BY e.Id DESC",
        r => new JobEvent(Time(r.GetString(0)), r.GetString(1), Text(r, 2)), ct, ("$id", id));

    // Also inserts nothing if the job or candidate was deleted while the check was running.
    public Task SaveEvaluationAsync(string jobId, string candidateId, List<Verdict> verdicts, CancellationToken ct) => db.ExecuteAsync("""
        INSERT OR REPLACE INTO Evaluations (JobId, CandidateId, VerdictsJson)
        SELECT j.Id, c.Id, $verdicts FROM Jobs j, Candidates c WHERE j.Id = $job AND c.Id = $candidate
            AND EXISTS (SELECT 1 FROM json_each(j.RequirementsJson) r WHERE json_extract(r.value, '$.id') IN (SELECT value FROM json_each($checked)))
        """, ct,
        ("$job", jobId), ("$candidate", candidateId), ("$verdicts", Json(verdicts)),
        ("$checked", AppDatabase.IdList(verdicts.Select(v => v.RequirementId))));

    public async Task<Dictionary<string, List<Verdict>>> GetEvaluationsAsync(string jobId, CancellationToken ct) =>
        (await db.QueryAsync("SELECT CandidateId, VerdictsJson FROM Evaluations WHERE JobId = $job",
            r => (Id: r.GetString(0), Verdicts: JsonSerializer.Deserialize<List<Verdict>>(r.GetString(1), AppJson.Options)!),
            ct, ("$job", jobId))).ToDictionary(x => x.Id, x => x.Verdicts);

    public async Task<Dictionary<string, JobApplication>> GetApplicationsAsync(string jobId, CancellationToken ct) =>
        (await db.QueryAsync("""
            SELECT a.CandidateId, a.Stage, a.RejectReason, a.Source, a.AppliedAt, u.Name
            FROM Applications a LEFT JOIN Users u ON u.Id = a.ReferredById WHERE a.JobId = $job
            """,
            r => (Id: r.GetString(0), Application: new JobApplication(
                Enum.Parse<Stage>(r.GetString(1)), Text(r, 2), Enum.Parse<ApplicationSource>(r.GetString(3)), Time(r.GetString(4)), Text(r, 5))),
            ct, ("$job", jobId))).ToDictionary(x => x.Id, x => x.Application);

    public async Task<Dictionary<string, Dictionary<Stage, int>>> CountStagesAsync(CancellationToken ct) =>
        (await db.QueryAsync("SELECT JobId, Stage, COUNT(*) FROM Applications GROUP BY JobId, Stage",
            r => (JobId: r.GetString(0), Stage: Enum.Parse<Stage>(r.GetString(1)), Count: r.GetInt32(2)), ct))
        .GroupBy(x => x.JobId).ToDictionary(g => g.Key, g => g.ToDictionary(x => x.Stage, x => x.Count));

    public async Task<int> AddApplicantsAsync(
        string jobId, IEnumerable<string> candidateIds, ApplicationSource source, string userId, CancellationToken ct)
    {
        var added = 0;
        await InTransactionAsync(async (conn, tx, _) =>
        {
            foreach (var id in candidateIds.Distinct())
                if (await ApplicationRows.AddAsync(conn, tx, jobId, id, source, userId, ct)) added++;
        }, ct);
        return added;
    }

    public async Task<int> RemoveApplicantsAsync(string jobId, IEnumerable<string> candidateIds, string userId, CancellationToken ct)
    {
        var removed = 0;
        await InTransactionAsync(async (_, _, run) =>
        {
            foreach (var id in candidateIds.Distinct())
            {
                if (await run("""
                        DELETE FROM Applications WHERE JobId = $job AND CandidateId = $candidate AND Stage = 'New'
                            AND NOT EXISTS (SELECT 1 FROM Interviews WHERE JobId = $job AND CandidateId = $candidate)
                        """, [("$job", jobId), ("$candidate", id)]) == 0) continue;
                await AddToTimelineAsync(run, jobId, id, userId, "Removed from the job");
                removed++;
            }
        }, ct);
        return removed;
    }

    public Task SetStageAsync(
        string jobId, IEnumerable<string> candidateIds, Stage stage, string? rejectReason, string userId, CancellationToken ct) =>
        InTransactionAsync(async (conn, tx, run) =>
        {
            foreach (var id in candidateIds.Distinct())
            {
                await ApplicationRows.AddAsync(conn, tx, jobId, id, ApplicationSource.Library, userId, ct);
                if (await run("""
                        UPDATE Applications SET Stage = $stage, RejectReason = $reason
                        WHERE JobId = $job AND CandidateId = $candidate AND (Stage <> $stage OR RejectReason IS NOT $reason)
                        """, [("$job", jobId), ("$candidate", id), ("$stage", stage.ToString()), ("$reason", rejectReason)]) == 0) continue;
                await AddToTimelineAsync(run, jobId, id, userId, rejectReason is null ? $"Moved to {stage}" : $"Moved to {stage}: {rejectReason}");
            }
        }, ct);

    private delegate Task<int> Runner(string sql, (string, object?)[] args);

    private static Task AddToTimelineAsync(Runner run, string jobId, string candidateId, string userId, string text) => run(
        "INSERT INTO Timeline (Id, CandidateId, JobId, UserId, At, Text) VALUES ($id, $candidate, $job, $user, $at, $text)",
        [("$id", Guid.NewGuid().ToString("N")), ("$candidate", candidateId), ("$job", jobId), ("$user", userId),
            ("$at", DateTime.UtcNow.ToString("o")), ("$text", text)]);

    private async Task InTransactionAsync(Func<SqliteConnection, SqliteTransaction, Runner, Task> work, CancellationToken ct)
    {
        await using var conn = await db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);
        await work(conn, tx, async (sql, args) =>
        {
            await using var cmd = AppDatabase.Command(conn, sql, args);
            cmd.Transaction = tx;
            return await cmd.ExecuteNonQueryAsync(ct);
        });
        await tx.CommitAsync(ct);
    }

    private static (string, object?)[] Details(Job j) =>
    [
        ("$id", j.Id), ("$title", j.Title), ("$desc", j.Description), ("$category", j.CategoryId), ("$seniority", j.Seniority?.ToString()),
        ("$department", j.DepartmentId), ("$location", j.Location), ("$workMode", j.WorkMode.ToString()),
        ("$jobType", j.JobTypeId), ("$hours", j.Hours), ("$openings", j.Openings),
        ("$closing", j.ClosingDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("$manager", j.HiringManagerId),
    ];

    private static Job ReadJob(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetString(2), Time(r.GetString(3)),
        JsonSerializer.Deserialize<List<Requirement>>(r.GetString(4), AppJson.Options)!, Text(r, 5))
    {
        Seniority = Text(r, 6) is { } seniority ? Enum.Parse<Seniority>(seniority) : null,
        DepartmentId = Text(r, 7),
        Location = Text(r, 8),
        WorkMode = Enum.Parse<WorkMode>(r.GetString(9)),
        JobTypeId = Text(r, 10),
        Hours = Text(r, 11),
        Openings = r.GetInt32(12),
        ClosingDate = Text(r, 13) is { } closing ? DateOnly.ParseExact(closing, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
        HiringManagerId = Text(r, 14),
        Status = Enum.Parse<JobStatus>(r.GetString(15)),
        RankedGroups = r.GetString(16).Split(',').Select(Enum.Parse<CandidateGroup>).ToList(),
        LibraryCategoryIds = Text(r, 17)?.Split(',') ?? [],
    };

    private static string Json<T>(T value) => JsonSerializer.Serialize(value, AppJson.Options);
    private static DateTime Time(string s) => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    private static string? Text(SqliteDataReader r, int column) => r.IsDBNull(column) ? null : r.GetString(column);
}
