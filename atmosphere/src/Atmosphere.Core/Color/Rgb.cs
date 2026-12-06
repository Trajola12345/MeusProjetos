using System.Globalization;

namespace Atmosphere.Core.Color;

/// <summary>Cor RGB de 8 bits por canal, com as conversões usadas pelo Windows.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb Parse(string value)
    {
        if (!TryParse(value, out var rgb))
            throw new FormatException($"Cor inválida: '{value}'. Use o formato #RRGGBB.");
        return rgb;
    }

    public static bool TryParse(string? value, out Rgb rgb)
    {
        rgb = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var s = value.Trim().TrimStart('#');
        if (s.Length == 3) s = string.Concat(s[0], s[0], s[1], s[1], s[2], s[2]);
        if (s.Length != 6) return false;
        if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
        rgb = new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
    public override string ToString() => ToHex();

    /// <summary>Formato 0xAABBGGRR usado em HKCU\...\DWM\AccentColor e Explorer\Accent.</summary>
    public uint ToAbgr(byte alpha = 0xFF) => (uint)(alpha << 24 | B << 16 | G << 8 | R);

    /// <summary>Formato 0xAARRGGBB usado em DWM\ColorizationColor.</summary>
    public uint ToArgb(byte alpha = 0xFF) => (uint)(alpha << 24 | R << 16 | G << 8 | B);

    /// <summary>COLORREF do Win32 (0x00BBGGRR).</summary>
    public uint ToColorRef() => (uint)(B << 16 | G << 8 | R);

    public static Rgb FromAbgr(uint v) => new((byte)v, (byte)(v >> 8), (byte)(v >> 16));
    public static Rgb FromColorRef(uint v) => FromAbgr(v);

    public (double H, double S, double L) ToHsl()
    {
        double r = R / 255.0, g = G / 255.0, b = B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2, h = 0, s = 0;
        double d = max - min;
        if (d > 1e-9)
        {
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h /= 6;
        }
        return (h, s, l);
    }

    public static Rgb FromHsl(double h, double s, double l)
    {
        h = ((h % 1) + 1) % 1;
        s = Math.Clamp(s, 0, 1);
        l = Math.Clamp(l, 0, 1);
        if (s < 1e-9)
        {
            var v = (byte)Math.Round(l * 255);
            return new Rgb(v, v, v);
        }
        double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        double p = 2 * l - q;
        static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
        return new Rgb(
            (byte)Math.Round(Hue(p, q, h + 1.0 / 3) * 255),
            (byte)Math.Round(Hue(p, q, h) * 255),
            (byte)Math.Round(Hue(p, q, h - 1.0 / 3) * 255));
    }

    /// <summary>Retorna a mesma cor com a luminosidade (HSL) deslocada em <paramref name="delta"/>.</summary>
    public Rgb ShiftLightness(double delta)
    {
        var (h, s, l) = ToHsl();
        return FromHsl(h, s, Math.Clamp(l + delta, 0.04, 0.96));
    }

    /// <summary>Luminância relativa (WCAG), útil para decidir texto claro/escuro.</summary>
    public double RelativeLuminance()
    {
        static double C(byte c) { var v = c / 255.0; return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        return 0.2126 * C(R) + 0.7152 * C(G) + 0.0722 * C(B);
    }
}
