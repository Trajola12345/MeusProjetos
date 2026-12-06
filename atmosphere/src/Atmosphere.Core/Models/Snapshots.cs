namespace Atmosphere.Core.Models;

/// <summary>Estado do Windows antes do Atmosphere alterar qualquer coisa. Usado para restaurar.</summary>
public sealed class SystemSnapshot
{
    public DateTimeOffset CapturedAt { get; set; } = DateTimeOffset.Now;
    public WallpaperSnapshot? Wallpaper { get; set; }
    public AppearanceSnapshot? Appearance { get; set; }
    /// <summary>Backup de cada integração com aplicativo (id → JSON próprio da integração).</summary>
    public Dictionary<string, string> Integrations { get; set; } = new();
}

public sealed class WallpaperSnapshot
{
    public List<MonitorWallpaper> Monitors { get; set; } = new();
    public int Position { get; set; } = (int)WallpaperFit.Fill;
    /// <summary>COLORREF da cor de fundo da área de trabalho.</summary>
    public uint BackgroundColor { get; set; }
    /// <summary>Verdadeiro se havia apresentação de slides ou Windows Destaque ativo (não restaurável por API).</summary>
    public bool SlideshowWasActive { get; set; }
}

public sealed class MonitorWallpaper
{
    public string MonitorId { get; set; } = "";
    /// <summary>Caminho original informado pelo Windows (pode ser vazio = cor sólida).</summary>
    public string OriginalPath { get; set; } = "";
    /// <summary>Cópia de segurança feita pelo Atmosphere, caso o original seja apagado/alterado.</summary>
    public string? BackupPath { get; set; }
}

public sealed class AppearanceSnapshot
{
    public List<RegistryValueSnapshot> Values { get; set; } = new();
}

/// <summary>Valor de registro (HKCU) como estava antes da alteração. Exists=false significa que deve ser apagado na restauração.</summary>
public sealed class RegistryValueSnapshot
{
    public string KeyPath { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Exists { get; set; }
    /// <summary>DWord | QWord | Binary | String | ExpandString</summary>
    public string Kind { get; set; } = "DWord";
    /// <summary>Números em decimal; binário em Base64; textos como estão.</summary>
    public string? Data { get; set; }
}
