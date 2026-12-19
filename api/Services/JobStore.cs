using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TalentMatch.Api.Models;

namespace TalentMatch.Api.Services;

// Jobs, the saved checks of each resume against them, and each job's shortlist.
public class JobStore(AppDatabase db)
{
    private const string Columns = "Id, Title, Description, CreatedAt, RequirementsJson";

    public Task AddAsync(Job job, CancellationToken ct) => db.ExecuteAsync(
        $"INSERT INTO Jobs ({Columns}) VALUES ($id, $title, $desc, $at, $reqs)", ct,
        ("$id", job.Id), ("$title", job.Title), ("$desc", job.Description),
        ("$at", job.CreatedAt.ToString("o")), ("$reqs", JsonSerializer.Serialize(job.Requirements, AppDatabase.Json)));

    public Task<List<Job>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"SELECT {Columns} FROM Jobs ORDER BY CreatedAt DESC", ReadJob, ct);

    public async Task<Job?> GetAsync(string id, CancellationToken ct) =>
        (await db.QueryAsync($"SELECT {Columns} FROM Jobs WHERE Id = $id", ReadJob, ct, ("$id", id))).FirstOrDefault();

    public Task UpdateRequirementsAsync(string id, List<Requirement> requirements, CancellationToken ct) => db.ExecuteAsync(
        "UPDATE Jobs SET RequirementsJson = $reqs WHERE Id = $id", ct,
        ("$id", id), ("$reqs", JsonSerializer.Serialize(requirements, AppDatabase.Json)));

    public async Task<bool> DeleteAsync(string id, CancellationToken ct) =>
        await db.ExecuteAsync("DELETE FROM Jobs WHERE Id = $id", ct, ("$id", id)) > 0;

    // Inserts nothing if the job or candidate was deleted while the check was running.
    public Task SaveEvaluationAsync(string jobId, string candidateId, List<Verdict> verdicts, CancellationToken ct) => db.ExecuteAsync("""
        INSERT OR REPLACE INTO Evaluations (JobId, CandidateId, VerdictsJson)
        SELECT j.Id, c.Id, $verdicts FROM Jobs j, Candidates c WHERE j.Id = $job AND c.Id = $candidate
        """, ct,
        ("$job", jobId), ("$candidate", candidateId), ("$verdicts", JsonSerializer.Serialize(verdicts, AppDatabase.Json)));

    public async Task<Dictionary<string, List<Verdict>>> GetEvaluationsAsync(string jobId, CancellationToken ct) =>
        (await db.QueryAsync("SELECT CandidateId, VerdictsJson FROM Evaluations WHERE JobId = $job",
            r => (Id: r.GetString(0), Verdicts: JsonSerializer.Deserialize<List<Verdict>>(r.GetString(1), AppDatabase.Json)!),
            ct, ("$job", jobId))).ToDictionary(x => x.Id, x => x.Verdicts);

    public async Task<HashSet<string>> GetShortlistAsync(string jobId, CancellationToken ct) =>
        [.. await db.QueryAsync("SELECT CandidateId FROM Shortlist WHERE JobId = $job", r => r.GetString(0), ct, ("$job", jobId))];

    public Task AddToShortlistAsync(string jobId, string candidateId, CancellationToken ct) => db.ExecuteAsync("""
        INSERT OR IGNORE INTO Shortlist (JobId, CandidateId)
        SELECT j.Id, c.Id FROM Jobs j, Candidates c WHERE j.Id = $job AND c.Id = $candidate
        """, ct, ("$job", jobId), ("$candidate", candidateId));

    public Task RemoveFromShortlistAsync(string jobId, string candidateId, CancellationToken ct) => db.ExecuteAsync(
        "DELETE FROM Shortlist WHERE JobId = $job AND CandidateId = $candidate", ct,
        ("$job", jobId), ("$candidate", candidateId));

    private static Job ReadJob(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetString(2),
        DateTime.Parse(r.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        JsonSerializer.Deserialize<List<Requirement>>(r.GetString(4), AppDatabase.Json)!);
}
