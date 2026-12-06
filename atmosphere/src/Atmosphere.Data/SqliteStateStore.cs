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
    private const int CurrentSchema = 3;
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
        if (version < 3)
        {
            using var tx = c.BeginTransaction();
            Exec(c, tx, """
                CREATE TABLE IF NOT EXISTS tasks (
                    id         INTEGER PRIMARY KEY AUTOINCREMENT,
                    title      TEXT NOT NULL,
                    created_at TEXT NOT NULL,
                    done_at    TEXT,
                    estimate   INTEGER NOT NULL DEFAULT 1,
                    pomodoros  INTEGER NOT NULL DEFAULT 0,
                    sort_order INTEGER NOT NULL DEFAULT 0
                );
                ALTER TABLE focus_sessions ADD COLUMN task_id INTEGER;
                PRAGMA user_version = 3;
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
        cmd.CommandText = "INSERT INTO focus_sessions (started_at, seconds, completed, theme_id, task_id) VALUES ($at, $s, $c, $t, $k);";
        cmd.Parameters.AddWithValue("$at", f.StartedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$s", f.Seconds);
        cmd.Parameters.AddWithValue("$c", f.Completed ? 1 : 0);
        cmd.Parameters.AddWithValue("$t", (object?)f.ThemeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$k", (object?)f.TaskId ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<FocusSession> GetFocusSessions(DateTimeOffset since)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, started_at, seconds, completed, theme_id, task_id FROM focus_sessions WHERE started_at >= $since ORDER BY started_at;";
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
                TaskId = r.IsDBNull(5) ? null : r.GetInt64(5),
            });
        return list;
    }

    private static string Iso(DateTimeOffset d) => d.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    public IReadOnlyList<Atmosphere.Core.Focus.TaskItem> GetTasks(DateTimeOffset doneSince)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, title, created_at, done_at, estimate, pomodoros, sort_order FROM tasks WHERE done_at IS NULL OR done_at >= $since ORDER BY sort_order, id;";
        cmd.Parameters.AddWithValue("$since", Iso(doneSince));
        using var r = cmd.ExecuteReader();
        var list = new List<Atmosphere.Core.Focus.TaskItem>();
        while (r.Read())
            list.Add(new Atmosphere.Core.Focus.TaskItem
            {
                Id = r.GetInt64(0),
                Title = r.GetString(1),
                CreatedAt = DateTimeOffset.Parse(r.GetString(2), CultureInfo.InvariantCulture),
                DoneAt = r.IsDBNull(3) ? null : DateTimeOffset.Parse(r.GetString(3), CultureInfo.InvariantCulture),
                Estimate = r.GetInt32(4),
                Pomodoros = r.GetInt32(5),
                SortOrder = r.GetInt32(6),
            });
        return list;
    }

    public long AddTask(Atmosphere.Core.Focus.TaskItem t)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO tasks (title, created_at, done_at, estimate, pomodoros, sort_order) VALUES ($ti, $c, $d, $e, $p, $o); SELECT last_insert_rowid();";
        BindTask(cmd, t);
        t.Id = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        return t.Id;
    }

    public void UpdateTask(Atmosphere.Core.Focus.TaskItem t)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE tasks SET title=$ti, created_at=$c, done_at=$d, estimate=$e, pomodoros=$p, sort_order=$o WHERE id=$id;";
        BindTask(cmd, t);
        cmd.Parameters.AddWithValue("$id", t.Id);
        cmd.ExecuteNonQuery();
    }

    private static void BindTask(SqliteCommand cmd, Atmosphere.Core.Focus.TaskItem t)
    {
        cmd.Parameters.AddWithValue("$ti", t.Title);
        cmd.Parameters.AddWithValue("$c", Iso(t.CreatedAt));
        cmd.Parameters.AddWithValue("$d", t.DoneAt is { } d ? Iso(d) : DBNull.Value);
        cmd.Parameters.AddWithValue("$e", t.Estimate);
        cmd.Parameters.AddWithValue("$p", t.Pomodoros);
        cmd.Parameters.AddWithValue("$o", t.SortOrder);
    }

    public void DeleteTask(long id)
    {
        using var c = Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM tasks WHERE id=$id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public int CountDoneTasks()
    {
        using var c = Open();
        return Convert.ToInt32(Scalar(c, "SELECT COUNT(*) FROM tasks WHERE done_at IS NOT NULL;"), CultureInfo.InvariantCulture);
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
