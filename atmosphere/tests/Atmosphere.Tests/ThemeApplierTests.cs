using Atmosphere.Core.Models;
using Atmosphere.Core.Services;
using Atmosphere.Core.Themes;
using Atmosphere.Data;

namespace Atmosphere.Tests;

public class ThemeApplierTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "atm-apply-" + Guid.NewGuid().ToString("N"));
    private readonly FakeSystem _sys = new();
    private readonly SqliteStateStore _store;
    private readonly ThemeApplier _applier;
    private readonly List<ThemePackage> _themes;

    public ThemeApplierTests()
    {
        Directory.CreateDirectory(_tmp);
        _store = new SqliteStateStore(Path.Combine(_tmp, "a.db"));
        _applier = new ThemeApplier(_sys, _sys, _store, Path.Combine(_tmp, "backup"));
        _themes = new ThemeRepository().LoadAll(new[] { new ThemeSource(ThemeRepositoryTests.RepoThemesDir(), true) }).Themes;
    }

    public void Dispose() { try { Directory.Delete(_tmp, true); } catch { } }

    private ThemePackage T(string id) => _themes.Single(t => t.Id == id);

    [Fact]
    public void Apply_changes_wallpaper_mode_and_accent()
    {
        var r = _applier.Apply(T("dark-academia"));
        Assert.False(r.AnyFailed);
        Assert.EndsWith("wallpaper.jpg", _sys.Wallpaper);
        Assert.Equal(ThemeMode.Dark, _sys.Mode);
        Assert.Equal("#9C7A3C", _sys.Accent.ToHex());
        Assert.Equal("dark-academia", _applier.ActiveThemeId);
    }

    [Fact]
    public void Baseline_is_captured_only_once_across_theme_switches()
    {
        _applier.Apply(T("dark-academia"));
        _applier.Apply(T("scifi-futurista"));
        _applier.Apply(T("nature-zen"));
        Assert.Equal(1, _sys.CaptureCount);

        // Restaurar volta ao Windows de ANTES do primeiro tema, não ao tema anterior.
        var r = _applier.Restore();
        Assert.False(r.AnyFailed);
        Assert.Equal(@"C:\Users\eu\Pictures\original.jpg", _sys.Wallpaper);
        Assert.Equal(ThemeMode.Light, _sys.Mode);
        Assert.Equal("#0078D4", _sys.Accent.ToHex());
        Assert.True(_sys.Transparency);
        Assert.False(_applier.HasBaseline);
        Assert.Null(_applier.ActiveThemeId);
    }

    [Fact]
    public void Failure_in_one_component_does_not_stop_the_others()
    {
        _sys.FailAccent = true;
        var r = _applier.Apply(T("cozy-cabana"));
        Assert.True(r.AnyFailed);
        Assert.Equal(ComponentStatus.Applied, r.Components.Single(c => c.Component == Components.Wallpaper).Status);
        Assert.Equal(ComponentStatus.Applied, r.Components.Single(c => c.Component == Components.Mode).Status);
        Assert.Equal(ComponentStatus.Failed, r.Components.Single(c => c.Component == Components.Accent).Status);
        Assert.Contains(_store.GetRecentChanges(20), c => !c.Success && c.Component == Components.Accent);
    }

    [Fact]
    public void Failed_restore_keeps_the_backup_for_another_try()
    {
        _applier.Apply(T("nature-zen"));
        _sys.FailWallpaperRestore = true;
        Assert.True(_applier.Restore().AnyFailed);
        Assert.True(_applier.HasBaseline);

        _sys.FailWallpaperRestore = false;
        Assert.False(_applier.Restore().AnyFailed);
        Assert.False(_applier.HasBaseline);
    }

    [Fact]
    public void Restore_without_changes_is_a_noop()
    {
        var r = _applier.Restore();
        Assert.Equal(ComponentStatus.Skipped, Assert.Single(r.Components).Status);
        Assert.Equal(0, _sys.CaptureCount);
    }

    [Fact]
    public void Baseline_survives_app_restart()
    {
        _applier.Apply(T("scifi-futurista"));
        var reopened = new ThemeApplier(_sys, _sys, new SqliteStateStore(Path.Combine(_tmp, "a.db")), Path.Combine(_tmp, "backup"));
        Assert.True(reopened.HasBaseline);
        Assert.Equal("scifi-futurista", reopened.ActiveThemeId);
        reopened.Restore();
        Assert.Equal(ThemeMode.Light, _sys.Mode);
    }
}

public class IntegrationFlowTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "atm-int-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(_tmp, true); } catch { } }

    [Fact]
    public void Integration_is_backed_up_once_applied_and_restored()
    {
        Directory.CreateDirectory(_tmp);
        var sys = new FakeSystem();
        var app = new FakeIntegration();
        var store = new SqliteStateStore(Path.Combine(_tmp, "a.db"));
        var enabled = true;
        var applier = new ThemeApplier(sys, sys, store, Path.Combine(_tmp, "b"), new[] { app }, _ => enabled);
        var themes = new ThemeRepository().LoadAll(new[] { new ThemeSource(ThemeRepositoryTests.RepoThemesDir(), true) }).Themes;

        applier.Apply(themes.Single(t => t.Id == "dark-academia"));
        applier.Apply(themes.Single(t => t.Id == "nature-zen"));
        Assert.Equal("nature-zen", app.Value);
        Assert.Equal(1, app.Captures);

        var r = applier.Restore();
        Assert.False(r.AnyFailed);
        Assert.Equal("original", app.Value);

        enabled = false;
        applier.Apply(themes.Single(t => t.Id == "scifi-futurista"));
        Assert.Equal("original", app.Value); // desativada pelo usuário: não toca
    }

    [Fact]
    public void Not_installed_app_is_skipped_without_backup()
    {
        Directory.CreateDirectory(_tmp);
        var sys = new FakeSystem();
        var app = new FakeIntegration { Installed = false };
        var applier = new ThemeApplier(sys, sys, new SqliteStateStore(Path.Combine(_tmp, "a.db")), Path.Combine(_tmp, "b"), new[] { app });
        var theme = new ThemeRepository().LoadAll(new[] { new ThemeSource(ThemeRepositoryTests.RepoThemesDir(), true) }).Themes.First();
        var r = applier.Apply(theme);
        Assert.Equal(ComponentStatus.Skipped, r.Components.Single(c => c.Component == "App Falso").Status);
        Assert.Equal(0, app.Captures);
    }

    [Fact]
    public void Focus_sessions_are_stored_and_filtered_by_date()
    {
        Directory.CreateDirectory(_tmp);
        var store = new SqliteStateStore(Path.Combine(_tmp, "f.db"));
        store.LogFocusSession(new FocusSession { StartedAt = DateTimeOffset.Now.AddDays(-10), Seconds = 600, Completed = true });
        store.LogFocusSession(new FocusSession { StartedAt = DateTimeOffset.Now.AddMinutes(-30), Seconds = 1500, Completed = true, ThemeId = "x" });
        var recent = store.GetFocusSessions(DateTimeOffset.Now.AddDays(-7));
        var s = Assert.Single(recent);
        Assert.Equal(1500, s.Seconds);
        Assert.Equal("x", s.ThemeId);
    }
}
