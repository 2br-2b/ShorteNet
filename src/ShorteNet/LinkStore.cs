using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace ShorteNet;

public sealed record Link(string Code, string Url, DateTimeOffset CreatedAt, int ClickCount);

public sealed record Click(DateTimeOffset ClickedAt, string? Ip, string? UserAgent);

public sealed class LinkStore(string databasePath, Func<string>? codeGenerator = null)
{
    // No 0/o or 1/i/l, so a code read aloud or retyped can't be misread.
    const string CodeAlphabet = "23456789abcdefghjkmnpqrstuvwxyz";
    const int CodeLength = 7;
    const int MaxCodeAttempts = 5;
    const int SqliteConstraintError = 19;
    // Caps what one click can add to the database; real user agents fit comfortably.
    const int MaxUserAgentLength = 512;
    const string SelectLinks = """
        SELECT l.code, l.url, l.created_at, (SELECT COUNT(*) FROM clicks c WHERE c.code = l.code)
        FROM links l
        """;

    readonly string connectionString =
        new SqliteConnectionStringBuilder { DataSource = databasePath, ForeignKeys = true }.ToString();
    readonly Func<string> nextCode = codeGenerator ?? NewCode;

    public static string NewCode() => RandomNumberGenerator.GetString(CodeAlphabet, CodeLength);

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        Execute("""
            CREATE TABLE IF NOT EXISTS links (
                code TEXT PRIMARY KEY,
                url TEXT NOT NULL,
                created_at TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS clicks (
                id INTEGER PRIMARY KEY,
                code TEXT NOT NULL REFERENCES links (code) ON DELETE CASCADE,
                clicked_at TEXT NOT NULL,
                ip TEXT);
            CREATE INDEX IF NOT EXISTS clicks_by_code ON clicks (code);
            """);
        // WAL lets the admin pages read while redirects write clicks. It persists in the file, and can't run inside a transaction.
        Execute("PRAGMA journal_mode = WAL");
        // Databases created before user agents were recorded are at version 0.
        if (Query("PRAGMA user_version", reader => reader.GetInt32(0)).Single() < 1)
            Execute("BEGIN; ALTER TABLE clicks ADD COLUMN user_agent TEXT; PRAGMA user_version = 1; COMMIT;");
    }

    // Returns null when url isn't an absolute http or https URL.
    public Link? Create(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;

        var createdAt = DateTimeOffset.UtcNow;
        for (var attempt = 1; ; attempt++)
        {
            var code = nextCode();
            try
            {
                Execute("INSERT INTO links (code, url, created_at) VALUES ($code, $url, $createdAt)",
                    ("$code", code), ("$url", uri.AbsoluteUri), ("$createdAt", createdAt));
                return new Link(code, uri.AbsoluteUri, createdAt, 0);
            }
            catch (SqliteException e) when (e.SqliteErrorCode == SqliteConstraintError && attempt < MaxCodeAttempts)
            {
                // Code already taken; draw another.
            }
        }
    }

    public Link? Find(string code) =>
        Query($"{SelectLinks} WHERE l.code = $code", ReadLink, ("$code", Canonical(code))).SingleOrDefault();

    public List<Link> List() => Query($"{SelectLinks} ORDER BY l.rowid DESC", ReadLink);

    // ON DELETE CASCADE removes the clicks; SQLite doesn't count cascaded rows, so > 0 means the link existed.
    public bool Delete(string code) => Execute("DELETE FROM links WHERE code = $code", ("$code", Canonical(code))) > 0;

    public void RecordClick(string code, string? ip, string? userAgent) =>
        Execute("INSERT INTO clicks (code, clicked_at, ip, user_agent) VALUES ($code, $clickedAt, $ip, $userAgent)",
            ("$code", Canonical(code)), ("$clickedAt", DateTimeOffset.UtcNow), ("$ip", ip),
            ("$userAgent", userAgent is { Length: > MaxUserAgentLength } ? userAgent[..MaxUserAgentLength] : userAgent));

    public List<Click> Clicks(string code) =>
        Query("SELECT clicked_at, ip, user_agent FROM clicks WHERE code = $code ORDER BY id DESC",
            reader => new Click(reader.GetDateTimeOffset(0), NullableString(reader, 1), NullableString(reader, 2)),
            ("$code", Canonical(code)));

    // Generated codes are lowercase, so a code retyped with capitals still matches.
    static string Canonical(string code) => code.ToLowerInvariant();

    static string? NullableString(SqliteDataReader reader, int column) =>
        reader.IsDBNull(column) ? null : reader.GetString(column);

    static Link ReadLink(SqliteDataReader reader) =>
        new(reader.GetString(0), reader.GetString(1), reader.GetDateTimeOffset(2), reader.GetInt32(3));

    int Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = Open();
        using var command = Command(connection, sql, parameters);
        return command.ExecuteNonQuery();
    }

    List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object? Value)[] parameters)
    {
        using var connection = Open();
        using var command = Command(connection, sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(read(reader));
        return rows;
    }

    SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    static SqliteCommand Command(SqliteConnection connection, string sql, (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }
}
