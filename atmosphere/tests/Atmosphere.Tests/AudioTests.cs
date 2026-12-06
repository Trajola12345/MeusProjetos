using Atmosphere.Core.Audio;

namespace Atmosphere.Tests;

public class AudioTests
{
    [Fact]
    public void Every_builtin_sound_produces_audible_finite_audio()
    {
        foreach (var def in SoundCatalog.BuiltIn)
        {
            var src = def.Create();
            var buf = new float[44100 * 2 * 8]; // 8 segundos
            Assert.Equal(buf.Length, src.Read(buf, 0, buf.Length));
            double sum = 0; float peak = 0;
            foreach (var s in buf) { Assert.True(float.IsFinite(s), def.Id); sum += s * s; peak = Math.Max(peak, Math.Abs(s)); }
            var rmsDb = 20 * Math.Log10(Math.Sqrt(sum / buf.Length));
            Assert.InRange(rmsDb, -34, -8);
            Assert.True(peak <= 1f, $"{def.Id} satura");
        }
    }

    [Fact]
    public void Ids_are_unique() =>
        Assert.Equal(SoundCatalog.BuiltIn.Count, SoundCatalog.BuiltIn.Select(s => s.Id).Distinct().Count());

    private static double Rms(ISoundSource s, int frames)
    {
        var b = new float[frames * 2];
        s.Read(b, 0, b.Length);
        return Math.Sqrt(b.Select(x => (double)x * x).Average());
    }

    [Fact]
    public void Mixer_is_silent_when_paused_and_fades_in_when_playing()
    {
        var m = new SoundMixer();
        m.SetChannel("rain", () => new RainSound(1), 0.8);
        Assert.Equal(0, Rms(m, 4410));
        m.Paused = false;
        Rms(m, 44100); // passa o fade-in
        Assert.True(Rms(m, 4410) > 0.01);
        m.SetVolume("rain", 0);
        Rms(m, 44100);
        Assert.True(Rms(m, 4410) < 1e-4);
        Assert.True(m.IsSilent);
    }

    [Fact]
    public void Ducking_lowers_and_restores_volume()
    {
        var m = new SoundMixer { Paused = false };
        m.SetChannel("brown-noise", () => new BrownNoiseSound(), 1);
        Rms(m, 44100);
        var normal = Rms(m, 44100);
        m.Ducked = true;
        Rms(m, 44100);
        Assert.True(Rms(m, 4410) < normal * 0.01);
        m.Ducked = false;
        Rms(m, 44100);
        Assert.True(Rms(m, 44100) > normal * 0.5);
    }

    [Fact]
    public void One_shot_bell_plays_even_when_paused_and_ends()
    {
        var m = new SoundMixer();
        m.PlayOneShot(new BellSound(seconds: 0.5f));
        Assert.True(Rms(m, 4410) > 0.01);
        Rms(m, 44100);
        Assert.True(m.IsSilent);
    }
}
