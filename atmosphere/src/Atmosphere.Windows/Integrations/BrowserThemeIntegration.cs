using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media.Imaging;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;
using Microsoft.Win32;

namespace Atmosphere.Windows.Integrations;

public enum Browser { Chrome, Edge }

/// <summary>
/// Google Chrome e Microsoft Edge: o Atmosphere gera um tema de navegador (formato oficial de "theme" de
/// extensões Chrome) com as cores da paleta e o papel de parede na página de nova aba.
/// O usuário instala UMA vez ("Carregar sem compactação"); depois, a cada troca de ambiente, o Atmosphere
/// reescreve a pasta e o navegador mostra o novo tema ao ser reiniciado.
/// Os navegadores não permitem instalar temas silenciosamente, por segurança.
/// </summary>
public sealed class BrowserThemeIntegration : IAppIntegration
{
    private readonly string _folder;
    private int _version;

    public BrowserThemeIntegration(string dataDirectory)
    {
        _folder = Path.Combine(dataDirectory, "BrowserTheme");
        NewTab = new BrowserNewTab(dataDirectory);
    }

    public string Folder => _folder;
    /// <summary>Extensão opcional de nova aba, que muda na hora (sem reiniciar o navegador).</summary>
    public BrowserNewTab NewTab { get; }
    /// <summary>"pt" ou "en": idioma dos textos gravados para o navegador.</summary>
    public string Language { get; set; } = "pt";
    /// <summary>Nome do tema no idioma da interface (padrão: nome original).</summary>
    public Func<ThemePackage, string>? DisplayName { get; set; }
    public string Id => "browsers";
    public string Name => "Chrome e Edge";
    public string Description => "Cores das abas e da barra (mudam ao reiniciar o navegador) e uma nova aba com o ambiente, que muda na hora.";

    public IntegrationDetection Detect()
    {
        var found = new List<string>();
        if (IsInstalled(Browser.Chrome)) found.Add(InstallState(Browser.Chrome));
        if (IsInstalled(Browser.Edge)) found.Add(InstallState(Browser.Edge));
        return found.Count == 0
            ? new IntegrationDetection(false, "Chrome e Edge não encontrados")
            : new IntegrationDetection(true, string.Join(" · ", found));
    }

    public bool AppliesTo(ThemePackage theme) => theme.Manifest.Apps?.Browsers is not { Enabled: false };

    public string Capture() => "{}"; // o estado do navegador não é nosso; restaurar = tema neutro

    public (ComponentStatus Status, string Message) Apply(ThemePackage theme)
    {
        Write(theme);
        var browsers = new[] { Browser.Chrome, Browser.Edge }.Where(IsInstalled).ToList();
        var newTab = browsers.Any(b => IsLoaded(b, NewTab.Folder));
        var colors = browsers.Any(b => IsLoaded(b, _folder));
        return (colors, newTab) switch
        {
            (_, true) => (ComponentStatus.Applied, "Nova aba atualizada na hora. As cores das abas mudam ao reiniciar o navegador."),
            (true, false) => (ComponentStatus.Applied, "Tema atualizado. Reinicie o navegador para ver (ou instale a Nova aba para ver na hora)."),
            _ => (ComponentStatus.Applied, "Tema gerado. Instale uma vez em Aplicativos → Instalar no navegador."),
        };
    }

    public void Restore(string snapshot)
    {
        TryNewTab(() => NewTab.WriteState(new BrowserNewTab.State(null, "#1E1F22", "#2B2D31", "#EDEDED", "#A0A4AB", "#7C9CBF", null, Language)));
        // Tema sem cores = aparência padrão do navegador.
        WriteManifest(new JsonObject
        {
            ["manifest_version"] = 3,
            ["name"] = "Atmosphere (padrão)",
            ["version"] = NextVersion(),
            ["description"] = "Tema neutro. Você pode remover esta extensão em chrome://extensions ou edge://extensions.",
            ["theme"] = new JsonObject { ["colors"] = new JsonObject() },
        }, imagePath: null);
    }

    /// <summary>Gera a pasta da extensão com o tema atual (ou neutro se ainda não existir).</summary>
    public void EnsureFolder()
    {
        if (!File.Exists(Path.Combine(_folder, "manifest.json"))) Restore("{}");
        TryNewTab(() => NewTab.EnsureFiles(Language));
    }

    private static void TryNewTab(Action a)
    {
        // A nova aba é um extra: uma falha nela nunca impede o tema principal.
        try { a(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException) { }
    }

    public void Write(ThemePackage theme)
    {
        var p = theme.Manifest.Palette;
        Rgb C(string hex, string fb) => Rgb.TryParse(hex, out var c) ? c : Rgb.Parse(fb);
        var bg = C(p.Background, "#202020");
        var surface = C(p.Surface, "#2A2A2A");
        var text = C(p.Text, "#EEEEEE");
        var muted = C(p.TextMuted, "#AAAAAA");
        var accent = C(p.Accent, "#7C9CBF");
        JsonArray A(Rgb c) => new(c.R, c.G, c.B);

        var colors = new JsonObject
        {
            ["frame"] = A(bg),
            ["frame_inactive"] = A(bg.ShiftLightness(bg.RelativeLuminance() > 0.5 ? -0.05 : 0.04)),
            ["toolbar"] = A(surface),
            ["tab_text"] = A(text),
            ["tab_background_text"] = A(muted),
            ["bookmark_text"] = A(text),
            ["toolbar_text"] = A(text),
            ["toolbar_button_icon"] = A(text),
            ["omnibox_background"] = A(bg),
            ["omnibox_text"] = A(text),
            ["ntp_background"] = A(bg),
            ["ntp_text"] = A(text),
            ["ntp_link"] = A(accent),
            ["button_background"] = A(surface),
        };
        var themeObj = new JsonObject
        {
            ["colors"] = colors,
            ["properties"] = new JsonObject { ["ntp_background_alignment"] = "center", ["ntp_background_repeat"] = "no-repeat" },
        };
        var hasImage = theme.WallpaperPath != null && File.Exists(theme.WallpaperPath);
        if (hasImage) themeObj["images"] = new JsonObject { ["theme_ntp_background"] = "images/ntp.png" };

        TryNewTab(() =>
        {
            NewTab.EnsureFiles(Language);
            NewTab.WriteState(new BrowserNewTab.State(DisplayName?.Invoke(theme) ?? theme.Name, bg.ToHex(), surface.ToHex(), text.ToHex(),
                muted.ToHex(), accent.ToHex(), hasImage ? theme.WallpaperPath : null, Language));
        });

        WriteManifest(new JsonObject
        {
            ["manifest_version"] = 3,
            ["name"] = $"Atmosphere — {theme.Name}",
            ["version"] = NextVersion(),
            ["description"] = "Tema gerado pelo Atmosphere a partir do ambiente ativo.",
            ["theme"] = themeObj,
        }, hasImage ? theme.WallpaperPath : null);
    }

    private void WriteManifest(JsonObject manifest, string? imagePath)
    {
        Directory.CreateDirectory(Path.Combine(_folder, "images"));
        var ntp = Path.Combine(_folder, "images", "ntp.png");
        if (imagePath != null) SavePng(imagePath, ntp, 1920);
        else if (File.Exists(ntp)) File.Delete(ntp);
        File.WriteAllText(Path.Combine(_folder, "manifest.json"), manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    private string NextVersion()
    {
        // Versão crescente para o navegador perceber a mudança.
        _version = Math.Max(_version + 1, (int)(DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalMinutes % 60000);
        return $"1.0.{_version}";
    }

    private static void SavePng(string source, string target, int maxWidth)
    {
        var img = new BitmapImage();
        img.BeginInit();
        img.UriSource = new Uri(source);
        img.DecodePixelWidth = maxWidth; // as imagens precisam ser PNG para o Chrome
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.EndInit();
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(img));
        using var fs = File.Create(target);
        enc.Save(fs);
    }

    // ----- Instalação assistida -----

    public static bool IsInstalled(Browser b) => Directory.Exists(UserDataDir(b)) || ExePath(b) != null;

    private static string UserDataDir(Browser b) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        b == Browser.Chrome ? @"Google\Chrome\User Data" : @"Microsoft\Edge\User Data");

    public static string? ExePath(Browser b)
    {
        var exe = b == Browser.Chrome ? "chrome.exe" : "msedge.exe";
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var k = root.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\App Paths\{exe}");
            if (k?.GetValue(null) is string p && File.Exists(p.Trim('"'))) return p.Trim('"');
        }
        return null;
    }

    /// <summary>O tema do Atmosphere já foi carregado neste navegador (em algum perfil)?</summary>
    public bool IsThemeLoaded(Browser b) => IsLoaded(b, _folder);

    public bool IsNewTabLoaded(Browser b) => IsLoaded(b, NewTab.Folder);

    private static bool IsLoaded(Browser b, string folder)
    {
        try
        {
            var dir = UserDataDir(b);
            if (!Directory.Exists(dir)) return false;
            var needle = JsonSerializer.Serialize(folder).Trim('"'); // caminho com barras escapadas como no JSON
            foreach (var profile in Directory.EnumerateDirectories(dir).Where(d => Path.GetFileName(d) is "Default" || Path.GetFileName(d).StartsWith("Profile ")))
                foreach (var file in new[] { "Secure Preferences", "Preferences" })
                {
                    var path = Path.Combine(profile, file);
                    if (File.Exists(path) && File.ReadAllText(path).Contains(needle, StringComparison.OrdinalIgnoreCase)) return true;
                }
        }
        catch { }
        return false;
    }

    public string InstallState(Browser b) => Language == "en"
        ? $"{b}: {(IsThemeLoaded(b) ? "theme installed" : "not installed yet")}{(IsNewTabLoaded(b) ? " + new tab" : "")}"
        : $"{b}: {(IsThemeLoaded(b) ? "tema instalado" : "falta instalar")}{(IsNewTabLoaded(b) ? " + nova aba" : "")}";

    /// <summary>Endereço da página de extensões (o usuário cola na barra de endereço).</summary>
    public static string ExtensionsAddress(Browser b) => b == Browser.Chrome ? "chrome://extensions" : "edge://extensions";

    /// <summary>
    /// Abre o navegador numa janela nova. O Chrome (e o Edge) ignoram endereços chrome:// / edge:// passados pela
    /// linha de comando, por segurança; por isso o app mostra o endereço para o usuário colar.
    /// </summary>
    public static bool OpenBrowser(Browser b)
    {
        var exe = ExePath(b);
        if (exe == null) return false;
        Process.Start(new ProcessStartInfo(exe, "--new-window") { UseShellExecute = false });
        return true;
    }
}
