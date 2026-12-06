using Atmosphere.Core.Color;

namespace Atmosphere.Core.Models;

/// <summary>Um tema carregado do disco e validado.</summary>
public sealed class ThemePackage
{
    public ThemePackage(ThemeManifest manifest, string directory, bool isBuiltIn)
    {
        Manifest = manifest;
        Directory = directory;
        IsBuiltIn = isBuiltIn;
    }

    public ThemeManifest Manifest { get; }
    public string Directory { get; }
    public bool IsBuiltIn { get; }

    public string Id => Manifest.Id;
    public string Name => Manifest.Name;

    public string? WallpaperPath =>
        Manifest.Wallpaper is { File.Length: > 0 } w ? Path.GetFullPath(Path.Combine(Directory, w.File)) : null;

    public Rgb PaletteColor(Func<ThemePalette, string> selector, Rgb fallback) =>
        Rgb.TryParse(selector(Manifest.Palette), out var c) ? c : fallback;
}
