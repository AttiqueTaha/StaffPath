using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TalentMatch.Application.Jobs;

namespace TalentMatch.Infrastructure.Persistence;

public class CandidateRepository(AppDatabase db) : ICandidateRepository
{
    // The referrer is whoever first sent their resume. For someone who was already in the library, it is
    // whoever referred them for a job first.
    private const string Columns = """
        c.Id, c.FileName, c.UploadedAt, c.ProfileJson, c.IsScan, c.DuplicateOf, c.Email, c.CategoryId, c.IsActive,
        (SELECT Name FROM Users WHERE Id = COALESCE(c.ReferredById,
            (SELECT a.ReferredById FROM Applications a WHERE a.CandidateId = c.Id AND a.ReferredById IS NOT NULL ORDER BY a.AppliedAt LIMIT 1))),
        c.Seniority
        """;

    public Task<List<Candidate>> ListAsync(CancellationToken ct) =>
        db.QueryAsync($"SELECT {Columns} FROM Candidates c ORDER BY c.UploadedAt DESC", Read, ct);

    public async Task<CandidateDetail?> GetAsync(string id, CancellationToken ct) =>
        (await db.QueryAsync($"SELECT {Columns}, c.ResumeText FROM Candidates c WHERE c.Id = $id",
            r => new CandidateDetail(Read(r), r.GetString(11)), ct, ("$id", id))).FirstOrDefault();

    public async Task<Candidate?> FindByHashAsync(string contentHash, CancellationToken ct) =>
        (await db.QueryAsync($"SELECT {Columns} FROM Candidates c WHERE c.TextHash = $hash", Read, ct, ("$hash", contentHash))).FirstOrDefault();

    public async Task<Candidate?> TryAddAsync(
        CandidateDetail detail, string contentHash, List<string> chunks, List<float[]> vectors, NewApplication? application, CancellationToken ct)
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
                (Id, FileName, UploadedAt, TextHash, ResumeText, ProfileJson, IsScan, DuplicateOf, Email, CategoryId, IsActive, ReferredById, Seniority)
            VALUES ($id, $file, $at, $hash, $text, $profile, $scan, $duplicateOf, $email, (SELECT Id FROM Categories WHERE Id = $category), $active, $referrer, $seniority)
            ON CONFLICT (TextHash) DO NOTHING
            """,
            ("$id", added.Id), ("$file", added.FileName), ("$at", added.UploadedAt.ToString("o")), ("$hash", contentHash),
            ("$text", detail.ResumeText), ("$profile", JsonSerializer.Serialize(added.Profile, AppJson.Options)),
            ("$scan", added.IsScan), ("$duplicateOf", added.DuplicateOf), ("$email", added.Email),
            ("$category", added.CategoryId), ("$active", added.IsActive), 
            ("$referrer", application?.Source == ApplicationSource.Referred ? application.UserId : null), ("$seniority", added.Seniority?.ToString())))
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

        if (application is not null)
            await ApplicationRows.AddAsync(conn, tx, application.Job.Id, added.Id, application.Source, application.UserId, ct);

        await tx.CommitAsync(ct);
        return added;
    }

    public Task DeleteAsync(IEnumerable<string> ids, CancellationToken ct) => db.ExecuteAsync(
        "DELETE FROM Candidates WHERE Id IN (SELECT value FROM json_each($ids))", ct, ("$ids", AppDatabase.IdList(ids)));

    public Task SetCategoryAsync(IEnumerable<string> ids, string? categoryId, CancellationToken ct) => db.ExecuteAsync("""
        UPDATE Candidates SET CategoryId = (SELECT Id FROM Categories WHERE Id = $category)
        WHERE Id IN (SELECT value FROM json_each($ids))
        """, ct, ("$ids", AppDatabase.IdList(ids)), ("$category", categoryId));

    public Task SetSeniorityAsync(IEnumerable<string> ids, Seniority? seniority, CancellationToken ct) => db.ExecuteAsync(
        "UPDATE Candidates SET Seniority = $seniority WHERE Id IN (SELECT value FROM json_each($ids))", ct,
        ("$ids", AppDatabase.IdList(ids)), ("$seniority", seniority?.ToString()));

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
            // Everything people recorded moves to the kept resume. If both are in the same job, a stage
            // someone chose beats New, and the earlier application says how they came to it.
            // Open questions that pointed at the removed one now point at the kept one, and the
            // kept one takes over any question the removed one had.
            : AppDatabase.Command(conn, """
                INSERT INTO Applications (JobId, CandidateId, Stage, RejectReason, Source, AppliedAt, ReferredById)
                SELECT JobId, $kept, Stage, RejectReason, Source, AppliedAt, ReferredById FROM Applications WHERE CandidateId = $removed
                ON CONFLICT (JobId, CandidateId) DO UPDATE SET
                    Stage = CASE WHEN Stage = 'New' THEN excluded.Stage ELSE Stage END,
                    RejectReason = CASE WHEN Stage = 'New' THEN excluded.RejectReason ELSE RejectReason END,
                    Source = CASE WHEN excluded.AppliedAt < AppliedAt THEN excluded.Source ELSE Source END,
                    ReferredById = CASE WHEN excluded.AppliedAt < AppliedAt THEN excluded.ReferredById ELSE ReferredById END,
                    AppliedAt = min(AppliedAt, excluded.AppliedAt);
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
            r => (Read(r), r.GetString(11), VectorMath.FromBytes((byte[])r.GetValue(12))),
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
        r.IsDBNull(9) ? null : r.GetString(9),
        r.IsDBNull(10) ? null : Enum.Parse<Seniority>(r.GetString(10)));
}
