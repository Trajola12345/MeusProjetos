namespace Atmosphere.Core.Models;

/// <summary>Mesma numeração de DESKTOP_WALLPAPER_POSITION do Windows.</summary>
public enum WallpaperFit
{
    Center = 0,
    Tile = 1,
    Stretch = 2,
    Fit = 3,
    Fill = 4,
    Span = 5,
}

public static class WallpaperFitParser
{
    public static bool TryParse(string? value, out WallpaperFit fit) =>
        Enum.TryParse(value?.Trim(), ignoreCase: true, out fit) && Enum.IsDefined(fit);
}

public enum ThemeMode { Keep, Dark, Light }

public static class ThemeModeParser
{
    public static bool TryParse(string? value, out ThemeMode mode) =>
        Enum.TryParse(string.IsNullOrWhiteSpace(value) ? "keep" : value.Trim(), ignoreCase: true, out mode) && Enum.IsDefined(mode);
}
