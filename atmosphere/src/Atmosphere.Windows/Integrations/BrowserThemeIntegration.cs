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
    }

    public string Folder => _folder;
    public string Id => "browsers";
    public string Name => "Chrome e Edge";
    public string Description => "Cores das abas e barra de ferramentas, e o papel de parede na nova aba. Reinicie o navegador para ver.";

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
        var installed = new[] { Browser.Chrome, Browser.Edge }.Where(b => IsInstalled(b) && IsThemeLoaded(b)).ToList();
        return installed.Count > 0
            ? (ComponentStatus.Applied, $"Tema atualizado em {string.Join(" e ", installed)}. Reinicie o navegador para ver.")
            : (ComponentStatus.Applied, "Tema gerado. Instale uma vez em Aplicativos → Instalar no navegador.");
    }

    public void Restore(string snapshot)
    {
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
    public bool IsThemeLoaded(Browser b)
    {
        try
        {
            var dir = UserDataDir(b);
            if (!Directory.Exists(dir)) return false;
            var needle = JsonSerializer.Serialize(_folder).Trim('"'); // caminho com barras escapadas como no JSON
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

    public string InstallState(Browser b) => $"{b}: {(IsThemeLoaded(b) ? "tema instalado" : "falta instalar")}";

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
