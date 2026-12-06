using Atmosphere.Core.Color;
using Atmosphere.Core.Models;

namespace Atmosphere.Core.Abstractions;

/// <summary>Papel de parede da área de trabalho.</summary>
public interface IWallpaperService
{
    /// <summary>Lê o papel de parede atual e copia os arquivos para <paramref name="backupDirectory"/>.</summary>
    WallpaperSnapshot Capture(string backupDirectory);
    void Apply(string imagePath, WallpaperFit fit, Rgb? backgroundColor);
    void Restore(WallpaperSnapshot snapshot);
}

/// <summary>Modo claro/escuro, cor de destaque e transparência.</summary>
public interface IAppearanceService
{
    AppearanceSnapshot Capture();
    void ApplyMode(ThemeMode mode);
    void ApplyAccent(Rgb accent, bool? onStartAndTaskbar, bool? onTitleBars);
    void ApplyTransparency(bool enabled);
    void Restore(AppearanceSnapshot snapshot);
}

/// <summary>Persistência local (configurações, backup do estado original e histórico).</summary>
public interface IStateStore
{
    SystemSnapshot? GetBaseline();
    void SaveBaseline(SystemSnapshot snapshot);
    void ClearBaseline();

    string? GetSetting(string key);
    void SetSetting(string key, string? value);

    void LogChange(ChangeRecord record);
    IReadOnlyList<ChangeRecord> GetRecentChanges(int limit);
}
