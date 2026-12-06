namespace Atmosphere.Core.Radio;

/// <summary>
/// Endereços de rádio online digitados pelo usuário. Só http/https (nada de arquivos locais ou outros
/// protocolos). Listas .pls/.m3u são resolvidas para o primeiro endereço de stream.
/// </summary>
public static class RadioUrl
{
    public static bool TryNormalize(string? input, out Uri? uri)
    {
        uri = null;
        var text = input?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 2048) return false;
        if (!text.Contains("://", StringComparison.Ordinal)) text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var u)) return false;
        if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return false;
        if (string.IsNullOrEmpty(u.Host) || !string.IsNullOrEmpty(u.UserInfo)) return false;
        uri = u;
        return true;
    }

    public static bool LooksLikePlaylist(Uri uri, string? contentType = null)
    {
        var path = uri.AbsolutePath.ToLowerInvariant();
        if (path.EndsWith(".pls") || path.EndsWith(".m3u")) return true;
        var ct = contentType?.ToLowerInvariant() ?? "";
        return ct.Contains("scpls") || (ct.Contains("x-mpegurl") && !path.EndsWith(".m3u8"));
    }

    public static bool IsHls(Uri uri, string? contentType = null) =>
        uri.AbsolutePath.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)
        || (contentType?.Contains("vnd.apple.mpegurl", StringComparison.OrdinalIgnoreCase) ?? false);

    /// <summary>Primeiro endereço http(s) de uma lista .pls ou .m3u (null se não houver).</summary>
    public static Uri? FirstStream(string playlist)
    {
        foreach (var raw in playlist.Split('\n'))
        {
            var line = raw.Trim().TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith('[')) continue;
            var eq = line.IndexOf('=');
            if (line.StartsWith("File", StringComparison.OrdinalIgnoreCase) && eq > 0) line = line[(eq + 1)..].Trim();
            if (line.Contains("://") && TryNormalize(line, out var u)) return u;
        }
        return null;
    }

    /// <summary>Nome curto para a lista de recentes (ex.: "stream.radio.com/lofi").</summary>
    public static string Label(Uri uri)
    {
        var path = uri.AbsolutePath.TrimEnd('/');
        var label = uri.Host + (path.Length > 1 ? path : "");
        return label.Length > 48 ? label[..45] + "…" : label;
    }
}
