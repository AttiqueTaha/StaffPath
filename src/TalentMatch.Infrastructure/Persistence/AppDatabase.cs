using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

// Owns the SQLite file: its schema, upgrades from older versions, and how connections are
// opened. The stores on top of it hold the queries. Foreign keys are on, so deleting a candidate
// or job also removes everything recorded about it.
public class AppDatabase
{
    private static readonly string[] StarterCategories =
        [".NET", "Java", "Python", "Frontend", "Full Stack", "Mobile", "Data & AI", "DevOps & Cloud", "QA", "Other"];

    private readonly string _connectionString;

    public AppDatabase(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
        }.ToString();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var tx = conn.BeginTransaction();

        var firstCategories = !Exists(conn, tx, "SELECT 1 FROM sqlite_master WHERE name = 'Categories'");
        Run(conn, tx, Schema);
        Upgrade(conn, tx);
        if (firstCategories)
            foreach (var name in StarterCategories)
                Run(conn, tx, "INSERT INTO Categories (Id, Name) VALUES ($id, $name)", ("$id", Guid.NewGuid().ToString("N")), ("$name", name));

        tx.Commit();
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS Users (
            Id TEXT PRIMARY KEY,
            Name TEXT NOT NULL,
            Email TEXT NOT NULL UNIQUE COLLATE NOCASE,
            Role TEXT NOT NULL,
            IsActive INTEGER NOT NULL,
            MustChangePassword INTEGER NOT NULL,
            PasswordHash TEXT NOT NULL,
            SessionVersion TEXT NOT NULL,
            CreatedAt TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS RefreshTokens (
            TokenHash TEXT PRIMARY KEY,
            UserId TEXT NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
            ExpiresAt TEXT NOT NULL,
            UsedAt TEXT
        );
        CREATE TABLE IF NOT EXISTS Categories (
            Id TEXT PRIMARY KEY,
            Name TEXT NOT NULL UNIQUE COLLATE NOCASE
        );
        CREATE TABLE IF NOT EXISTS Candidates (
            Id TEXT PRIMARY KEY,
            FileName TEXT NOT NULL,
            UploadedAt TEXT NOT NULL,
            TextHash TEXT NOT NULL UNIQUE,
            ResumeText TEXT NOT NULL,
            ProfileJson TEXT NOT NULL,
            IsScan INTEGER NOT NULL DEFAULT 0,
            DuplicateOf TEXT REFERENCES Candidates(Id) ON DELETE SET NULL,
            Email TEXT,
            CategoryId TEXT REFERENCES Categories(Id) ON DELETE SET NULL,
            IsActive INTEGER NOT NULL DEFAULT 1,
            ReferredById TEXT REFERENCES Users(Id)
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
            RequirementsJson TEXT NOT NULL,
            CategoryId TEXT REFERENCES Categories(Id) ON DELETE SET NULL
        );
        CREATE TABLE IF NOT EXISTS Evaluations (
            JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
            CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
            VerdictsJson TEXT NOT NULL,
            PRIMARY KEY (JobId, CandidateId)
        );
        -- No row means the New stage.
        CREATE TABLE IF NOT EXISTS Applications (
            JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
            CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
            Stage TEXT NOT NULL,
            RejectReason TEXT,
            PRIMARY KEY (JobId, CandidateId)
        );
        -- Notes have no job. Stage changes do, and go when the job goes.
        CREATE TABLE IF NOT EXISTS Timeline (
            Id TEXT PRIMARY KEY,
            CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
            JobId TEXT REFERENCES Jobs(Id) ON DELETE CASCADE,
            UserId TEXT REFERENCES Users(Id),
            At TEXT NOT NULL,
            Text TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_Timeline_Candidate ON Timeline(CandidateId);
        CREATE TABLE IF NOT EXISTS Interviews (
            Id TEXT PRIMARY KEY,
            JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
            CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
            StartsAt TEXT NOT NULL,
            InterviewerId TEXT REFERENCES Users(Id),
            Feedback TEXT NOT NULL,
            Rating INTEGER
        );
        CREATE INDEX IF NOT EXISTS IX_Interviews_Candidate ON Interviews(CandidateId);
        """;

    // Brings a database made by an older version up to the schema above. Does nothing to a new one.
    private static void Upgrade(SqliteConnection conn, SqliteTransaction tx)
    {
        AddColumn("Candidates", "IsScan", "INTEGER NOT NULL DEFAULT 0");
        AddColumn("Candidates", "CategoryId", "TEXT REFERENCES Categories(Id) ON DELETE SET NULL");
        AddColumn("Candidates", "IsActive", "INTEGER NOT NULL DEFAULT 1");
        AddColumn("Candidates", "ReferredById", "TEXT REFERENCES Users(Id)");
        AddColumn("Jobs", "CategoryId", "TEXT REFERENCES Categories(Id) ON DELETE SET NULL");

        if (AddColumn("Candidates", "Email", "TEXT"))
        {
            var emails = new List<(string Id, string? Email)>();
            using (var cmd = Command(conn, "SELECT Id, ResumeText FROM Candidates"))
            {
                cmd.Transaction = tx;
                using var reader = cmd.ExecuteReader();
                while (reader.Read()) emails.Add((reader.GetString(0), ResumeRedactor.FirstEmail(reader.GetString(1))));
            }

            foreach (var (id, email) in emails)
                Run(conn, tx, "UPDATE Candidates SET Email = $email WHERE Id = $id", ("$email", email), ("$id", id));
        }

        // Look once for duplicates among resumes added before duplicates were tracked.
        if (AddColumn("Candidates", "DuplicateOf", "TEXT REFERENCES Candidates(Id) ON DELETE SET NULL"))
        {
            var newestFirst = new List<DuplicateFinder.Person>();
            foreach (var person in ReadPeople(conn, tx).Reverse())
            {
                if (DuplicateFinder.Find(person, newestFirst) is { } match)
                    Run(conn, tx, "UPDATE Candidates SET DuplicateOf = $match WHERE Id = $id", ("$match", match), ("$id", person.Id));
                newestFirst.Insert(0, person);
            }
        }

        // The star became the Shortlisted stage.
        if (Exists(conn, tx, "SELECT 1 FROM sqlite_master WHERE name = 'Shortlist'"))
            Run(conn, tx, """
                INSERT OR IGNORE INTO Applications (JobId, CandidateId, Stage) SELECT JobId, CandidateId, 'Shortlisted' FROM Shortlist;
                DROP TABLE Shortlist;
                """);

        bool AddColumn(string table, string column, string definition)
        {
            if (Exists(conn, tx, $"SELECT 1 FROM pragma_table_info('{table}') WHERE name = '{column}'")) return false;
            Run(conn, tx, $"ALTER TABLE {table} ADD COLUMN {column} {definition}");
            return true;
        }
    }

    // Newest first.
    public static IReadOnlyList<DuplicateFinder.Person> ReadPeople(SqliteConnection conn, SqliteTransaction tx)
    {
        using var cmd = Command(conn, "SELECT Id, ProfileJson, Email FROM Candidates ORDER BY UploadedAt DESC");
        cmd.Transaction = tx;
        using var reader = cmd.ExecuteReader();

        var people = new List<DuplicateFinder.Person>();
        while (reader.Read())
        {
            var profile = JsonSerializer.Deserialize<CandidateProfile>(reader.GetString(1), AppJson.Options)!;
            people.Add(DuplicateFinder.Person.From(reader.GetString(0), profile.Name, reader.IsDBNull(2) ? null : reader.GetString(2)));
        }

        return people;
    }

    public async Task<SqliteConnection> OpenAsync(CancellationToken ct = default)
    {
        var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        return conn;
    }

    public async Task<int> ExecuteAsync(string sql, CancellationToken ct, params (string Name, object? Value)[] args)
    {
        await using var conn = await OpenAsync(ct);
        await using var cmd = Command(conn, sql, args);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<List<T>> QueryAsync<T>(
        string sql, Func<SqliteDataReader, T> map, CancellationToken ct, params (string Name, object? Value)[] args)
    {
        await using var conn = await OpenAsync(ct);
        await using var cmd = Command(conn, sql, args);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        var rows = new List<T>();
        while (await reader.ReadAsync(ct)) rows.Add(map(reader));
        return rows;
    }

    public static SqliteCommand Command(SqliteConnection conn, string sql, params (string Name, object? Value)[] args)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    // For "WHERE Id IN (SELECT value FROM json_each($ids))", which takes any number of ids safely.
    public static string IdList(IEnumerable<string> ids) => JsonSerializer.Serialize(ids);

    private static void Run(SqliteConnection conn, SqliteTransaction tx, string sql, params (string Name, object? Value)[] args)
    {
        using var cmd = Command(conn, sql, args);
        cmd.Transaction = tx;
        cmd.ExecuteNonQuery();
    }

    private static bool Exists(SqliteConnection conn, SqliteTransaction tx, string sql)
    {
        using var cmd = Command(conn, sql);
        cmd.Transaction = tx;
        return cmd.ExecuteScalar() is not null;
    }
}
