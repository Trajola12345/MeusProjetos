using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;

namespace Atmosphere.Core.Services;

/// <summary>
/// Orquestra a aplicação e a restauração de temas.
/// Regra de segurança: antes da primeira alteração, o estado original do Windows é salvo (baseline).
/// Esse backup só é descartado depois de uma restauração bem-sucedida.
/// Cada componente é aplicado de forma independente: uma falha não interrompe os demais e tudo é registrado.
/// </summary>
public sealed class ThemeApplier
{
    public const string ActiveThemeKey = "activeThemeId";

    private readonly IWallpaperService _wallpaper;
    private readonly IAppearanceService _appearance;
    private readonly IStateStore _store;
    private readonly string _backupDirectory;
    private readonly IReadOnlyList<IAppIntegration> _integrations;
    private readonly Func<string, bool> _integrationEnabled;

    public ThemeApplier(IWallpaperService wallpaper, IAppearanceService appearance, IStateStore store, string backupDirectory,
        IEnumerable<IAppIntegration>? integrations = null, Func<string, bool>? integrationEnabled = null)
    {
        _wallpaper = wallpaper;
        _appearance = appearance;
        _store = store;
        _backupDirectory = backupDirectory;
        _integrations = integrations?.ToList() ?? new List<IAppIntegration>();
        _integrationEnabled = integrationEnabled ?? (_ => true);
    }

    public IReadOnlyList<IAppIntegration> Integrations => _integrations;

    public bool HasBaseline => _store.GetBaseline() != null;
    public string? ActiveThemeId => _store.GetSetting(ActiveThemeKey);

    /// <summary>Retorna o backup existente sem criar um novo.</summary>
    public SystemSnapshot? CurrentBaseline() => _store.GetBaseline();

    public IReadOnlyList<ChangeRecord> RecentChanges(int limit) => _store.GetRecentChanges(limit);

    /// <summary>Garante que existe um backup do estado original. Retorna o backup.</summary>
    public SystemSnapshot EnsureBaseline()
    {
        var existing = _store.GetBaseline();
        if (existing != null) return existing;

        Directory.CreateDirectory(_backupDirectory);
        var snapshot = new SystemSnapshot
        {
            CapturedAt = DateTimeOffset.Now,
            Wallpaper = _wallpaper.Capture(_backupDirectory),
            Appearance = _appearance.Capture(),
        };
        _store.SaveBaseline(snapshot);
        Log("backup", null, "Estado original", true, "Configurações originais do Windows salvas.");
        return snapshot;
    }

    public OperationResult Apply(ThemePackage theme)
    {
        // Se o backup falhar, nada é alterado.
        EnsureBaseline();

        var results = new List<ComponentResult>();
        var m = theme.Manifest;

        results.Add(Run(theme.Id, Components.Wallpaper, () =>
        {
            if (theme.WallpaperPath is not { } path) return (ComponentStatus.Skipped, "O tema não define papel de parede.");
            if (!File.Exists(path)) return (ComponentStatus.Failed, $"Arquivo não encontrado: {path}");
            WallpaperFitParser.TryParse(m.Wallpaper!.Fit, out var fit);
            Rgb? bg = Rgb.TryParse(m.Wallpaper.BackgroundColor, out var c) ? c : null;
            _wallpaper.Apply(path, fit, bg);
            return (ComponentStatus.Applied, Path.GetFileName(path));
        }));

        var win = m.Windows;
        results.Add(Run(theme.Id, Components.Mode, () =>
        {
            if (win == null || !ThemeModeParser.TryParse(win.Mode, out var mode) || mode == ThemeMode.Keep)
                return (ComponentStatus.Skipped, "Mantido como está.");
            _appearance.ApplyMode(mode);
            if (win.Transparency is { } t) _appearance.ApplyTransparency(t);
            return (ComponentStatus.Applied, mode == ThemeMode.Dark ? "Modo escuro" : "Modo claro");
        }));

        results.Add(Run(theme.Id, Components.Accent, () =>
        {
            if (win?.AccentColor is not { } hex || !Rgb.TryParse(hex, out var accent))
                return (ComponentStatus.Skipped, "O tema não define cor de destaque.");
            _appearance.ApplyAccent(accent, win.AccentOnStartAndTaskbar, win.AccentOnTitleBars);
            return (ComponentStatus.Applied, accent.ToHex());
        }));

        foreach (var integration in _integrations)
        {
            if (!_integrationEnabled(integration.Id) || !integration.AppliesTo(theme)) continue;
            results.Add(Run(theme.Id, integration.Name, () =>
            {
                var detection = integration.Detect();
                if (!detection.Installed) return (ComponentStatus.Skipped, "Não instalado.");
                // Backup do aplicativo na primeira vez que ele é alterado (pode ser depois do backup do Windows).
                var baseline = _store.GetBaseline()!;
                if (!baseline.Integrations.ContainsKey(integration.Id))
                {
                    baseline.Integrations[integration.Id] = integration.Capture();
                    _store.SaveBaseline(baseline);
                }
                return integration.Apply(theme);
            }));
        }

        if (results.Any(r => r.Status == ComponentStatus.Applied))
            _store.SetSetting(ActiveThemeKey, theme.Id);

        return new OperationResult("apply", theme.Id, results);
    }

    public OperationResult Restore()
    {
        var baseline = _store.GetBaseline();
        if (baseline == null)
            return new OperationResult("restore", null, new[] { new ComponentResult("Estado original", ComponentStatus.Skipped, "Nada a restaurar: o Atmosphere não alterou o Windows.") });

        var results = new List<ComponentResult>
        {
            Run(null, Components.Wallpaper, () =>
            {
                if (baseline.Wallpaper == null) return (ComponentStatus.Skipped, "Sem backup de papel de parede.");
                _wallpaper.Restore(baseline.Wallpaper);
                return (ComponentStatus.Restored, baseline.Wallpaper.SlideshowWasActive
                    ? "Imagem restaurada. Reative a apresentação de slides/Destaque em Configurações > Personalização."
                    : "Papel de parede original restaurado.");
            }, "restore"),
            Run(null, "Cores e modo", () =>
            {
                if (baseline.Appearance == null) return (ComponentStatus.Skipped, "Sem backup de aparência.");
                _appearance.Restore(baseline.Appearance);
                return (ComponentStatus.Restored, "Modo, cor de destaque e transparência originais restaurados.");
            }, "restore"),
        };

        foreach (var (id, snapshot) in baseline.Integrations)
        {
            var integration = _integrations.FirstOrDefault(i => i.Id == id);
            if (integration == null) continue;
            results.Add(Run(null, integration.Name, () =>
            {
                integration.Restore(snapshot);
                return (ComponentStatus.Restored, "Configuração original restaurada.");
            }, "restore"));
        }

        // O backup só é descartado se tudo voltou ao normal; caso contrário fica disponível para nova tentativa.
        if (!results.Any(r => r.Status == ComponentStatus.Failed))
        {
            _store.ClearBaseline();
            _store.SetSetting(ActiveThemeKey, null);
        }
        return new OperationResult("restore", null, results);
    }

    private ComponentResult Run(string? themeId, string component, Func<(ComponentStatus, string)> action, string operation = "apply")
    {
        ComponentResult result;
        try
        {
            var (status, message) = action();
            result = new ComponentResult(component, status, message);
        }
        catch (Exception ex)
        {
            result = new ComponentResult(component, ComponentStatus.Failed, ex.Message);
        }
        if (result.Status != ComponentStatus.Skipped)
            Log(operation, themeId, component, result.Status != ComponentStatus.Failed, result.Message);
        return result;
    }

    private void Log(string operation, string? themeId, string component, bool success, string message)
    {
        try
        {
            _store.LogChange(new ChangeRecord
            {
                At = DateTimeOffset.Now,
                Operation = operation,
                ThemeId = themeId,
                Component = component,
                Success = success,
                Message = message,
            });
        }
        catch
        {
            // O histórico nunca deve impedir a aplicação/restauração.
        }
    }
}
