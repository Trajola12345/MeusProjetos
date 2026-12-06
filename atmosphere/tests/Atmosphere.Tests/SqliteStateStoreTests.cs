using Atmosphere.Core.Models;
using Atmosphere.Core.Services;
using Atmosphere.Data;

namespace Atmosphere.Tests;

public class SqliteStateStoreTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), $"atm-{Guid.NewGuid():N}.db");
    public void Dispose() { try { File.Delete(_db); } catch { } }

    [Fact]
    public void Settings_round_trip_and_delete()
    {
        var s = new SqliteStateStore(_db);
        Assert.Null(s.GetSetting("x"));
        s.SetSetting("x", "1");
        s.SetSetting("x", "2");
        Assert.Equal("2", new SqliteStateStore(_db).GetSetting("x"));
        s.SetSetting("x", null);
        Assert.Null(s.GetSetting("x"));
    }

    [Fact]
    public void Typed_settings_have_safe_defaults()
    {
        var settings = new AppSettings(new SqliteStateStore(_db));
        Assert.True(settings.ConfirmBeforeApply);
        Assert.True(settings.CloseToTray);
        settings.ConfirmBeforeApply = false;
        Assert.False(new AppSettings(new SqliteStateStore(_db)).ConfirmBeforeApply);
    }

    [Fact]
    public void Baseline_round_trip_keeps_registry_values()
    {
        var s = new SqliteStateStore(_db);
        s.SaveBaseline(new SystemSnapshot
        {
            Wallpaper = new WallpaperSnapshot { Position = 3, BackgroundColor = 0x00112233, Monitors = { new MonitorWallpaper { MonitorId = "m", OriginalPath = "a.jpg", BackupPath = "b.jpg" } } },
            Appearance = new AppearanceSnapshot { Values = { new RegistryValueSnapshot { KeyPath = "k", Name = "AccentPalette", Exists = true, Kind = "Binary", Data = "AAEC" } } },
        });
        var b = new SqliteStateStore(_db).GetBaseline()!;
        Assert.Equal(3, b.Wallpaper!.Position);
        Assert.Equal(0x00112233u, b.Wallpaper.BackgroundColor);
        Assert.Equal("b.jpg", b.Wallpaper.Monitors[0].BackupPath);
        Assert.Equal("AAEC", b.Appearance!.Values[0].Data);
        s.ClearBaseline();
        Assert.Null(s.GetBaseline());
    }

    [Fact]
    public void Change_log_returns_newest_first()
    {
        var s = new SqliteStateStore(_db);
        for (var i = 0; i < 5; i++) s.LogChange(new ChangeRecord { Operation = "apply", Component = $"c{i}", Success = i % 2 == 0, Message = "m" });
        var log = s.GetRecentChanges(3);
        Assert.Equal(new[] { "c4", "c3", "c2" }, log.Select(l => l.Component));
        Assert.False(log[1].Success);
    }
}
