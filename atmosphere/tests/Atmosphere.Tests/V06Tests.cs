using System.Text.Json;
using Atmosphere.Core.Animation;
using Atmosphere.Core.Audio;
using Atmosphere.Core.Models;
using Atmosphere.Core.Radio;
using Atmosphere.Core.Themes;
using Xunit;

namespace Atmosphere.Tests;

public class RadioUrlTests
{
    [Theory]
    [InlineData("https://stream.example.com/lofi.mp3", "https://stream.example.com/lofi.mp3")]
    [InlineData("  stream.example.com:8000/live  ", "http://stream.example.com:8000/live")]
    [InlineData("HTTP://Radio.Example.com/a.aac", "http://radio.example.com/a.aac")]
    public void Accepts_http_addresses(string input, string expected)
    {
        Assert.True(RadioUrl.TryNormalize(input, out var u));
        Assert.Equal(expected, u!.AbsoluteUri);
    }

    [Theory]
    [InlineData("")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("ftp://example.com/a.mp3")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:pass@example.com/a.mp3")]
    public void Rejects_other_schemes_and_credentials(string input) => Assert.False(RadioUrl.TryNormalize(input, out _));

    [Fact]
    public void Reads_first_stream_from_pls_and_m3u()
    {
        var pls = "[playlist]\nNumberOfEntries=2\nFile1=http://a.example.com:8000/stream\nTitle1=A\nFile2=http://b.example.com/\n";
        Assert.Equal("http://a.example.com:8000/stream", RadioUrl.FirstStream(pls)!.AbsoluteUri);
        var m3u = "#EXTM3U\r\n#EXTINF:-1,Radio\r\nhttps://c.example.com/live.aac\r\n";
        Assert.Equal("https://c.example.com/live.aac", RadioUrl.FirstStream(m3u)!.AbsoluteUri);
        Assert.Null(RadioUrl.FirstStream("#EXTM3U\nfile:///etc/passwd\n"));
    }

    [Fact]
    public void Detects_playlists_and_hls()
    {
        Assert.True(RadioUrl.LooksLikePlaylist(new Uri("http://x.com/radio.pls")));
        Assert.True(RadioUrl.LooksLikePlaylist(new Uri("http://x.com/listen"), "audio/x-mpegurl"));
        Assert.False(RadioUrl.LooksLikePlaylist(new Uri("http://x.com/live.mp3"), "audio/mpeg"));
        Assert.True(RadioUrl.IsHls(new Uri("https://x.com/master.m3u8")));
    }
}

public class AnimationTests
{
    private static ThemeManifest Manifest(string animationJson) =>
        JsonSerializer.Deserialize<ThemeManifest>("{\"schemaVersion\":1,\"id\":\"t\",\"name\":\"T\",\"animation\":" + animationJson + "}",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    [Fact]
    public void Parses_animation_section()
    {
        var a = ThemeAnimation.From(Manifest("{\"effect\":\"Snow\",\"intensity\":2,\"color\":\"#112233\"}"));
        Assert.Equal(WallpaperEffect.Snow, a.Effect);
        Assert.Equal(1, a.Intensity);
        Assert.Equal("#112233", a.Color!.Value.ToHex());
        Assert.Equal(WallpaperEffect.None, ThemeAnimation.From(Manifest("{\"effect\":\"lava\"}")).Effect);
        Assert.Equal(WallpaperEffect.None, ThemeAnimation.From(Manifest("\"rain\"")).Effect);
    }

    [Theory]
    [InlineData(WallpaperEffect.Rain)]
    [InlineData(WallpaperEffect.Storm)]
    [InlineData(WallpaperEffect.Snow)]
    [InlineData(WallpaperEffect.Stars)]
    [InlineData(WallpaperEffect.Fireflies)]
    [InlineData(WallpaperEffect.Bubbles)]
    [InlineData(WallpaperEffect.Petals)]
    [InlineData(WallpaperEffect.Leaves)]
    [InlineData(WallpaperEffect.Dust)]
    [InlineData(WallpaperEffect.Sparkles)]
    public void Every_effect_keeps_particles_visible_finite_and_bounded(WallpaperEffect effect)
    {
        var ps = new ParticleSystem(new ThemeAnimation(effect, 0.7, null), 1920, 1080);
        var maxVisible = 0;
        for (var i = 0; i < 30 * 60; i++) // um minuto a 30 qps
        {
            ps.Update(1f / 30);
            var visible = 0;
            foreach (var p in ps.Particles)
            {
                Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Alpha), effect.ToString());
                if (p.Alive && p.Alpha > 0.02f && p.X > -10 && p.X < 1930 && p.Y > -10 && p.Y < 1090) visible++;
            }
            maxVisible = Math.Max(maxVisible, visible);
        }
        Assert.True(maxVisible > ps.Particles.Length / 4, $"{effect}: só {maxVisible} de {ps.Particles.Length} visíveis");
        Assert.True(ps.Particles.Length <= 260);
    }

    [Fact]
    public void Resize_keeps_particles_inside()
    {
        var ps = new ParticleSystem(new ThemeAnimation(WallpaperEffect.Stars, 1, null), 1000, 1000);
        ps.Resize(500, 400);
        foreach (var p in ps.Particles) Assert.InRange(p.X, -1, 501);
    }

    [Fact]
    public void Builtin_themes_have_valid_animations()
    {
        var themes = new ThemeRepository().LoadAll(new[] { new ThemeSource(ThemeRepositoryTests.RepoThemesDir(), true) }).Themes;
        var animated = themes.Count(t => ThemeAnimation.From(t.Manifest).Effect != WallpaperEffect.None);
        Assert.True(animated >= 15, $"{animated} temas animados");
    }
}

public class LofiTests
{
    [Fact]
    public void Lofi_is_in_the_catalog_and_changes_over_time()
    {
        Assert.NotNull(SoundCatalog.Find("lofi"));
        var src = new LofiSound(3);
        var a = new float[44100 * 2 * 10];
        var b = new float[44100 * 2 * 10];
        src.Read(a, 0, a.Length);
        src.Read(b, 0, b.Length);
        Assert.NotEqual(a.Take(20000), b.Take(20000)); // não é um loop curto
        Assert.InRange(src.Bpm, 60, 90);
    }
}
