using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atmosphere.App.Services;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;

namespace Atmosphere.App.ViewModels;

public sealed class ThemeCardViewModel : ObservableObject
{
    private ImageSource? _thumbnail, _preview;
    private bool _isActive, _isSelected;

    public ThemeCardViewModel(ThemePackage package)
    {
        Package = package;
        Swatches = new[] { package.Manifest.Palette.Background, package.Manifest.Palette.Primary, package.Manifest.Palette.Accent, package.Manifest.Palette.Text }
            .Concat(package.Manifest.Palette.Extra)
            .Select(h => Rgb.TryParse(h, out var c) ? new SolidColorBrush(UiPalette.ToColor(c)) : null)
            .Where(b => b != null)
            .Select(b => { b!.Freeze(); return (Brush)b; })
            .Take(6)
            .ToList();

        var w = package.Manifest.Windows;
        var parts = new List<string>();
        if (package.WallpaperPath != null) parts.Add(Loc.T("papel de parede"));
        if (w != null && ThemeModeParser.TryParse(w.Mode, out var m) && m != ThemeMode.Keep) parts.Add(m == ThemeMode.Dark ? Loc.T("modo escuro") : Loc.T("modo claro"));
        if (w?.AccentColor != null) parts.Add(Loc.F("destaque {0}", w.AccentColor.ToUpperInvariant()));
        Changes = parts.Count == 0 ? Loc.T("Não altera o Windows") : Loc.T("Altera: ") + string.Join(" · ", parts);
    }

    public ThemePackage Package { get; }
    public string Id => Package.Id;
    public string Name => Loc.ThemeText(Package.Manifest, "name", Package.Name);
    public string Description => Loc.ThemeText(Package.Manifest, "description", Package.Manifest.Description ?? "");
    public string Origin => Package.IsBuiltIn ? Loc.T("Incluído") : Loc.T("Seu tema");
    public string Changes { get; }
    public IReadOnlyList<Brush> Swatches { get; }

    public ImageSource? Thumbnail => _thumbnail ??= LoadImage(480);
    public ImageSource? Preview => _preview ??= LoadImage(1600);

    public bool IsActive { get => _isActive; set => Set(ref _isActive, value); }
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    private ImageSource? LoadImage(int width)
    {
        var path = Package.WallpaperPath;
        if (path == null || !File.Exists(path)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri(path);
            bmp.DecodePixelWidth = width;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.IgnoreImageCache; // o editor pode trocar a imagem no mesmo caminho
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex)
        {
            Log.Write($"Falha ao carregar imagem {path}", ex);
            return null;
        }
    }
}

public sealed class StatusItemViewModel
{
    public StatusItemViewModel(string component, string state, string detail, string glyph, bool isProblem)
    {
        Component = Loc.T(component);
        State = state;
        Detail = Loc.T(detail);
        Glyph = glyph;
        IsProblem = isProblem;
    }

    public string Component { get; }
    public string State { get; }
    public string Detail { get; }
    /// <summary>Glifo da fonte Segoe Fluent Icons / MDL2.</summary>
    public string Glyph { get; }
    public bool IsProblem { get; }
}

public sealed class ChangeItemViewModel
{
    public ChangeItemViewModel(ChangeRecord r, string? themeName)
    {
        When = r.At.LocalDateTime.ToString("dd/MM HH:mm:ss");
        What = r.Operation switch
        {
            "apply" => Loc.F("Aplicar {0}", themeName ?? r.ThemeId),
            "restore" => Loc.T("Restaurar original"),
            "backup" => Loc.T("Backup"),
            _ => r.Operation,
        };
        Component = r.Component;
        Message = r.Message;
        Success = r.Success;
    }

    public string When { get; }
    public string What { get; }
    public string Component { get; }
    public string Message { get; }
    public bool Success { get; }
    public string Glyph => Success ? "" : "";
}
