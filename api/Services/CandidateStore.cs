using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TalentMatch.Api.Models;

namespace TalentMatch.Api.Services;

// Candidates, their resume chunks, and similarity search over those chunks.
public class CandidateStore(AppDatabase db)
{
    private const string SummaryColumns = "c.Id, c.FileName, c.UploadedAt, c.ProfileJson, c.IsScan, c.DuplicateOf";

    // Null if this exact resume was already added. contentHash identifies it.
    public async Task<CandidateSummary?> TryAddAsync(
        CandidateDetail candidate, string contentHash, List<string> chunks, List<float[]> vectors, CancellationToken ct)
    {
        await using var conn = await db.OpenAsync(ct);

        // One transaction, so a failure can't leave a candidate listed with only part of
        // their resume searchable.
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        // Read inside the transaction, so two versions uploaded together still find each other.
        var duplicateOf = DuplicateFinder.Find(
            DuplicateFinder.Person.From(candidate.Id, candidate.Profile.Name, candidate.ResumeText),
            AppDatabase.ReadPeople(conn, tx));

        await using (var cmd = AppDatabase.Command(conn, """
            INSERT INTO Candidates (Id, FileName, UploadedAt, TextHash, ResumeText, ProfileJson, IsScan, DuplicateOf)
            VALUES ($id, $file, $at, $hash, $text, $profile, $scan, $duplicateOf)
            ON CONFLICT (TextHash) DO NOTHING
            """,
            ("$id", candidate.Id), ("$file", candidate.FileName), ("$at", candidate.UploadedAt.ToString("o")),
            ("$hash", contentHash), ("$text", candidate.ResumeText), ("$scan", candidate.IsScan),
            ("$duplicateOf", (object?)duplicateOf ?? DBNull.Value),
            ("$profile", JsonSerializer.Serialize(candidate.Profile, AppDatabase.Json))))
        {
            cmd.Transaction = tx;
            if (await cmd.ExecuteNonQueryAsync(ct) == 0) return null;
        }

        for (var i = 0; i < chunks.Count; i++)
        {
            await using var cmd = AppDatabase.Command(conn,
                "INSERT INTO Chunks (CandidateId, ChunkIndex, Text, Embedding) VALUES ($id, $i, $text, $vector)",
                ("$id", candidate.Id), ("$i", i), ("$text", chunks[i]), ("$vector", VectorMath.ToBytes(vectors[i])));
            cmd.Transaction = tx;
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        return new CandidateSummary(
            candidate.Id, candidate.FileName, candidate.UploadedAt, candidate.Profile, candidate.IsScan, duplicateOf);
    }

    public Task<List<CandidateSummary>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"SELECT {SummaryColumns} FROM Candidates c ORDER BY c.UploadedAt DESC", ReadSummary, ct);

    public async Task<CandidateDetail?> GetAsync(string id, CancellationToken ct)
    {
        var rows = await db.QueryAsync(
            $"SELECT {SummaryColumns}, c.ResumeText FROM Candidates c WHERE c.Id = $id",
            r =>
            {
                var s = ReadSummary(r);
                return new CandidateDetail(s.Id, s.FileName, s.UploadedAt, s.Profile, s.IsScan, r.GetString(6));
            },
            ct, ("$id", id));
        return rows.FirstOrDefault();
    }

    public async Task<bool> ExistsWithHashAsync(string contentHash, CancellationToken ct) =>
        (await db.QueryAsync("SELECT 1 FROM Candidates WHERE TextHash = $hash", r => r.GetInt32(0), ct, ("$hash", contentHash))).Count > 0;

    public async Task<bool> DeleteAsync(string id, CancellationToken ct) =>
        await db.ExecuteAsync("DELETE FROM Candidates WHERE Id = $id", ct, ("$id", id)) > 0;

    // Applies the user's answer about a possible duplicate. False if there is no open question.
    public async Task<bool> ResolveDuplicateAsync(string id, DuplicateChoice keep, CancellationToken ct)
    {
        await using var conn = await db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        await using var find = AppDatabase.Command(conn, "SELECT DuplicateOf FROM Candidates WHERE Id = $id", ("$id", id));
        find.Transaction = tx;
        if (await find.ExecuteScalarAsync(ct) is not string olderId) return false;

        var (kept, removed) = keep == DuplicateChoice.New ? (id, olderId) : (olderId, id);
        await using var cmd = keep == DuplicateChoice.Both
            ? AppDatabase.Command(conn, "UPDATE Candidates SET DuplicateOf = NULL WHERE Id = $id", ("$id", id))
            // Stars move to the kept resume. Open questions that pointed at the removed one now
            // point at the kept one, and the kept one takes over any question the removed one had.
            : AppDatabase.Command(conn, """
                INSERT OR IGNORE INTO Shortlist (JobId, CandidateId)
                SELECT JobId, $kept FROM Shortlist WHERE CandidateId = $removed;
                UPDATE Candidates SET DuplicateOf = (SELECT DuplicateOf FROM Candidates WHERE Id = $removed)
                WHERE Id = $kept AND DuplicateOf = $removed;
                UPDATE Candidates SET DuplicateOf = $kept WHERE DuplicateOf = $removed AND Id <> $kept;
                DELETE FROM Candidates WHERE Id = $removed;
                """, ("$kept", kept), ("$removed", removed));
        cmd.Transaction = tx;
        await cmd.ExecuteNonQueryAsync(ct);

        await tx.CommitAsync(ct);
        return true;
    }

    // The best passage per person, so one long resume can't fill every result slot.
    public async Task<List<CandidateHit>> SearchAsync(float[] query, int limit, double minYears, CancellationToken ct)
    {
        var chunks = await LoadChunksAsync(ct);

        return chunks
            .Where(c => c.Candidate.Profile.YearsExperience >= minYears)
            .Select(c => new CandidateHit(
                c.Candidate.Id, c.Candidate.Profile.Name, c.Candidate.Profile.Headline,
                c.Candidate.Profile.YearsExperience, c.Text, VectorMath.CosineSimilarity(query, c.Embedding)))
            .GroupBy(h => h.CandidateId)
            .Select(g => g.MaxBy(h => h.Score)!)
            .OrderByDescending(h => h.Score)
            .Take(limit)
            .ToList();
    }

    // First-pass order for a job: how well each resume's best passage matches each requirement,
    // averaged. Cheap, so it can run over everyone to decide who gets the detailed check.
    public async Task<List<string>> OrderByRequirementFitAsync(List<float[]> requirements, CancellationToken ct)
    {
        var chunks = await LoadChunksAsync(ct);

        return chunks
            .GroupBy(c => c.Candidate.Id)
            .OrderByDescending(g => requirements.Average(r => g.Max(c => VectorMath.CosineSimilarity(r, c.Embedding))))
            .Select(g => g.Key)
            .ToList();
    }

    private Task<List<(CandidateSummary Candidate, string Text, float[] Embedding)>> LoadChunksAsync(CancellationToken ct) =>
        db.QueryAsync(
            $"SELECT {SummaryColumns}, k.Text, k.Embedding FROM Chunks k JOIN Candidates c ON c.Id = k.CandidateId",
            r => (ReadSummary(r), r.GetString(6), VectorMath.FromBytes((byte[])r.GetValue(7))),
            ct);

    private static CandidateSummary ReadSummary(SqliteDataReader r) => new(
        r.GetString(0),
        r.GetString(1),
        DateTime.Parse(r.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        JsonSerializer.Deserialize<CandidateProfile>(r.GetString(3), AppDatabase.Json)!,
        r.GetBoolean(4),
        r.IsDBNull(5) ? null : r.GetString(5));
}
