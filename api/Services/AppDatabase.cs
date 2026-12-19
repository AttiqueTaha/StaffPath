using System.Text.Json;
using Microsoft.Data.Sqlite;
using TalentMatch.Api.Models;

namespace TalentMatch.Api.Services;

// Owns the SQLite file: its schema and how connections are opened. The stores on top of it
// hold the queries. Foreign keys are on, so deleting a candidate or job also removes its
// chunks, evaluations and shortlist entries.
public class AppDatabase
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly string _connectionString;

    public AppDatabase(IConfiguration config)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = config["Storage:SqlitePath"] ?? "talentmatch.db",
            ForeignKeys = true,
        }.ToString();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Candidates (
                Id TEXT PRIMARY KEY,
                FileName TEXT NOT NULL,
                UploadedAt TEXT NOT NULL,
                TextHash TEXT NOT NULL UNIQUE,
                ResumeText TEXT NOT NULL,
                ProfileJson TEXT NOT NULL,
                IsScan INTEGER NOT NULL DEFAULT 0,
                DuplicateOf TEXT REFERENCES Candidates(Id) ON DELETE SET NULL
            );
            CREATE TABLE IF NOT EXISTS Chunks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
                ChunkIndex INTEGER NOT NULL,
                Text TEXT NOT NULL,
                Embedding BLOB NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_Chunks_Candidate ON Chunks(CandidateId);
            CREATE TABLE IF NOT EXISTS Jobs (
                Id TEXT PRIMARY KEY,
                Title TEXT NOT NULL,
                Description TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                RequirementsJson TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Evaluations (
                JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
                CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
                VerdictsJson TEXT NOT NULL,
                PRIMARY KEY (JobId, CandidateId)
            );
            CREATE TABLE IF NOT EXISTS Shortlist (
                JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
                CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
                PRIMARY KEY (JobId, CandidateId)
            );
            """;
        cmd.ExecuteNonQuery();

        AddDuplicateColumns(conn);
    }

    // Upgrades databases made before scans and duplicates were tracked, and looks once for
    // duplicates among the resumes already in them.
    private static void AddDuplicateColumns(SqliteConnection conn)
    {
        using var check = Command(conn, "SELECT COUNT(*) FROM pragma_table_info('Candidates') WHERE name = 'DuplicateOf'");
        if ((long)check.ExecuteScalar()! > 0) return;

        using var tx = conn.BeginTransaction();
        using var alter = Command(conn, """
            ALTER TABLE Candidates ADD COLUMN IsScan INTEGER NOT NULL DEFAULT 0;
            ALTER TABLE Candidates ADD COLUMN DuplicateOf TEXT REFERENCES Candidates(Id) ON DELETE SET NULL;
            """);
        alter.Transaction = tx;
        alter.ExecuteNonQuery();

        var newestFirst = new List<DuplicateFinder.Person>();
        foreach (var person in ReadPeople(conn, tx).Reverse())
        {
            if (DuplicateFinder.Find(person, newestFirst) is { } match)
            {
                using var update = Command(conn, "UPDATE Candidates SET DuplicateOf = $match WHERE Id = $id", ("$match", match), ("$id", person.Id));
                update.Transaction = tx;
                update.ExecuteNonQuery();
            }

            newestFirst.Insert(0, person);
        }

        tx.Commit();
    }

    // Newest first.
    public static IReadOnlyList<DuplicateFinder.Person> ReadPeople(SqliteConnection conn, SqliteTransaction tx)
    {
        using var cmd = Command(conn, "SELECT Id, ProfileJson, ResumeText FROM Candidates ORDER BY UploadedAt DESC");
        cmd.Transaction = tx;
        using var reader = cmd.ExecuteReader();

        var people = new List<DuplicateFinder.Person>();
        while (reader.Read())
        {
            var profile = JsonSerializer.Deserialize<CandidateProfile>(reader.GetString(1), Json)!;
            people.Add(DuplicateFinder.Person.From(reader.GetString(0), profile.Name, reader.GetString(2)));
        }

        return people;
    }

    public async Task<SqliteConnection> OpenAsync(CancellationToken ct = default)
    {
        var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        return conn;
    }

    public async Task<int> ExecuteAsync(string sql, CancellationToken ct, params (string Name, object Value)[] args)
    {
        await using var conn = await OpenAsync(ct);
        await using var cmd = Command(conn, sql, args);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<List<T>> QueryAsync<T>(
        string sql, Func<SqliteDataReader, T> map, CancellationToken ct, params (string Name, object Value)[] args)
    {
        await using var conn = await OpenAsync(ct);
        await using var cmd = Command(conn, sql, args);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var rows = new List<T>();
        while (await reader.ReadAsync(ct)) rows.Add(map(reader));
        return rows;
    }

    public static SqliteCommand Command(SqliteConnection conn, string sql, params (string Name, object Value)[] args)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value);
        return cmd;
    }
}
