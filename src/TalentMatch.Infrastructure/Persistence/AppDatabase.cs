using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TalentMatch.Infrastructure.Persistence;

// Owns the SQLite file: its schema, upgrades from older versions, and how connections are
// opened. The stores on top of it hold the queries. Foreign keys are on, so deleting a candidate
// or job also removes everything recorded about it.
public class AppDatabase
{
    // Goes up with every change to the schema. Stored in the file, so a database is upgraded once.
    private const int Version = 2;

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

        var version = Convert.ToInt32(Command(conn, "PRAGMA user_version").ExecuteScalar());
        if (version > Version)
            throw new InvalidOperationException($"{path} was made by a newer version of TalentMatch. Update the app to open it.");
        if (version == Version) return;

        if (Command(conn, "SELECT 1 FROM sqlite_master WHERE name = 'Candidates'").ExecuteScalar() is not null) Backup(conn, path);

        using var tx = conn.BeginTransaction();
        Run(conn, tx, Schema);
        if (version < 1) UpgradeToVersion1(conn, tx);
        Run(conn, tx, $"PRAGMA user_version = {Version}");
        tx.Commit();
    }

    // Upgrades can't be undone, so a copy is kept next to the database first.
    private static void Backup(SqliteConnection conn, string path)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(path)!, "backups")).FullName;
        var file = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:yyyy-MM-dd-HHmmss}-before-version-{Version}.db");
        using var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
        copy.Open();
        conn.BackupDatabase(copy);
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS Users (
            Id TEXT PRIMARY KEY,
            Name TEXT NOT NULL,
            Email TEXT NOT NULL UNIQUE COLLATE NOCASE,
            IsActive INTEGER NOT NULL,
            MustChangePassword INTEGER NOT NULL,
            PasswordHash TEXT NOT NULL,
            SessionVersion TEXT NOT NULL,
            CreatedAt TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS UserRoles (
            UserId TEXT NOT NULL REFERENCES Users(Id) ON DELETE CASCADE,
            Role TEXT NOT NULL,
            PRIMARY KEY (UserId, Role)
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
        CREATE TABLE IF NOT EXISTS Departments (
            Id TEXT PRIMARY KEY,
            Name TEXT NOT NULL UNIQUE COLLATE NOCASE
        );
        CREATE TABLE IF NOT EXISTS JobTypes (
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
            ReferredById TEXT REFERENCES Users(Id),
            Seniority TEXT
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
            CategoryId TEXT REFERENCES Categories(Id) ON DELETE SET NULL,
            Seniority TEXT,
            DepartmentId TEXT REFERENCES Departments(Id) ON DELETE SET NULL,
            JobTypeId TEXT REFERENCES JobTypes(Id) ON DELETE SET NULL,
            Location TEXT,
            WorkMode TEXT NOT NULL DEFAULT 'OnSite',
            Hours TEXT,
            Openings INTEGER NOT NULL DEFAULT 1,
            ClosingDate TEXT,
            HiringManagerId TEXT REFERENCES Users(Id),
            Status TEXT NOT NULL DEFAULT 'Open',
            RankedGroups TEXT NOT NULL DEFAULT 'Applicants,Referrals'
        );
        -- The part of the library a job ranks, if it isn't just the job's own category.
        CREATE TABLE IF NOT EXISTS JobLibraryCategories (
            JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
            CategoryId TEXT NOT NULL REFERENCES Categories(Id) ON DELETE CASCADE,
            PRIMARY KEY (JobId, CategoryId)
        );
        -- Confidential, so it is kept out of the Jobs table and every query on it. Amount is text,
        -- because SQLite has no exact decimal type.
        CREATE TABLE IF NOT EXISTS JobBudgets (
            JobId TEXT PRIMARY KEY REFERENCES Jobs(Id) ON DELETE CASCADE,
            Amount TEXT NOT NULL,
            Currency TEXT NOT NULL,
            Period TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS JobEvents (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
            UserId TEXT REFERENCES Users(Id),
            At TEXT NOT NULL,
            Text TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS IX_JobEvents_Job ON JobEvents(JobId);
        CREATE TABLE IF NOT EXISTS Evaluations (
            JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
            CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
            VerdictsJson TEXT NOT NULL,
            PRIMARY KEY (JobId, CandidateId)
        );
        -- Everyone in a job's process. No row means they are only in the library.
        CREATE TABLE IF NOT EXISTS Applications (
            JobId TEXT NOT NULL REFERENCES Jobs(Id) ON DELETE CASCADE,
            CandidateId TEXT NOT NULL REFERENCES Candidates(Id) ON DELETE CASCADE,
            Stage TEXT NOT NULL,
            RejectReason TEXT,
            Source TEXT NOT NULL DEFAULT 'Applied',
            AppliedAt TEXT NOT NULL DEFAULT '',
            ReferredById TEXT REFERENCES Users(Id),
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

    // New tables need nothing but the schema above. Anything that changes existing tables or data goes in
    // a method for its version, so it never runs twice on the same database.

    // From before databases had a version. Does nothing to a new one.
    private static void UpgradeToVersion1(SqliteConnection conn, SqliteTransaction tx)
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

        // One role per user became several.
        if (HasColumn("Users", "Role"))
            Run(conn, tx, """
                INSERT OR IGNORE INTO UserRoles (UserId, Role) SELECT Id, Role FROM Users;
                ALTER TABLE Users DROP COLUMN Role;
                """);

        AddColumn("Candidates", "Seniority", "TEXT");
        AddColumn("Jobs", "Seniority", "TEXT");
        AddColumn("Jobs", "DepartmentId", "TEXT REFERENCES Departments(Id) ON DELETE SET NULL");
        AddColumn("Jobs", "Location", "TEXT");
        AddColumn("Jobs", "WorkMode", "TEXT NOT NULL DEFAULT 'OnSite'");
        AddColumn("Jobs", "JobTypeId", "TEXT REFERENCES JobTypes(Id) ON DELETE SET NULL");
        AddColumn("Jobs", "Hours", "TEXT");
        AddColumn("Jobs", "Openings", "INTEGER NOT NULL DEFAULT 1");
        AddColumn("Jobs", "ClosingDate", "TEXT");
        AddColumn("Jobs", "HiringManagerId", "TEXT REFERENCES Users(Id)");
        AddColumn("Jobs", "Status", "TEXT NOT NULL DEFAULT 'Open'");
        AddColumn("Jobs", "RankedGroups", "TEXT NOT NULL DEFAULT 'Applicants,Referrals'");

        // A job used to rank the whole library. Now it ranks its applicants, so everyone who was
        // already checked or moved to a stage becomes one.
        if (AddColumn("Applications", "Source", "TEXT NOT NULL DEFAULT 'Applied'"))
        {
            AddColumn("Applications", "AppliedAt", "TEXT NOT NULL DEFAULT ''");
            AddColumn("Applications", "ReferredById", "TEXT REFERENCES Users(Id)");
        }

        Run(conn, tx, """
            INSERT OR IGNORE INTO Applications (JobId, CandidateId, Stage) SELECT JobId, CandidateId, 'New' FROM Evaluations;
            UPDATE Applications SET (AppliedAt, ReferredById) = (SELECT UploadedAt, ReferredById FROM Candidates WHERE Id = CandidateId);
            UPDATE Applications SET Source = 'Referred' WHERE ReferredById IS NOT NULL;
            """);

        bool AddColumn(string table, string column, string definition)
        {
            if (HasColumn(table, column)) return false;
            Run(conn, tx, $"ALTER TABLE {table} ADD COLUMN {column} {definition}");
            return true;
        }

        bool HasColumn(string table, string column) =>
            Exists(conn, tx, $"SELECT 1 FROM pragma_table_info('{table}') WHERE name = '{column}'");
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
