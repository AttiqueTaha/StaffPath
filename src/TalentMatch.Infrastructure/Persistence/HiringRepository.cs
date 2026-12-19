using TalentMatch.Application.Hiring;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

// What people did, as opposed to what the AI worked out: notes, interviews, and the numbers
// that summarise them.
public class HiringRepository(AppDatabase db) : IHiringRepository
{
    private const string InterviewQuery = """
        SELECT i.Id, i.JobId, j.Title, i.CandidateId, json_extract(c.ProfileJson, '$.name'), i.StartsAt, i.InterviewerId, u.Name, i.Feedback, i.Rating
        FROM Interviews i JOIN Jobs j ON j.Id = i.JobId JOIN Candidates c ON c.Id = i.CandidateId
            LEFT JOIN Users u ON u.Id = i.InterviewerId
        """;

    public async Task<HiringRecord> GetRecordAsync(string candidateId, CancellationToken ct) => new(
        await db.QueryAsync($"{InterviewQuery} WHERE i.CandidateId = $id ORDER BY i.StartsAt DESC", ReadInterview, ct, ("$id", candidateId)),
        await db.QueryAsync("""
            SELECT t.Id, t.At, t.JobId IS NULL, t.Text, j.Title, t.UserId, u.Name
            FROM Timeline t LEFT JOIN Jobs j ON j.Id = t.JobId LEFT JOIN Users u ON u.Id = t.UserId
            WHERE t.CandidateId = $id ORDER BY t.At DESC
            """,
            r => new TimelineEntry(
                r.GetString(0), DateTime.Parse(r.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                r.GetBoolean(2), r.GetString(3), Text(r, 4), Text(r, 5), Text(r, 6)),
            ct, ("$id", candidateId)));

    public async Task<bool> AddNoteAsync(string candidateId, string text, string userId, CancellationToken ct) => await db.ExecuteAsync(
        "INSERT INTO Timeline (Id, CandidateId, UserId, At, Text) SELECT $id, Id, $user, $at, $text FROM Candidates WHERE Id = $candidate", ct,
        ("$id", Guid.NewGuid().ToString("N")), ("$candidate", candidateId), ("$user", userId), ("$at", DateTime.UtcNow.ToString("o")), ("$text", text)) > 0;

    public async Task<bool> DeleteNoteAsync(string id, string? authorId, CancellationToken ct) => await db.ExecuteAsync(
        "DELETE FROM Timeline WHERE Id = $id AND JobId IS NULL AND ($author IS NULL OR UserId = $author)", ct,
        ("$id", id), ("$author", authorId)) > 0;

    public Task<List<Interview>> ListInterviewsAsync(string jobId, CancellationToken ct) =>
        db.QueryAsync($"{InterviewQuery} WHERE i.JobId = $job ORDER BY i.StartsAt", ReadInterview, ct, ("$job", jobId));

    public Task<List<Interview>> ListAssignedInterviewsAsync(string userId, CancellationToken ct) =>
        db.QueryAsync($"{InterviewQuery} WHERE i.InterviewerId = $user ORDER BY i.StartsAt DESC", ReadInterview, ct, ("$user", userId));

    public async Task<List<Referral>> ListReferralsAsync(string userId, CancellationToken ct)
    {
        // Every job of someone they brought to the company, or only the job they referred someone
        // already known for.
        var rows = await db.QueryAsync("""
            SELECT c.Id, json_extract(c.ProfileJson, '$.name'), c.FileName, c.UploadedAt, j.Title, a.Stage
            FROM Candidates c LEFT JOIN Applications a ON a.CandidateId = c.Id AND $user IN (c.ReferredById, a.ReferredById)
                LEFT JOIN Jobs j ON j.Id = a.JobId
            WHERE $user IN (c.ReferredById, a.ReferredById) ORDER BY c.UploadedAt DESC
            """,
            r => (Id: r.GetString(0), Name: r.GetString(1), File: r.GetString(2),
                At: DateTime.Parse(r.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind), Job: Text(r, 4), Stage: Text(r, 5)),
            ct, ("$user", userId));

        return rows.GroupBy(r => r.Id).Select(g => new Referral(g.First().Name, g.First().File, g.First().At,
            g.Where(r => r.Job is not null).Select(r => new ReferralStage(r.Job!, Enum.Parse<Stage>(r.Stage!))).ToList())).ToList();
    }

    public async Task<bool> AddInterviewAsync(string jobId, InterviewDetails details, CancellationToken ct) => await db.ExecuteAsync("""
        INSERT INTO Interviews (Id, JobId, CandidateId, StartsAt, InterviewerId, Feedback, Rating)
        SELECT $id, j.Id, c.Id, $at, (SELECT Id FROM Users WHERE Id = $interviewer), $feedback, $rating FROM Jobs j, Candidates c WHERE j.Id = $job AND c.Id = $candidate
        """, ct, [("$id", Guid.NewGuid().ToString("N")), ("$job", jobId), .. Values(details)]) > 0;

    public async Task<bool> UpdateInterviewAsync(string id, InterviewDetails details, CancellationToken ct) => await db.ExecuteAsync("""
        UPDATE Interviews SET StartsAt = $at, InterviewerId = (SELECT Id FROM Users WHERE Id = $interviewer), Feedback = $feedback, Rating = $rating
        WHERE Id = $id AND CandidateId = $candidate
        """, ct, [("$id", id), .. Values(details)]) > 0;

    public async Task<bool> DeleteInterviewAsync(string id, CancellationToken ct) =>
        await db.ExecuteAsync("DELETE FROM Interviews WHERE Id = $id", ct, ("$id", id)) > 0;

    public async Task<Dashboard> GetDashboardAsync(DateTime now, CancellationToken ct)
    {
        var jobs = await db.QueryAsync("SELECT Id, Title, Status FROM Jobs WHERE Status <> 'Closed' ORDER BY CreatedAt DESC",
            r => (Id: r.GetString(0), Title: r.GetString(1), Status: Enum.Parse<JobStatus>(r.GetString(2))), ct);
        var counts = await db.QueryAsync("SELECT JobId, Stage, COUNT(*) FROM Applications GROUP BY JobId, Stage",
            r => (JobId: r.GetString(0), Stage: Enum.Parse<Stage>(r.GetString(1)), Count: r.GetInt32(2)), ct);

        return new Dashboard(
            jobs.Select(j => new JobProgress(j.Id, j.Title, j.Status,
                counts.Where(c => c.JobId == j.Id).ToDictionary(c => c.Stage, c => c.Count))).ToList(),
            await db.QueryAsync($"{InterviewQuery} WHERE i.StartsAt >= $now ORDER BY i.StartsAt LIMIT 10", ReadInterview, ct, ("$now", Stored(now))),
            await db.QueryAsync($"{InterviewQuery} WHERE i.StartsAt < $now AND i.Feedback = '' AND i.Rating IS NULL ORDER BY i.StartsAt DESC LIMIT 10",
                ReadInterview, ct, ("$now", Stored(now))),
            await db.QueryAsync("""
                SELECT c.Id, json_extract(c.ProfileJson, '$.name'), u.Name, c.UploadedAt FROM Candidates c JOIN Users u ON u.Id = c.ReferredById
                WHERE c.IsActive = 1 AND NOT EXISTS (SELECT 1 FROM Applications a WHERE a.CandidateId = c.Id) ORDER BY c.UploadedAt
                """,
                r => new WaitingReferral(r.GetString(0), r.GetString(1), r.GetString(2),
                    DateTime.Parse(r.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)), ct));
    }

    private static (string, object?)[] Values(InterviewDetails r) =>
    [
        ("$candidate", r.CandidateId), ("$at", Stored(r.StartsAt)), ("$interviewer", r.InterviewerId),
        ("$feedback", r.Feedback), ("$rating", r.Rating),
    ];

    // Sorts correctly as text, which the queries above rely on.
    private static string Stored(DateTime t) => t.ToString("s", CultureInfo.InvariantCulture);

    private static Interview ReadInterview(SqliteDataReader r) => new(
        r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
        DateTime.ParseExact(r.GetString(5), "s", CultureInfo.InvariantCulture),
        Text(r, 6), Text(r, 7), r.GetString(8), r.IsDBNull(9) ? null : r.GetInt32(9));

    private static string? Text(SqliteDataReader r, int column) => r.IsDBNull(column) ? null : r.GetString(column);
}
