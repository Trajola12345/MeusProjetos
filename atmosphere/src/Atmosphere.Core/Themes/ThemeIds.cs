using System.Globalization;
using System.Text;

namespace Atmosphere.Core.Themes;

public static class ThemeIds
{
    /// <summary>Gera um id válido ("Café Parisiense" → "cafe-parisiense"), único em relação a <paramref name="taken"/>.</summary>
    public static string FromName(string name, IEnumerable<string> taken)
    {
        var normalized = (name ?? "").Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            var c = char.ToLowerInvariant(ch);
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var id = sb.ToString().Trim('-');
        if (id.Length > 56) id = id[..56].Trim('-');
        if (id.Length < 2) id = "meu-tema";

        var set = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        if (!set.Contains(id)) return id;
        for (var i = 2; ; i++)
            if (!set.Contains($"{id}-{i}")) return $"{id}-{i}";
    }
}
