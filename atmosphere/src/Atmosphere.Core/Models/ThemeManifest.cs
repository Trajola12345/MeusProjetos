using System.Text.Json;
using System.Text.Json.Serialization;

namespace Atmosphere.Core.Models;

/// <summary>
/// Conteúdo do arquivo theme.json de um pacote de tema (schemaVersion 1).
/// Seções ainda não usadas nesta fase (audio, widgets, apps...) são preservadas em <see cref="Extensions"/>.
/// </summary>
public sealed class ThemeManifest
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "";
    public List<string> Tags { get; set; } = new();
    public ThemePalette Palette { get; set; } = new();
    public WallpaperSpec? Wallpaper { get; set; }
    public WindowsAppearanceSpec? Windows { get; set; }
    public ThemeAudioSpec? Audio { get; set; }
    public ThemeAppsSpec? Apps { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extensions { get; set; }
}

/// <summary>Paleta usada pela interface do Atmosphere e, nas próximas fases, por widgets e integrações.</summary>
public sealed class ThemePalette
{
    public string Background { get; set; } = "#16181D";
    public string Surface { get; set; } = "#20232A";
    public string Primary { get; set; } = "#4B5563";
    public string Accent { get; set; } = "#7C9CBF";
    public string Text { get; set; } = "#EDEDED";
    public string TextMuted { get; set; } = "#A0A4AB";
    public List<string> Extra { get; set; } = new();
}

public sealed class WallpaperSpec
{
    /// <summary>Caminho relativo à pasta do tema.</summary>
    public string File { get; set; } = "";

    /// <summary>fill | fit | stretch | center | tile | span</summary>
    public string Fit { get; set; } = "fill";

    /// <summary>Cor sólida exibida atrás da imagem (bordas em "fit"/"center").</summary>
    public string? BackgroundColor { get; set; }
}

public sealed class WindowsAppearanceSpec
{
    /// <summary>dark | light | keep</summary>
    public string Mode { get; set; } = "keep";

    /// <summary>Cor de destaque do Windows (#RRGGBB). Nulo = não alterar.</summary>
    public string? AccentColor { get; set; }

    /// <summary>Mostrar cor de destaque em Iniciar e barra de tarefas (só tem efeito no modo escuro do sistema).</summary>
    public bool? AccentOnStartAndTaskbar { get; set; }

    /// <summary>Mostrar cor de destaque nas barras de título e bordas das janelas.</summary>
    public bool? AccentOnTitleBars { get; set; }

    /// <summary>Efeitos de transparência. Nulo = não alterar.</summary>
    public bool? Transparency { get; set; }
}

/// <summary>Sons ambientes que o tema liga no mixer.</summary>
public sealed class ThemeAudioSpec
{
    public List<AmbienceSpec> Ambience { get; set; } = new();
}

public sealed class AmbienceSpec
{
    /// <summary>Id de um som incluído (rain, sea, storm, fire...). Use este OU file.</summary>
    public string? Sound { get; set; }
    /// <summary>Arquivo de áudio próprio do tema (.wav, .mp3), relativo à pasta do tema.</summary>
    public string? File { get; set; }
    public string? Label { get; set; }
    /// <summary>0 a 1.</summary>
    public double Volume { get; set; } = 0.5;
}

/// <summary>Preferências para aplicativos compatíveis.</summary>
public sealed class ThemeAppsSpec
{
    public OfficeSpec? Office { get; set; }
    public BrowserSpec? Browsers { get; set; }
    public VsCodeSpec? Vscode { get; set; }
}

public sealed class OfficeSpec
{
    /// <summary>colorful | darkGray | black | white | system</summary>
    public string Theme { get; set; } = "system";
}

public sealed class BrowserSpec
{
    /// <summary>Gera o tema do Chrome/Edge a partir da paleta e do papel de parede.</summary>
    public bool Enabled { get; set; } = true;
}

public sealed class VsCodeSpec
{
    /// <summary>Nome exato de um tema de cores do VS Code (ex.: "Kimbie Dark", "Quiet Light").</summary>
    public string? ColorTheme { get; set; }
}
