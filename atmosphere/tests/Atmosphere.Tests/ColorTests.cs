using Atmosphere.Core.Color;

namespace Atmosphere.Tests;

public class ColorTests
{
    [Theory]
    [InlineData("#C9A45C", 0xC9, 0xA4, 0x5C)]
    [InlineData("c9a45c", 0xC9, 0xA4, 0x5C)]
    [InlineData("#fff", 0xFF, 0xFF, 0xFF)]
    public void Parses_hex(string hex, byte r, byte g, byte b)
    {
        Assert.Equal(new Rgb(r, g, b), Rgb.Parse(hex));
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData(null)]
    public void Rejects_invalid_hex(string? hex) => Assert.False(Rgb.TryParse(hex, out _));

    [Fact]
    public void Encodes_windows_formats()
    {
        var c = new Rgb(0x11, 0x22, 0x33);
        Assert.Equal(0xFF332211u, c.ToAbgr());
        Assert.Equal(0xC4112233u, c.ToArgb(0xC4));
        Assert.Equal(0x00332211u, c.ToColorRef());
        Assert.Equal(c, Rgb.FromAbgr(c.ToAbgr()));
    }

    [Theory]
    [InlineData("#9C7A3C")]
    [InlineData("#3D7BFF")]
    [InlineData("#808080")]
    [InlineData("#000000")]
    public void Hsl_round_trip_is_stable(string hex)
    {
        var c = Rgb.Parse(hex);
        var (h, s, l) = c.ToHsl();
        var back = Rgb.FromHsl(h, s, l);
        Assert.InRange(Math.Abs(back.R - c.R), 0, 1);
        Assert.InRange(Math.Abs(back.G - c.G), 0, 1);
        Assert.InRange(Math.Abs(back.B - c.B), 0, 1);
    }

    [Fact]
    public void Accent_palette_has_8_shades_ordered_light_to_dark()
    {
        var accent = Rgb.Parse("#9C7A3C");
        var p = AccentPalette.Generate(accent);
        Assert.Equal(8, p.Shades.Count);
        Assert.Equal(accent, p.Accent);
        for (var i = 0; i < 6; i++)
            Assert.True(p.Shades[i].ToHsl().L > p.Shades[i + 1].ToHsl().L, $"tom {i} deveria ser mais claro que {i + 1}");

        var bytes = p.ToRegistryBytes();
        Assert.Equal(32, bytes.Length);
        Assert.Equal(new byte[] { accent.R, accent.G, accent.B, 0 }, bytes[12..16]);
    }
}
