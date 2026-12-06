using System.Globalization;
using Atmosphere.Core.Abstractions;

namespace Atmosphere.Core.Services;

/// <summary>Configurações tipadas, gravadas na tabela settings do SQLite.</summary>
public sealed class AppSettings
{
    private readonly IStateStore _store;
    public AppSettings(IStateStore store) => _store = store;

    public bool ConfirmBeforeApply { get => GetBool("confirmBeforeApply", true); set => SetBool("confirmBeforeApply", value); }
    public bool CloseToTray { get => GetBool("closeToTray", true); set => SetBool("closeToTray", value); }
    public bool TrayHintShown { get => GetBool("trayHintShown", false); set => SetBool("trayHintShown", value); }
    public string? LastSelectedThemeId { get => _store.GetSetting("lastSelectedThemeId"); set => _store.SetSetting("lastSelectedThemeId", value); }
    public string? LastResultJson { get => _store.GetSetting("lastResult"); set => _store.SetSetting("lastResult", value); }

    private bool GetBool(string key, bool fallback) =>
        bool.TryParse(_store.GetSetting(key), out var v) ? v : fallback;

    private void SetBool(string key, bool value) =>
        _store.SetSetting(key, value.ToString(CultureInfo.InvariantCulture));
}
