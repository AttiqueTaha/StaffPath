using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

// Jobs, the saved checks of each resume against them, and each person's stage.
public class JobRepository(AppDatabase db) : IJobRepository
{
    private const string Columns = "Id, Title, Description, CreatedAt, RequirementsJson, CategoryId";

    // A category that no longer exists is stored as none.
    public Task AddAsync(Job job, CancellationToken ct) => db.ExecuteAsync($"""
        INSERT INTO Jobs ({Columns})
        VALUES ($id, $title, $desc, $at, $reqs, (SELECT Id FROM Categories WHERE Id = $category))
        """, ct,
        ("$id", job.Id), ("$title", job.Title), ("$desc", job.Description), ("$at", job.CreatedAt.ToString("o")),
        ("$reqs", JsonSerializer.Serialize(job.Requirements, AppJson.Options)), ("$category", job.CategoryId));

    public Task<List<Job>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"SELECT {Columns} FROM Jobs ORDER BY CreatedAt DESC", ReadJob, ct);

    public async Task<Job?> GetAsync(string id, CancellationToken ct) =>
        (await db.QueryAsync($"SELECT {Columns} FROM Jobs WHERE Id = $id", ReadJob, ct, ("$id", id))).FirstOrDefault();

    public Task UpdateRequirementsAsync(string id, List<Requirement> requirements, CancellationToken ct) => db.ExecuteAsync(
        "UPDATE Jobs SET RequirementsJson = $reqs WHERE Id = $id", ct,
        ("$id", id), ("$reqs", JsonSerializer.Serialize(requirements, AppJson.Options)));

    public async Task<bool> SetCategoryAsync(string id, string? categoryId, CancellationToken ct) => await db.ExecuteAsync(
        "UPDATE Jobs SET CategoryId = (SELECT Id FROM Categories WHERE Id = $category) WHERE Id = $id", ct,
        ("$id", id), ("$category", categoryId)) > 0;

    public async Task<bool> DeleteAsync(string id, CancellationToken ct) =>
        await db.ExecuteAsync("DELETE FROM Jobs WHERE Id = $id", ct, ("$id", id)) > 0;

    // Inserts nothing if the job or candidate was deleted while the check was running.
    public Task SaveEvaluationAsync(string jobId, string candidateId, List<Verdict> verdicts, CancellationToken ct) => db.ExecuteAsync("""
        INSERT OR REPLACE INTO Evaluations (JobId, CandidateId, VerdictsJson)
        SELECT j.Id, c.Id, $verdicts FROM Jobs j, Candidates c WHERE j.Id = $job AND c.Id = $candidate
        """, ct,
        ("$job", jobId), ("$candidate", candidateId), ("$verdicts", JsonSerializer.Serialize(verdicts, AppJson.Options)));

    public async Task<Dictionary<string, List<Verdict>>> GetEvaluationsAsync(string jobId, CancellationToken ct) =>
        (await db.QueryAsync("SELECT CandidateId, VerdictsJson FROM Evaluations WHERE JobId = $job",
            r => (Id: r.GetString(0), Verdicts: JsonSerializer.Deserialize<List<Verdict>>(r.GetString(1), AppJson.Options)!),
            ct, ("$job", jobId))).ToDictionary(x => x.Id, x => x.Verdicts);

    // Only people past the New stage have an entry.
    public async Task<Dictionary<string, JobApplication>> GetApplicationsAsync(string jobId, CancellationToken ct) =>
        (await db.QueryAsync("SELECT CandidateId, Stage, RejectReason FROM Applications WHERE JobId = $job",
            r => (Id: r.GetString(0), Application: new JobApplication(Enum.Parse<Stage>(r.GetString(1)), r.IsDBNull(2) ? null : r.GetString(2))),
            ct, ("$job", jobId))).ToDictionary(x => x.Id, x => x.Application);

    // Moves people to a stage and records each real change in their timeline.
    public async Task SetStageAsync(
        string jobId, IEnumerable<string> candidateIds, Stage stage, string? rejectReason, string userId, CancellationToken ct)
    {
        await using var conn = await db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        foreach (var candidateId in candidateIds.Distinct())
        {
            var changed = stage == Stage.New
                ? await Run("DELETE FROM Applications WHERE JobId = $job AND CandidateId = $candidate")
                : await Run("""
                    INSERT INTO Applications (JobId, CandidateId, Stage, RejectReason)
                    SELECT j.Id, c.Id, $stage, $reason FROM Jobs j, Candidates c WHERE j.Id = $job AND c.Id = $candidate
                    ON CONFLICT (JobId, CandidateId) DO UPDATE SET Stage = excluded.Stage, RejectReason = excluded.RejectReason
                    WHERE Stage <> excluded.Stage OR RejectReason IS NOT excluded.RejectReason
                    """);
            if (changed == 0) continue;

            await Run("INSERT INTO Timeline (Id, CandidateId, JobId, UserId, At, Text) VALUES ($id, $candidate, $job, $user, $at, $text)");

            async Task<int> Run(string sql)
            {
                await using var cmd = AppDatabase.Command(conn, sql,
                    ("$job", jobId), ("$candidate", candidateId), ("$stage", stage.ToString()), ("$reason", rejectReason),
                    ("$id", Guid.NewGuid().ToString("N")), ("$user", userId), ("$at", DateTime.UtcNow.ToString("o")),
                    ("$text", rejectReason is null ? $"Moved to {stage}" : $"Moved to {stage}: {rejectReason}"));
                cmd.Transaction = tx;
                return await cmd.ExecuteNonQueryAsync(ct);
            }
        }

        await tx.CommitAsync(ct);
    }

    private static Job ReadJob(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetString(2),
        DateTime.Parse(r.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        JsonSerializer.Deserialize<List<Requirement>>(r.GetString(4), AppJson.Options)!,
        r.IsDBNull(5) ? null : r.GetString(5));
}
