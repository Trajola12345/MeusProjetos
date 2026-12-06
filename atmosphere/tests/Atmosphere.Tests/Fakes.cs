using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;

namespace Atmosphere.Tests;

/// <summary>Simula o Windows em memória para testar a lógica de aplicar/restaurar.</summary>
public sealed class FakeSystem : IWallpaperService, IAppearanceService
{
    public string Wallpaper = @"C:\Users\eu\Pictures\original.jpg";
    public WallpaperFit Fit = WallpaperFit.Fill;
    public ThemeMode Mode = ThemeMode.Light;
    public Rgb Accent = Rgb.Parse("#0078D4");
    public bool Transparency = true;
    public int CaptureCount;
    public bool FailAccent;
    public bool FailWallpaperRestore;

    public WallpaperSnapshot Capture(string backupDirectory)
    {
        CaptureCount++;
        return new WallpaperSnapshot
        {
            Position = (int)Fit,
            Monitors = { new MonitorWallpaper { MonitorId = "m1", OriginalPath = Wallpaper } },
        };
    }

    public void Apply(string imagePath, WallpaperFit fit, Rgb? backgroundColor) { Wallpaper = imagePath; Fit = fit; }

    public void Restore(WallpaperSnapshot s)
    {
        if (FailWallpaperRestore) throw new IOException("disco indisponível");
        Wallpaper = s.Monitors[0].OriginalPath;
        Fit = (WallpaperFit)s.Position;
    }

    AppearanceSnapshot IAppearanceService.Capture() => new()
    {
        Values =
        {
            new RegistryValueSnapshot { Name = "Mode", Exists = true, Data = ((int)Mode).ToString() },
            new RegistryValueSnapshot { Name = "Accent", Exists = true, Data = Accent.ToHex() },
            new RegistryValueSnapshot { Name = "Transparency", Exists = true, Data = Transparency.ToString() },
        },
    };

    public void ApplyMode(ThemeMode mode) => Mode = mode;

    public void ApplyAccent(Rgb accent, bool? onStartAndTaskbar, bool? onTitleBars)
    {
        if (FailAccent) throw new UnauthorizedAccessException("acesso negado");
        Accent = accent;
    }

    public void ApplyTransparency(bool enabled) => Transparency = enabled;

    public void Restore(AppearanceSnapshot s)
    {
        Mode = (ThemeMode)int.Parse(s.Values.Single(v => v.Name == "Mode").Data!);
        Accent = Rgb.Parse(s.Values.Single(v => v.Name == "Accent").Data!);
        Transparency = bool.Parse(s.Values.Single(v => v.Name == "Transparency").Data!);
    }
}

public sealed class FakeIntegration : Atmosphere.Core.Abstractions.IAppIntegration
{
    public string Value = "original";
    public bool Installed = true;
    public int Captures;
    public string Id => "fake";
    public string Name => "App Falso";
    public string Description => "";
    public Atmosphere.Core.Abstractions.IntegrationDetection Detect() => new(Installed, "");
    public bool AppliesTo(ThemePackage theme) => true;
    public string Capture() { Captures++; return Value; }
    public (ComponentStatus Status, string Message) Apply(ThemePackage theme) { Value = theme.Id; return (ComponentStatus.Applied, "ok"); }
    public void Restore(string snapshot) => Value = snapshot;
}
