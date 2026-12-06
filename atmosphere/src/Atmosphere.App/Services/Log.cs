namespace Atmosphere.App.Services;

/// <summary>Log técnico em arquivo texto (erros inesperados). As alterações no Windows vão para o histórico no SQLite.</summary>
public static class Log
{
    private static string? _file;
    private static readonly object Gate = new();

    public static void Init(string directory) => _file = Path.Combine(directory, "atmosphere.log");

    public static void Write(string message, Exception? ex = null)
    {
        if (_file == null) return;
        try
        {
            lock (Gate)
            {
                var info = new FileInfo(_file);
                if (info.Exists && info.Length > 1_000_000) File.Move(_file, _file + ".old", overwrite: true);
                File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{(ex != null ? Environment.NewLine + ex : "")}{Environment.NewLine}");
            }
        }
        catch { /* log nunca derruba o app */ }
    }
}
