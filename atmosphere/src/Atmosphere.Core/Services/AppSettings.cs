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

    public string? Get(string key) => _store.GetSetting(key);
    public void Set(string key, string? value) => _store.SetSetting(key, value);

    public bool GetBool(string key, bool fallback) =>
        bool.TryParse(_store.GetSetting(key), out var v) ? v : fallback;

    public void SetBool(string key, bool value) =>
        _store.SetSetting(key, value.ToString(CultureInfo.InvariantCulture));

    public int GetInt(string key, int fallback) =>
        int.TryParse(_store.GetSetting(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    public void SetInt(string key, int value) =>
        _store.SetSetting(key, value.ToString(CultureInfo.InvariantCulture));

    public double GetDouble(string key, double fallback) =>
        double.TryParse(_store.GetSetting(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    public void SetDouble(string key, double value) =>
        _store.SetSetting(key, value.ToString("R", CultureInfo.InvariantCulture));

    public bool IntegrationEnabled(string id) => GetBool("integration." + id, true);
}
