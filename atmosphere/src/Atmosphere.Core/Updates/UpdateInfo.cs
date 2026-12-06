using System.Text.Json;
using System.Text.RegularExpressions;

namespace Atmosphere.Core.Updates;

public sealed record UpdateInfo(Version Version, string Tag, string Name, string Notes, string DownloadUrl, string? Sha256, string PageUrl);

/// <summary>
/// Interpreta a resposta da API de releases do GitHub. Considera releases publicados (não rascunho,
/// não prévia) que tenham o instalador "Atmosphere-Setup-X.Y.Z.exe" anexado.
/// A versão vem do NOME DO INSTALADOR (fonte da verdade); a tag só serve de reserva, aceitando
/// variações como "atmosphere-v0.4.0", "atmospherev0.4.0", "v0.4.0" ou "0.4.0".
/// O SHA-256 vem do resumo que o próprio GitHub calcula para o anexo ("digest") ou, se não houver,
/// de uma linha "SHA256: ..." nas notas.
/// </summary>
public static partial class UpdateParser
{
    public const string TagPrefix = "atmosphere-v";

    public static UpdateInfo? Newest(string releasesJson, Version current, bool includePrereleases = false)
    {
        using var doc = JsonDocument.Parse(releasesJson);
        UpdateInfo? best = null;
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
            if (!includePrereleases && r.TryGetProperty("prerelease", out var p) && p.GetBoolean()) continue;
            var tag = r.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";

            string? url = null, digest = null;
            Version? fromAsset = null;
            if (r.TryGetProperty("assets", out var assets))
                foreach (var a in assets.EnumerateArray())
                {
                    var name = a.GetProperty("name").GetString() ?? "";
                    var m = SetupRegex().Match(name);
                    if (!m.Success) continue;
                    url = a.GetProperty("browser_download_url").GetString();
                    fromAsset = m.Groups[1].Success && Version.TryParse(m.Groups[1].Value, out var av) ? av : null;
                    digest = a.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String ? dg.GetString() : null;
                }
            if (url == null) continue;

            var v = fromAsset ?? TagVersion(tag);
            if (v == null) continue;

            var body = r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
            string? sha = null;
            if (digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) && digest.Length == 71) sha = digest[7..].ToLowerInvariant();
            else if (ShaRegex().Match(body) is { Success: true } sm) sha = sm.Groups[1].Value.ToLowerInvariant();

            var info = new UpdateInfo(Normalize(v), tag, r.TryGetProperty("name", out var n) ? n.GetString() ?? tag : tag, body, url, sha,
                r.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "");
            if (best == null || info.Version > best.Version) best = info;
        }
        return best != null && best.Version > Normalize(current) ? best : null;
    }

    private static Version? TagVersion(string tag)
    {
        var m = TagRegex().Match(tag);
        return m.Success && Version.TryParse(m.Groups[1].Value, out var v) ? v : null;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    [GeneratedRegex(@"^Atmosphere[-_ ]?Setup(?:[-_ ]v?(\d+\.\d+(?:\.\d+)?))?.*\.exe$", RegexOptions.IgnoreCase)]
    private static partial Regex SetupRegex();

    [GeneratedRegex(@"^(?:atmosphere)?[-_ ]?v?(\d+\.\d+(?:\.\d+)?)$", RegexOptions.IgnoreCase)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"sha256[:\s]+([0-9a-fA-F]{64})", RegexOptions.IgnoreCase)]
    private static partial Regex ShaRegex();
}
