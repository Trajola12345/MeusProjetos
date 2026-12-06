using System.Globalization;
using System.Text.Json;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Models;
using Microsoft.Data.Sqlite;

namespace Atmosphere.Data;

/// <summary>
/// Banco local (SQLite) com:
///  - settings: chave/valor das preferências
///  - baseline: backup do estado original do Windows (no máximo 1 linha)
///  - change_log: histórico de todas as alterações
/// Migrações controladas por PRAGMA user_version.
/// </summary>
public sealed class SqliteStateStore : IStateStore
{
    private const int CurrentSchema = 2;
    private readonly string _connectionString;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public SqliteStateStore(string databasePath)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString();
        Migrate();
    }

    private SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        return c;
    }

    private void Migrate()
    {
        using var c = Open();
        var version = Convert.ToInt32(Scalar(c, "PRAGMA user_version;"), CultureInfo.InvariantCulture);
        if (version < 1)
        {
            using var tx = c.BeginTransaction();
            Exec(c, tx, """
                CREATE TABLE IF NOT EXISTS settings (
                    key   TEXT PRIMARY KEY,
                    value TEXT
                );
                CREATE TABLE IF NOT EXISTS baseline (
                    id          INTEGER PRIMARY KEY CHECK (id = 1),
                    captured_at TEXT NOT NULL,
                    data        TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS change_log (
                    id        INTEGER PRIMARY KEY AUTOINCREMENT,
                    at        TEXT NOT NULL,
                    operation TEXT NOT NULL,
                    theme_id  TEXT,
                    component TEXT NOT NULL,
                    success   INTEGER NOT NULL,
                    message   TEXT NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_change_log_at ON change_log(at);
                PRAGMA user_version = 1;
                """);
            tx.Commit();
        }
        if (version < 2)
        {
            using var tx = c.BeginTransaction();
            Exec(c, tx, """
                CREATE TABLE IF NOT EXISTS focus_sessions (
                    id         INTEGER PRIMARY KEY AUTOINCREMENT,
                    started_at TEXT NOT NULL,
                    seconds    INTEGER NOT NULL,
                    completed  INTEGER NOT NULL,
                    theme_id   TEXT
                );
                CREATE INDEX IF NOT EXISTS ix_focus_started ON focus_sessions(started_at);
                PRAGMA user_version = 2;
                """);
            tx.Commit();
        }
        if (version > CurrentSchema)
            throw new InvalidOperationException($"O banco foi criado por uma versão mais nova do Atmosphere (schema {version}).");
    }

    public SystemSnapshot? GetBaseline()
    {
        using var c = Open();
        var data = Scalar(c, "SELECT data FROM baseline WHERE id = 1;") as string;
        return data == null ? null : JsonSerializer.Deserialize<SystemSnapshot>(data, Json);
    }

    public void SaveBaseline(SystemSnapshot snapshot)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT OR REPLACE INTO baseline (id, captured_at, data) VALUES (1, $at, $data);";
        cmd.Parameters.AddWithValue("$at", snapshot.CapturedAt.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$data", JsonSerializer.Serialize(snapshot, Json));
        cmd.ExecuteNonQuery();
    }

    public void ClearBaseline()
    {
        using var c = Open();
        Exec(c, null, "DELETE FROM baseline;");
    }

    public string? GetSetting(string key)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE key = $k;";
        cmd.Parameters.AddWithValue("$k", key);
        return cmd.ExecuteScalar() as string;
    }

    public void SetSetting(string key, string? value)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        if (value == null)
        {
            cmd.CommandText = "DELETE FROM settings WHERE key = $k;";
            cmd.Parameters.AddWithValue("$k", key);
        }
        else
        {
            cmd.CommandText = "INSERT INTO settings (key, value) VALUES ($k, $v) ON CONFLICT(key) DO UPDATE SET value = excluded.value;";
            cmd.Parameters.AddWithValue("$k", key);
            cmd.Parameters.AddWithValue("$v", value);
        }
        cmd.ExecuteNonQuery();
    }

    public void LogChange(ChangeRecord r)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO change_log (at, operation, theme_id, component, success, message)
            VALUES ($at, $op, $theme, $comp, $ok, $msg);
            """;
        cmd.Parameters.AddWithValue("$at", r.At.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$op", r.Operation);
        cmd.Parameters.AddWithValue("$theme", (object?)r.ThemeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$comp", r.Component);
        cmd.Parameters.AddWithValue("$ok", r.Success ? 1 : 0);
        cmd.Parameters.AddWithValue("$msg", r.Message);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<ChangeRecord> GetRecentChanges(int limit)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, at, operation, theme_id, component, success, message FROM change_log ORDER BY id DESC LIMIT $n;";
        cmd.Parameters.AddWithValue("$n", limit);
        using var r = cmd.ExecuteReader();
        var list = new List<ChangeRecord>();
        while (r.Read())
        {
            list.Add(new ChangeRecord
            {
                Id = r.GetInt64(0),
                At = DateTimeOffset.Parse(r.GetString(1), CultureInfo.InvariantCulture),
                Operation = r.GetString(2),
                ThemeId = r.IsDBNull(3) ? null : r.GetString(3),
                Component = r.GetString(4),
                Success = r.GetInt64(5) == 1,
                Message = r.GetString(6),
            });
        }
        return list;
    }

    public void LogFocusSession(FocusSession f)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO focus_sessions (started_at, seconds, completed, theme_id) VALUES ($at, $s, $c, $t);";
        cmd.Parameters.AddWithValue("$at", f.StartedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$s", f.Seconds);
        cmd.Parameters.AddWithValue("$c", f.Completed ? 1 : 0);
        cmd.Parameters.AddWithValue("$t", (object?)f.ThemeId ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<FocusSession> GetFocusSessions(DateTimeOffset since)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, started_at, seconds, completed, theme_id FROM focus_sessions WHERE started_at >= $since ORDER BY started_at;";
        cmd.Parameters.AddWithValue("$since", since.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        using var r = cmd.ExecuteReader();
        var list = new List<FocusSession>();
        while (r.Read())
            list.Add(new FocusSession
            {
                Id = r.GetInt64(0),
                StartedAt = DateTimeOffset.Parse(r.GetString(1), CultureInfo.InvariantCulture),
                Seconds = r.GetInt32(2),
                Completed = r.GetInt64(3) == 1,
                ThemeId = r.IsDBNull(4) ? null : r.GetString(4),
            });
        return list;
    }

    private static object? Scalar(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    private static void Exec(SqliteConnection c, SqliteTransaction? tx, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
