namespace Atmosphere.App.Services;

/// <summary>Todos os dados ficam no perfil do usuário: %LOCALAPPDATA%\Atmosphere.</summary>
public sealed class AppPaths
{
    public AppPaths()
    {
        DataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Atmosphere");
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(UserThemesDirectory);
        Directory.CreateDirectory(LogDirectory);
    }

    public string DataDirectory { get; }
    public string DatabasePath => Path.Combine(DataDirectory, "atmosphere.db");
    public string BackupDirectory => Path.Combine(DataDirectory, "Backup");
    public string UserThemesDirectory => Path.Combine(DataDirectory, "Themes");
    public string LogDirectory => Path.Combine(DataDirectory, "Logs");
    public string BuiltInThemesDirectory => Path.Combine(AppContext.BaseDirectory, "Themes");
}
