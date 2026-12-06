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

    void LogFocusSession(FocusSession session);
    IReadOnlyList<FocusSession> GetFocusSessions(DateTimeOffset since);

    /// <summary>Tarefas ainda abertas + as concluídas desde <paramref name="doneSince"/>.</summary>
    IReadOnlyList<Focus.TaskItem> GetTasks(DateTimeOffset doneSince);
    long AddTask(Focus.TaskItem task);
    void UpdateTask(Focus.TaskItem task);
    void DeleteTask(long id);
    int CountDoneTasks();
}

public sealed record IntegrationDetection(bool Installed, string Detail);

/// <summary>
/// Integração com um aplicativo (Office, navegadores, VS Code...).
/// Regras: só usar mecanismos que o próprio aplicativo oferece; sempre capturar antes de alterar; restaurar exatamente.
/// </summary>
public interface IAppIntegration
{
    string Id { get; }
    string Name { get; }
    /// <summary>O que a integração altera, em uma frase.</summary>
    string Description { get; }
    IntegrationDetection Detect();
    /// <summary>O tema tem configurações para este aplicativo?</summary>
    bool AppliesTo(ThemePackage theme);
    /// <summary>Estado atual serializado (JSON), para restaurar depois.</summary>
    string Capture();
    (ComponentStatus Status, string Message) Apply(ThemePackage theme);
    void Restore(string snapshot);
}
