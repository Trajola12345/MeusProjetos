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
