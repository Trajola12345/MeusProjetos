using System.Text.Json;
using System.Text.RegularExpressions;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;

namespace Atmosphere.Core.Themes;

public sealed record ThemeSource(string Directory, bool IsBuiltIn);

public sealed class ThemeLoadResult
{
    public List<ThemePackage> Themes { get; } = new();
    public List<string> Problems { get; } = new();
}

/// <summary>
/// Descobre pacotes de tema: cada subpasta de uma fonte que contenha theme.json.
/// Fontes posteriores substituem temas de mesmo id (temas do usuário sobrepõem os embutidos).
/// </summary>
public sealed class ThemeRepository
{
    public const string ManifestFileName = "theme.json";
    public const int SupportedSchemaVersion = 1;

    private static readonly Regex IdPattern = new("^[a-z0-9][a-z0-9-]{1,63}$", RegexOptions.Compiled);
    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".bmp" };

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    public ThemeLoadResult LoadAll(IEnumerable<ThemeSource> sources)
    {
        var result = new ThemeLoadResult();
        var byId = new Dictionary<string, ThemePackage>(StringComparer.OrdinalIgnoreCase);

        foreach (var source in sources)
        {
            if (!System.IO.Directory.Exists(source.Directory)) continue;
            foreach (var dir in System.IO.Directory.EnumerateDirectories(source.Directory).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
            {
                var manifestPath = Path.Combine(dir, ManifestFileName);
                if (!File.Exists(manifestPath)) continue;
                var (package, problems) = Load(dir, source.IsBuiltIn);
                result.Problems.AddRange(problems);
                if (package != null) byId[package.Id] = package;
            }
        }

        result.Themes.AddRange(byId.Values.OrderBy(t => t.IsBuiltIn ? 0 : 1).ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase));
        return result;
    }

    public (ThemePackage? Package, List<string> Problems) Load(string directory, bool isBuiltIn)
    {
        var problems = new List<string>();
        var folder = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        ThemeManifest? manifest;
        try
        {
            var json = File.ReadAllText(Path.Combine(directory, ManifestFileName));
            manifest = JsonSerializer.Deserialize<ThemeManifest>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            problems.Add($"[{folder}] theme.json ilegível: {ex.Message}");
            return (null, problems);
        }

        if (manifest == null)
        {
            problems.Add($"[{folder}] theme.json vazio.");
            return (null, problems);
        }

        var errors = Validate(manifest, directory);
        if (errors.Count > 0)
        {
            problems.AddRange(errors.Select(e => $"[{folder}] {e}"));
            return (null, problems);
        }

        return (new ThemePackage(manifest, Path.GetFullPath(directory), isBuiltIn), problems);
    }

    /// <summary>Retorna a lista de erros; vazia se o tema é válido.</summary>
    public static List<string> Validate(ThemeManifest m, string directory)
    {
        var errors = new List<string>();
        if (m.SchemaVersion < 1 || m.SchemaVersion > SupportedSchemaVersion)
            errors.Add($"schemaVersion {m.SchemaVersion} não suportado (esta versão lê até {SupportedSchemaVersion}).");
        if (!IdPattern.IsMatch(m.Id ?? ""))
            errors.Add("id deve ter 2–64 caracteres: letras minúsculas, números e hífen.");
        if (string.IsNullOrWhiteSpace(m.Name))
            errors.Add("name é obrigatório.");

        var p = m.Palette ?? new ThemePalette();
        foreach (var (field, value) in new[] { ("background", p.Background), ("surface", p.Surface), ("primary", p.Primary), ("accent", p.Accent), ("text", p.Text), ("textMuted", p.TextMuted) })
            if (!Rgb.TryParse(value, out _)) errors.Add($"palette.{field} inválida: '{value}'.");
        foreach (var extra in p.Extra)
            if (!Rgb.TryParse(extra, out _)) errors.Add($"palette.extra contém cor inválida: '{extra}'.");

        if (m.Wallpaper != null)
        {
            var w = m.Wallpaper;
            if (string.IsNullOrWhiteSpace(w.File))
                errors.Add("wallpaper.file é obrigatório quando wallpaper existe.");
            else
            {
                var root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var full = Path.GetFullPath(Path.Combine(directory, w.File));
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    errors.Add("wallpaper.file precisa estar dentro da pasta do tema.");
                else if (!File.Exists(full))
                    errors.Add($"wallpaper.file não encontrado: {w.File}");
                else if (!ImageExtensions.Contains(Path.GetExtension(full).ToLowerInvariant()))
                    errors.Add("wallpaper.file deve ser .jpg, .jpeg, .png ou .bmp.");
            }
            if (!WallpaperFitParser.TryParse(w.Fit, out _))
                errors.Add($"wallpaper.fit inválido: '{w.Fit}'.");
            if (w.BackgroundColor != null && !Rgb.TryParse(w.BackgroundColor, out _))
                errors.Add($"wallpaper.backgroundColor inválida: '{w.BackgroundColor}'.");
        }

        if (m.Windows != null)
        {
            if (!ThemeModeParser.TryParse(m.Windows.Mode, out _))
                errors.Add($"windows.mode inválido: '{m.Windows.Mode}' (use dark, light ou keep).");
            if (m.Windows.AccentColor != null && !Rgb.TryParse(m.Windows.AccentColor, out _))
                errors.Add($"windows.accentColor inválida: '{m.Windows.AccentColor}'.");
        }
        if (m.Audio != null)
        {
            foreach (var a in m.Audio.Ambience)
            {
                var hasSound = !string.IsNullOrWhiteSpace(a.Sound);
                var hasFile = !string.IsNullOrWhiteSpace(a.File);
                if (hasSound == hasFile)
                    errors.Add("audio.ambience: cada item precisa de \"sound\" ou \"file\" (só um).");
                else if (hasSound && Audio.SoundCatalog.Find(a.Sound!) == null)
                    errors.Add($"audio.ambience: som desconhecido '{a.Sound}'. Disponíveis: {string.Join(", ", Audio.SoundCatalog.BuiltIn.Select(x => x.Id))}.");
                else if (hasFile && !IsInside(directory, a.File!))
                    errors.Add($"audio.ambience: arquivo '{a.File}' precisa estar dentro da pasta do tema.");
                else if (hasFile && !File.Exists(Path.Combine(directory, a.File!)))
                    errors.Add($"audio.ambience: arquivo não encontrado: {a.File}");
                if (a.Volume < 0 || a.Volume > 1)
                    errors.Add("audio.ambience: volume deve ficar entre 0 e 1.");
            }
        }

        if (m.Apps?.Office is { } office && !OfficeThemes.Contains(office.Theme))
            errors.Add($"apps.office.theme inválido: '{office.Theme}' (use {string.Join(", ", OfficeThemes)}).");

        return errors;
    }

    public static readonly string[] OfficeThemes = { "colorful", "darkGray", "black", "white", "system" };

    private static bool IsInside(string directory, string relative)
    {
        var root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(Path.Combine(directory, relative)).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }
}
