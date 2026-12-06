namespace Atmosphere.Core.Color;

/// <summary>
/// Gera a paleta de 8 tons que o Windows guarda em HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent\AccentPalette.
/// Ordem: 3 tons mais claros, a cor de destaque, 3 tons mais escuros e um tom neutro.
/// </summary>
public sealed class AccentPalette
{
    public IReadOnlyList<Rgb> Shades { get; }

    private AccentPalette(IReadOnlyList<Rgb> shades) => Shades = shades;

    public Rgb Accent => Shades[3];
    public Rgb Dark1 => Shades[4];
    public Rgb Dark2 => Shades[5];

    public static AccentPalette Generate(Rgb accent)
    {
        var (h, s, _) = accent.ToHsl();
        var shades = new[]
        {
            accent.ShiftLightness(+0.30),
            accent.ShiftLightness(+0.20),
            accent.ShiftLightness(+0.10),
            accent,
            accent.ShiftLightness(-0.10),
            accent.ShiftLightness(-0.20),
            accent.ShiftLightness(-0.30),
            Rgb.FromHsl(h, s * 0.15, 0.45),
        };
        return new AccentPalette(shades);
    }

    /// <summary>32 bytes no formato R,G,B,0x00 por tom, como o Windows espera.</summary>
    public byte[] ToRegistryBytes()
    {
        var bytes = new byte[32];
        for (var i = 0; i < 8; i++)
        {
            bytes[i * 4] = Shades[i].R;
            bytes[i * 4 + 1] = Shades[i].G;
            bytes[i * 4 + 2] = Shades[i].B;
            bytes[i * 4 + 3] = 0x00;
        }
        return bytes;
    }
}
