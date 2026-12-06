namespace Atmosphere.Core.Color;

public sealed record SuggestedPalette(Rgb Background, Rgb Surface, Rgb Primary, Rgb Accent, Rgb Text, Rgb TextMuted, Rgb WindowsAccent, bool IsDark);

/// <summary>Sugere uma paleta a partir dos pixels de uma imagem (k-means simples sobre uma amostra).</summary>
public static class PaletteExtractor
{
    /// <param name="rgb">Pixels em sequência R,G,B (já reduzidos, ex.: 64×36).</param>
    public static SuggestedPalette Suggest(byte[] rgb)
    {
        var px = new List<(double R, double G, double B)>();
        for (var i = 0; i + 2 < rgb.Length; i += 3) px.Add((rgb[i], rgb[i + 1], rgb[i + 2]));
        if (px.Count == 0) px.Add((32, 32, 32));

        const int k = 6;
        var centers = Enumerable.Range(0, k).Select(i => px[i * px.Count / k]).ToArray();
        var assign = new int[px.Count];
        for (var iter = 0; iter < 12; iter++)
        {
            for (var p = 0; p < px.Count; p++)
            {
                var best = 0; var bestD = double.MaxValue;
                for (var c = 0; c < k; c++)
                {
                    var d = Sq(px[p].R - centers[c].R) + Sq(px[p].G - centers[c].G) + Sq(px[p].B - centers[c].B);
                    if (d < bestD) { bestD = d; best = c; }
                }
                assign[p] = best;
            }
            for (var c = 0; c < k; c++)
            {
                var members = px.Where((_, i) => assign[i] == c).ToList();
                if (members.Count > 0) centers[c] = (members.Average(m => m.R), members.Average(m => m.G), members.Average(m => m.B));
            }
        }

        var clusters = centers.Select((c, i) => (Color: new Rgb((byte)c.R, (byte)c.G, (byte)c.B), Count: assign.Count(a => a == i)))
                              .Where(c => c.Count > 0).ToList();
        var avgLum = px.Average(p => new Rgb((byte)p.R, (byte)p.G, (byte)p.B).RelativeLuminance());
        var isDark = avgLum < 0.3;

        var dominant = clusters.OrderByDescending(c => c.Count).First().Color;
        var (dh, ds, _) = dominant.ToHsl();
        // Destaque: a cor mais viva (saturada e nem muito escura nem muito clara) que ocupe ao menos 2% da imagem.
        var minCount = Math.Max(1, px.Count / 50);
        var accentSrc = clusters.Where(c => c.Count >= minCount).DefaultIfEmpty(clusters[0])
            .OrderByDescending(c =>
            {
                var (_, s, l) = c.Color.ToHsl();
                return s * Math.Max(0.05, 1 - Math.Abs(l - 0.5) * 1.4) * Math.Pow(c.Count, 0.25);
            }).First().Color;
        var (ah, asat, _) = accentSrc.ToHsl();

        var background = Rgb.FromHsl(dh, Math.Min(ds, 0.35), isDark ? 0.08 : 0.93);
        var surface = Rgb.FromHsl(dh, Math.Min(ds, 0.3), isDark ? 0.13 : 0.97);
        var primary = Rgb.FromHsl(dh, Math.Min(ds + 0.1, 0.5), isDark ? 0.3 : 0.45);
        var accent = Rgb.FromHsl(ah, Math.Clamp(asat, 0.35, 0.8), isDark ? 0.62 : 0.4);
        var text = Rgb.FromHsl(dh, 0.15, isDark ? 0.92 : 0.12);
        var muted = Rgb.FromHsl(dh, 0.12, isDark ? 0.68 : 0.38);
        var winAccent = Rgb.FromHsl(ah, Math.Clamp(asat, 0.35, 0.75), 0.45);
        return new SuggestedPalette(background, surface, primary, accent, text, muted, winAccent, isDark);

        static double Sq(double x) => x * x;
    }
}
