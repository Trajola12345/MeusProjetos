using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Atmosphere.App.Services;
using Atmosphere.Core.Audio;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;
using Atmosphere.Core.Themes;

namespace Atmosphere.App.ViewModels;

public sealed record Choice(string Value, string Label);

public sealed class ColorFieldViewModel : ObservableObject
{
    private Rgb _color;
    public ColorFieldViewModel(string label, string hex, string fallback, Action changed)
    {
        Label = label;
        _color = Rgb.TryParse(hex, out var c) ? c : Rgb.Parse(fallback);
        _changed = changed;
        PickCommand = new RelayCommand(Pick);
    }
    private readonly Action _changed;

    public string Label { get; }
    public ICommand PickCommand { get; }
    public Rgb Color { get => _color; set { if (Set(ref _color, value)) { OnPropertyChanged(nameof(Hex)); OnPropertyChanged(nameof(Brush)); _changed(); } } }
    public string Hex { get => _color.ToHex(); set { if (Rgb.TryParse(value, out var c)) Color = c; else OnPropertyChanged(); } }
    public Brush Brush { get { var b = new SolidColorBrush(UiPalette.ToColor(_color)); b.Freeze(); return b; } }

    private void Pick()
    {
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = System.Drawing.Color.FromArgb(_color.R, _color.G, _color.B),
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            Color = new Rgb(dlg.Color.R, dlg.Color.G, dlg.Color.B);
    }
}

public sealed class EditorSoundViewModel : ObservableObject
{
    private bool _on;
    private double _volume;
    public EditorSoundViewModel(string id, string label, bool on, double volume) { Id = id; Label = label; _on = on; _volume = volume; }
    public string Id { get; }
    public string Label { get; }
    public bool On { get => _on; set => Set(ref _on, value); }
    public double Volume { get => _volume; set { if (Set(ref _volume, Math.Clamp(value, 0, 1)) && !_on && value > 0) On = true; } }
}

/// <summary>Cria ou edita um tema do usuário. Temas incluídos são duplicados antes de editar.</summary>
public sealed class ThemeEditorViewModel : ObservableObject
{
    private readonly string _userThemesDirectory;
    private readonly IReadOnlyCollection<string> _takenIds;
    private readonly ThemePackage? _editing;   // tema do usuário sendo editado (null = novo)
    private readonly ThemeManifest _base;
    private string _name, _description;
    private string? _imagePath;
    private ImageSource? _preview;
    private Choice _fit, _mode, _office;
    private string _vscode;
    private bool _browsers, _accentOnTaskbar, _accentOnTitleBars, _transparency;
    private string? _error;

    public ThemeEditorViewModel(string userThemesDirectory, IReadOnlyCollection<string> takenIds, ThemePackage? source)
    {
        _userThemesDirectory = userThemesDirectory;
        _takenIds = takenIds;
        _editing = source != null && !source.IsBuiltIn ? source : null;
        _base = source != null ? Clone(source.Manifest) : NewManifest();
        _sourceDir = source?.Directory;
        var m = _base;

        Title = _editing != null ? Loc.T("Editar tema") : source != null ? Loc.F("Novo tema a partir de \"{0}\"", source.Name) : Loc.T("Criar tema");
        _name = source == null ? "" : _editing != null ? m.Name : m.Name + Loc.T(" (meu)");
        _description = m.Description;
        if (source != null && m.Wallpaper != null)
        {
            var p = Path.Combine(source.Directory, m.Wallpaper.File);
            if (File.Exists(p)) _imagePath = p;
        }
        _preview = LoadPreview(_imagePath);

        _fit = FitOptions.FirstOrDefault(f => string.Equals(f.Value, m.Wallpaper?.Fit, StringComparison.OrdinalIgnoreCase)) ?? FitOptions[0];
        _mode = ModeOptions.FirstOrDefault(f => string.Equals(f.Value, m.Windows?.Mode, StringComparison.OrdinalIgnoreCase)) ?? ModeOptions[0];
        _office = OfficeOptions.FirstOrDefault(f => f.Value == (m.Apps?.Office?.Theme ?? "")) ?? OfficeOptions[0];
        _vscode = m.Apps?.Vscode?.ColorTheme ?? "";
        var anim = Atmosphere.Core.Animation.ThemeAnimation.From(m);
        _animation = AnimationOptions.FirstOrDefault(a => a.Value == Atmosphere.Core.Animation.ThemeAnimation.Id(anim.Effect)) ?? AnimationOptions[0];
        _browsers = m.Apps?.Browsers?.Enabled ?? true;
        _accentOnTaskbar = m.Windows?.AccentOnStartAndTaskbar ?? true;
        _accentOnTitleBars = m.Windows?.AccentOnTitleBars ?? true;
        _transparency = m.Windows?.Transparency ?? true;

        void Changed() => OnPropertyChanged(nameof(PreviewText));
        var pal = m.Palette;
        Background = new ColorFieldViewModel(Loc.T("Fundo"), pal.Background, "#16181D", Changed);
        Surface = new ColorFieldViewModel(Loc.T("Superfície"), pal.Surface, "#20232A", Changed);
        Primary = new ColorFieldViewModel(Loc.T("Principal"), pal.Primary, "#4B5563", Changed);
        Accent = new ColorFieldViewModel(Loc.T("Destaque do app"), pal.Accent, "#7C9CBF", Changed);
        Text = new ColorFieldViewModel(Loc.T("Texto"), pal.Text, "#EDEDED", Changed);
        TextMuted = new ColorFieldViewModel(Loc.T("Texto secundário"), pal.TextMuted, "#A0A4AB", Changed);
        WindowsAccent = new ColorFieldViewModel(Loc.T("Cor de destaque do Windows"), m.Windows?.AccentColor ?? pal.Accent, "#7C9CBF", Changed);
        Colors = new[] { Background, Surface, Primary, Accent, Text, TextMuted };

        var amb = m.Audio?.Ambience ?? new List<AmbienceSpec>();
        foreach (var s in SoundCatalog.BuiltIn)
        {
            var a = amb.FirstOrDefault(x => string.Equals(x.Sound, s.Id, StringComparison.OrdinalIgnoreCase));
            Sounds.Add(new EditorSoundViewModel(s.Id, Loc.T(s.Label), a != null, a?.Volume ?? 0.4));
        }

        ChooseImageCommand = new RelayCommand(ChooseImage);
        SuggestColorsCommand = new RelayCommand(SuggestColors, () => _imagePath != null);
    }

    public string Title { get; }
    public IReadOnlyList<ColorFieldViewModel> Colors { get; }
    public ColorFieldViewModel Background { get; }
    public ColorFieldViewModel Surface { get; }
    public ColorFieldViewModel Primary { get; }
    public ColorFieldViewModel Accent { get; }
    public ColorFieldViewModel Text { get; }
    public ColorFieldViewModel TextMuted { get; }
    public ColorFieldViewModel WindowsAccent { get; }
    public ObservableCollection<EditorSoundViewModel> Sounds { get; } = new();

    public ICommand ChooseImageCommand { get; }
    public ICommand SuggestColorsCommand { get; }

    public static IReadOnlyList<Choice> FitOptions { get; } = new Choice[]
    {
        new("fill", Loc.T("Preencher")), new("fit", Loc.T("Ajustar")), new("stretch", Loc.T("Esticar")), new("center", Loc.T("Centralizar")), new("tile", Loc.T("Lado a lado")), new("span", Loc.T("Estender (vários monitores)")),
    };
    public static IReadOnlyList<Choice> ModeOptions { get; } = new Choice[] { new("dark", Loc.T("Escuro")), new("light", Loc.T("Claro")), new("keep", Loc.T("Não alterar")) };
    public static IReadOnlyList<Choice> OfficeOptions { get; } = new Choice[]
    {
        new("", Loc.T("Não alterar")), new("black", Loc.T("Preto")), new("darkGray", Loc.T("Cinza-escuro")), new("colorful", Loc.T("Colorido")), new("white", Loc.T("Branco")), new("system", Loc.T("Seguir o Windows")),
    };
    public static IReadOnlyList<string> VsCodeThemes { get; } = new[]
    {
        "Default Dark Modern", "Default Light Modern", "Dark+", "Light+", "Abyss", "Kimbie Dark", "Monokai", "Monokai Dimmed",
        "Quiet Light", "Red", "Solarized Dark", "Solarized Light", "Tomorrow Night Blue",
    };

    public string Name { get => _name; set { Set(ref _name, value); OnPropertyChanged(nameof(PreviewText)); } }
    public string Description { get => _description; set => Set(ref _description, value); }
    public ImageSource? Preview { get => _preview; private set => Set(ref _preview, value); }
    public string ImageLabel => _imagePath == null ? Loc.T("Nenhuma imagem (o papel de parede atual será mantido)") : Path.GetFileName(_imagePath);
    public Choice Fit { get => _fit; set { if (value != null) Set(ref _fit, value); } }
    public static IReadOnlyList<Choice> AnimationOptions { get; } = new Choice[]
    {
        new("none", Loc.T("Sem animação")), new("rain", Loc.T("Chuva")), new("storm", Loc.T("Tempestade com relâmpagos")),
        new("snow", Loc.T("Neve")), new("stars", Loc.T("Estrelas")), new("fireflies", Loc.T("Vaga-lumes")), new("bubbles", Loc.T("Bolhas")),
        new("petals", Loc.T("Pétalas")), new("leaves", Loc.T("Folhas de outono")), new("dust", Loc.T("Poeira dourada")), new("sparkles", Loc.T("Brilhos")),
    };
    private Choice _animation = null!;
    public Choice Animation { get => _animation; set { if (value != null) Set(ref _animation, value); } }

    public Choice Mode { get => _mode; set { if (value != null) Set(ref _mode, value); } }
    public Choice Office { get => _office; set { if (value != null) Set(ref _office, value); } }
    public string VsCode { get => _vscode; set => Set(ref _vscode, value ?? ""); }
    public bool Browsers { get => _browsers; set => Set(ref _browsers, value); }
    public bool AccentOnTaskbar { get => _accentOnTaskbar; set => Set(ref _accentOnTaskbar, value); }
    public bool AccentOnTitleBars { get => _accentOnTitleBars; set => Set(ref _accentOnTitleBars, value); }
    public bool Transparency { get => _transparency; set => Set(ref _transparency, value); }
    public string PreviewText => string.IsNullOrWhiteSpace(_name) ? Loc.T("Seu tema") : _name;
    public string? Error { get => _error; private set => Set(ref _error, value); }

    /// <summary>Id do tema salvo (preenchido por <see cref="Save"/>).</summary>
    public string? SavedId { get; private set; }

    private void ChooseImage()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = Loc.T("Escolha a imagem do papel de parede"),
            Filter = Loc.T("Imagens (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"),
        };
        if (dlg.ShowDialog() != true) return;
        var preview = LoadPreview(dlg.FileName);
        if (preview == null) { Error = Loc.T("Não consegui abrir essa imagem."); return; }
        _imagePath = dlg.FileName;
        Preview = preview;
        OnPropertyChanged(nameof(ImageLabel));
        Error = null;
        SuggestColors(); // começa com cores que combinam; o usuário ajusta depois
    }

    private void SuggestColors()
    {
        if (_imagePath == null) return;
        try
        {
            var p = PaletteExtractor.Suggest(SamplePixels(_imagePath));
            Background.Color = p.Background; Surface.Color = p.Surface; Primary.Color = p.Primary;
            Accent.Color = p.Accent; Text.Color = p.Text; TextMuted.Color = p.TextMuted; WindowsAccent.Color = p.WindowsAccent;
            Mode = ModeOptions.First(m => m.Value == (p.IsDark ? "dark" : "light"));
        }
        catch (Exception ex) { Error = Loc.T("Não consegui ler as cores da imagem: ") + ex.Message; }
    }

    /// <summary>Reduz a imagem para 64 px de largura e devolve os pixels em RGB.</summary>
    private static byte[] SamplePixels(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit(); bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache; bmp.UriSource = new Uri(path); bmp.DecodePixelWidth = 64; bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit();
        var rgb = new FormatConvertedBitmap(bmp, PixelFormats.Rgb24, null, 0);
        var stride = rgb.PixelWidth * 3;
        var data = new byte[stride * rgb.PixelHeight];
        rgb.CopyPixels(data, stride, 0);
        return data;
    }

    private static ImageSource? LoadPreview(string? path)
    {
        if (path == null) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit(); bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache; bmp.UriSource = new Uri(path); bmp.DecodePixelWidth = 720; bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    /// <summary>Grava o tema na pasta "Meus temas". Retorna false e preenche Error se algo estiver errado.</summary>
    public bool Save()
    {
        Error = null;
        if (string.IsNullOrWhiteSpace(Name)) { Error = Loc.T("Dê um nome ao tema."); return false; }

        var id = _editing?.Id ?? ThemeIds.FromName(Name, _takenIds);
        var dir = _editing?.Directory ?? Path.Combine(_userThemesDirectory, id);
        var m = _base;
        m.Id = id;
        m.Name = Name.Trim();
        m.Description = Description?.Trim() ?? "";
        m.Author = string.IsNullOrWhiteSpace(m.Author) || _editing == null ? Loc.T("Você") : m.Author;
        m.Palette = new ThemePalette
        {
            Background = Background.Hex, Surface = Surface.Hex, Primary = Primary.Hex, Accent = Accent.Hex,
            Text = Text.Hex, TextMuted = TextMuted.Hex, Extra = m.Palette?.Extra ?? new(),
        };
        m.Windows = new WindowsAppearanceSpec
        {
            Mode = Mode.Value, AccentColor = WindowsAccent.Hex,
            AccentOnStartAndTaskbar = AccentOnTaskbar, AccentOnTitleBars = AccentOnTitleBars, Transparency = Transparency,
        };
        var files = m.Audio?.Ambience.Where(a => a.File != null).ToList() ?? new();
        m.Audio = new ThemeAudioSpec
        {
            Ambience = Sounds.Where(s => s.On).Select(s => new AmbienceSpec { Sound = s.Id, Volume = Math.Round(s.Volume, 2) }).Concat(files).ToList(),
        };
        m.Extensions ??= new();
        if (Animation.Value == "none") m.Extensions.Remove("animation");
        else
        {
            var old = Atmosphere.Core.Animation.ThemeAnimation.From(m);
            var spec = new System.Text.Json.Nodes.JsonObject { ["effect"] = Animation.Value, ["intensity"] = old.Effect == Atmosphere.Core.Animation.WallpaperEffect.None ? 0.5 : old.Intensity };
            if (old.Color is { } oc && old.Effect.ToString().Equals(Animation.Value, StringComparison.OrdinalIgnoreCase)) spec["color"] = oc.ToHex();
            m.Extensions["animation"] = System.Text.Json.JsonSerializer.SerializeToElement(spec);
        }
        m.Apps = new ThemeAppsSpec
        {
            Office = Office.Value == "" ? null : new OfficeSpec { Theme = Office.Value },
            Browsers = new BrowserSpec { Enabled = Browsers },
            Vscode = string.IsNullOrWhiteSpace(VsCode) ? null : new VsCodeSpec { ColorTheme = VsCode.Trim() },
        };

        // Monta tudo numa pasta temporária, valida, e só então substitui.
        var temp = Path.Combine(_userThemesDirectory, ".tmp-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(temp);
            if (_editing != null) ThemeArchive.CopyDirectory(_editing.Directory, temp);
            else
            {
                // Sons próprios (arquivos) do tema de origem vêm junto.
                foreach (var f in files)
                {
                    var src = SourceFile(f.File!);
                    if (src == null) continue;
                    var dst = Path.Combine(temp, f.File!);
                    Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                    File.Copy(src, dst, true);
                }
            }

            if (_imagePath != null)
            {
                var name = "wallpaper" + Path.GetExtension(_imagePath).ToLowerInvariant();
                var dst = Path.Combine(temp, name);
                if (!string.Equals(Path.GetFullPath(_imagePath), Path.GetFullPath(Path.Combine(dir, name)), StringComparison.OrdinalIgnoreCase) || _editing == null)
                {
                    // Remove imagens antigas com outro formato.
                    foreach (var old in Directory.GetFiles(temp, "wallpaper.*")) File.Delete(old);
                    File.Copy(_imagePath, dst, true);
                }
                m.Wallpaper = new WallpaperSpec { File = name, Fit = Fit.Value, BackgroundColor = Background.Hex };
            }
            else m.Wallpaper = null;

            var problems = ThemeRepository.Validate(m, temp);
            if (problems.Count > 0) { Error = string.Join(" ", problems); return false; }
            ThemeArchive.WriteManifest(m, temp);

            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.Move(temp, dir);
            SavedId = id;
            Log.Write($"Tema salvo pelo editor: {id}");
            return true;
        }
        catch (Exception ex)
        {
            Error = Loc.T("Não foi possível salvar: ") + ex.Message;
            Log.Write("Editor de tema", ex);
            return false;
        }
        finally { try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { } }
    }

    private readonly string? _sourceDir;
    private string? SourceFile(string relative) => _sourceDir == null ? null : File.Exists(Path.Combine(_sourceDir, relative)) ? Path.Combine(_sourceDir, relative) : null;

    private static ThemeManifest NewManifest() => new()
    {
        Palette = new ThemePalette(),
        Windows = new WindowsAppearanceSpec { Mode = "dark" },
        Tags = new List<string> { Loc.T("meu tema") },
    };

    private static ThemeManifest Clone(ThemeManifest m) =>
        JsonSerializer.Deserialize<ThemeManifest>(JsonSerializer.Serialize(m, ThemeRepository.JsonOptions), ThemeRepository.JsonOptions)!;
}
