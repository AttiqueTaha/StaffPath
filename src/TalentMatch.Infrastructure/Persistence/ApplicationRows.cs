using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

// Adds someone to a job's process and records it in their timeline. Shared by the two repositories
// that do this inside a larger transaction.
internal static class ApplicationRows
{
    // False if they were in it already, or the job or person no longer exists.
    public static async Task<bool> AddAsync(
        SqliteConnection conn, SqliteTransaction tx, string jobId, string candidateId, ApplicationSource source, string userId, CancellationToken ct)
    {
        var at = DateTime.UtcNow.ToString("o");
        await using var add = AppDatabase.Command(conn, """
            INSERT OR IGNORE INTO Applications (JobId, CandidateId, Stage, Source, AppliedAt, ReferredById)
            SELECT j.Id, c.Id, 'New', $source, $at, $referrer FROM Jobs j, Candidates c WHERE j.Id = $job AND c.Id = $candidate
            """,
            ("$job", jobId), ("$candidate", candidateId), ("$source", source.ToString()), ("$at", at),
            ("$referrer", source == ApplicationSource.Referred ? userId : null));
        add.Transaction = tx;
        if (await add.ExecuteNonQueryAsync(ct) == 0) return false;

        await using var record = AppDatabase.Command(conn,
            "INSERT INTO Timeline (Id, CandidateId, JobId, UserId, At, Text) VALUES ($id, $candidate, $job, $user, $at, $text)",
            ("$id", Guid.NewGuid().ToString("N")), ("$candidate", candidateId), ("$job", jobId), ("$user", userId), ("$at", at),
            ("$text", source switch
            {
                ApplicationSource.Applied => "Resume added to the job",
                ApplicationSource.Referred => "Referred for the job",
                _ => "Added from the library",
            }));
        record.Transaction = tx;
        await record.ExecuteNonQueryAsync(ct);
        return true;
    }
}
