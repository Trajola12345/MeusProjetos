using System.Text.Json;
using System.Text.RegularExpressions;

namespace Atmosphere.Core.Updates;

public sealed record UpdateInfo(Version Version, string Tag, string Name, string Notes, string DownloadUrl, string? Sha256, string PageUrl);

/// <summary>
/// Interpreta a resposta da API de releases do GitHub. Só considera releases do Atmosphere
/// (tag "atmosphere-vX.Y.Z"), publicados e com o instalador anexado.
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
            var tag = r.GetProperty("tag_name").GetString() ?? "";
            if (!tag.StartsWith(TagPrefix, StringComparison.OrdinalIgnoreCase)) continue;
            if (!Version.TryParse(tag[TagPrefix.Length..], out var v)) continue;

            string? url = null;
            if (r.TryGetProperty("assets", out var assets))
                foreach (var a in assets.EnumerateArray())
                {
                    var name = a.GetProperty("name").GetString() ?? "";
                    if (name.StartsWith("Atmosphere-Setup", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        url = a.GetProperty("browser_download_url").GetString();
                }
            if (url == null) continue;

            var body = r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
            var sha = ShaRegex().Match(body) is { Success: true } m ? m.Groups[1].Value.ToLowerInvariant() : null;
            var info = new UpdateInfo(v, tag, r.TryGetProperty("name", out var n) ? n.GetString() ?? tag : tag, body, url, sha,
                r.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "");
            if (best == null || v > best.Version) best = info;
        }
        return best != null && best.Version > Normalize(current) ? best : null;
    }

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    [GeneratedRegex(@"sha256[:\s]+([0-9a-fA-F]{64})", RegexOptions.IgnoreCase)]
    private static partial Regex ShaRegex();
}
