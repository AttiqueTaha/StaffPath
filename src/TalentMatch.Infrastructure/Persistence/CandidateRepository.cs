using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

public class CandidateRepository(AppDatabase db) : ICandidateRepository
{
    private const string Columns =
        "c.Id, c.FileName, c.UploadedAt, c.ProfileJson, c.IsScan, c.DuplicateOf, c.Email, c.CategoryId, c.IsActive, (SELECT Name FROM Users WHERE Id = c.ReferredById)";

    public Task<List<Candidate>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"SELECT {Columns} FROM Candidates c ORDER BY c.UploadedAt DESC", Read, ct);

    public async Task<CandidateDetail?> GetAsync(string id, CancellationToken ct) =>
        (await db.QueryAsync($"SELECT {Columns}, c.ResumeText FROM Candidates c WHERE c.Id = $id",
            r => new CandidateDetail(Read(r), r.GetString(10)), ct, ("$id", id))).FirstOrDefault();

    public async Task<bool> ExistsWithHashAsync(string contentHash, CancellationToken ct) =>
        (await db.QueryAsync("SELECT 1 FROM Candidates WHERE TextHash = $hash", r => r.GetInt32(0), ct, ("$hash", contentHash))).Count > 0;

    public async Task<Candidate?> TryAddAsync(
        CandidateDetail detail, string contentHash, List<string> chunks, List<float[]> vectors, string? referrerId, CancellationToken ct)
    {
        await using var conn = await db.OpenAsync(ct);

        // One transaction, so a failure can't leave a candidate listed with only part of their
        // resume searchable, and two versions uploaded together still find each other.
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        var added = detail.Candidate;
        added = added with
        {
            DuplicateOf = DuplicateFinder.Find(
                DuplicateFinder.Person.From(added.Id, added.Profile.Name, added.Email), AppDatabase.ReadPeople(conn, tx)),
        };

        // A category deleted during the upload is stored as none.
        await using (var cmd = AppDatabase.Command(conn, """
            INSERT INTO Candidates
                (Id, FileName, UploadedAt, TextHash, ResumeText, ProfileJson, IsScan, DuplicateOf, Email, CategoryId, IsActive, ReferredById)
            VALUES ($id, $file, $at, $hash, $text, $profile, $scan, $duplicateOf, $email, (SELECT Id FROM Categories WHERE Id = $category), $active, $referrer)
            ON CONFLICT (TextHash) DO NOTHING
            """,
            ("$id", added.Id), ("$file", added.FileName), ("$at", added.UploadedAt.ToString("o")), ("$hash", contentHash),
            ("$text", detail.ResumeText), ("$profile", JsonSerializer.Serialize(added.Profile, AppJson.Options)),
            ("$scan", added.IsScan), ("$duplicateOf", added.DuplicateOf), ("$email", added.Email),
            ("$category", added.CategoryId), ("$active", added.IsActive), ("$referrer", referrerId)))
        {
            cmd.Transaction = tx;
            if (await cmd.ExecuteNonQueryAsync(ct) == 0) return null;
        }

        for (var i = 0; i < chunks.Count; i++)
        {
            await using var cmd = AppDatabase.Command(conn,
                "INSERT INTO Chunks (CandidateId, ChunkIndex, Text, Embedding) VALUES ($id, $i, $text, $vector)",
                ("$id", added.Id), ("$i", i), ("$text", chunks[i]), ("$vector", VectorMath.ToBytes(vectors[i])));
            cmd.Transaction = tx;
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        return added;
    }

    public Task DeleteAsync(IEnumerable<string> ids, CancellationToken ct) => db.ExecuteAsync(
        "DELETE FROM Candidates WHERE Id IN (SELECT value FROM json_each($ids))", ct, ("$ids", AppDatabase.IdList(ids)));

    public Task SetCategoryAsync(IEnumerable<string> ids, string? categoryId, CancellationToken ct) => db.ExecuteAsync("""
        UPDATE Candidates SET CategoryId = (SELECT Id FROM Categories WHERE Id = $category)
        WHERE Id IN (SELECT value FROM json_each($ids))
        """, ct, ("$ids", AppDatabase.IdList(ids)), ("$category", categoryId));

    public Task SetActiveAsync(IEnumerable<string> ids, bool active, CancellationToken ct) => db.ExecuteAsync(
        "UPDATE Candidates SET IsActive = $active WHERE Id IN (SELECT value FROM json_each($ids))", ct,
        ("$ids", AppDatabase.IdList(ids)), ("$active", active));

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
            // Everything people recorded moves to the kept resume; a stage it already has wins.
            // Open questions that pointed at the removed one now point at the kept one, and the
            // kept one takes over any question the removed one had.
            : AppDatabase.Command(conn, """
                INSERT OR IGNORE INTO Applications (JobId, CandidateId, Stage, RejectReason)
                SELECT JobId, $kept, Stage, RejectReason FROM Applications WHERE CandidateId = $removed;
                UPDATE Timeline SET CandidateId = $kept WHERE CandidateId = $removed;
                UPDATE Interviews SET CandidateId = $kept WHERE CandidateId = $removed;
                UPDATE Candidates SET ReferredById = COALESCE(ReferredById, (SELECT ReferredById FROM Candidates WHERE Id = $removed)) WHERE Id = $kept;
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

    public async Task<List<CandidateHit>> SearchAsync(float[] query, int limit, double minYears, CancellationToken ct) =>
        (await LoadChunksAsync(ct))
            .Where(c => c.Candidate.IsActive && c.Candidate.Profile.YearsExperience >= minYears)
            .Select(c => new CandidateHit(
                c.Candidate.Id, c.Candidate.Profile.Name, c.Candidate.Profile.Headline,
                c.Candidate.Profile.YearsExperience, c.Text, VectorMath.CosineSimilarity(query, c.Embedding)))
            .GroupBy(h => h.CandidateId)
            .Select(g => g.MaxBy(h => h.Score)!)
            .OrderByDescending(h => h.Score)
            .Take(limit)
            .ToList();

    public async Task<List<string>> OrderByRequirementFitAsync(List<float[]> requirements, CancellationToken ct) =>
        (await LoadChunksAsync(ct))
            .GroupBy(c => c.Candidate.Id)
            .OrderByDescending(g => requirements.Average(r => g.Max(c => VectorMath.CosineSimilarity(r, c.Embedding))))
            .Select(g => g.Key)
            .ToList();

    private Task<List<(Candidate Candidate, string Text, float[] Embedding)>> LoadChunksAsync(CancellationToken ct) =>
        db.QueryAsync(
            $"SELECT {Columns}, k.Text, k.Embedding FROM Chunks k JOIN Candidates c ON c.Id = k.CandidateId",
            r => (Read(r), r.GetString(10), VectorMath.FromBytes((byte[])r.GetValue(11))),
            ct);

    private static Candidate Read(SqliteDataReader r) => new(
        r.GetString(0),
        r.GetString(1),
        DateTime.Parse(r.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        JsonSerializer.Deserialize<CandidateProfile>(r.GetString(3), AppJson.Options)!,
        r.GetBoolean(4),
        r.IsDBNull(5) ? null : r.GetString(5),
        r.IsDBNull(6) ? null : r.GetString(6),
        r.IsDBNull(7) ? null : r.GetString(7),
        r.GetBoolean(8),
        r.IsDBNull(9) ? null : r.GetString(9));
}
