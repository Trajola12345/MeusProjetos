namespace Atmosphere.Core.Audio;

/// <summary>
/// Mixer de canais com volume individual, volume geral e "abaixar" (ducking) automático.
/// Toda mudança de volume é feita com rampa curta, sem estalos.
/// É uma ISoundSource: o motor de áudio do Windows só precisa tocá-la.
/// </summary>
public sealed class SoundMixer : ISoundSource
{
    private sealed class Channel
    {
        public required Func<ISoundSource> Factory;
        public ISoundSource? Source;
        public float Gain, Target;
        public bool OneShot;
    }

    private const float RampPerSample = 1f / (44100f * 0.6f); // ~0,6 s de fade
    private readonly object _gate = new();
    private readonly Dictionary<string, Channel> _channels = new();
    private readonly List<Channel> _oneShots = new();
    private float[] _scratch = new float[4096];
    private float _master = 0f, _masterTarget = 0.64f, _duck = 1f, _duckTarget = 1f;
    private bool _paused = true;

    public int SampleRate => 44100;

    /// <summary>Volume do canal: 0 desliga. Curva perceptual (quadrática).</summary>
    public void SetChannel(string id, Func<ISoundSource> factory, double volume)
    {
        lock (_gate)
        {
            if (!_channels.TryGetValue(id, out var ch))
                _channels[id] = ch = new Channel { Factory = factory };
            ch.Target = Perceptual(volume);
        }
    }

    public void SetVolume(string id, double volume)
    {
        lock (_gate) if (_channels.TryGetValue(id, out var ch)) ch.Target = Perceptual(volume);
    }

    public void MuteAll()
    {
        lock (_gate) foreach (var ch in _channels.Values) ch.Target = 0;
    }

    public double MasterVolume
    {
        set { lock (_gate) _masterTarget = Perceptual(value); }
    }

    /// <summary>Abaixa tudo (ex.: microfone em uso). O som volta suavemente quando desligado.</summary>
    public bool Ducked
    {
        get { lock (_gate) return _duckTarget < 1f; }
        set { lock (_gate) _duckTarget = value ? 0f : 1f; }
    }

    public bool Paused
    {
        get { lock (_gate) return _paused; }
        set { lock (_gate) _paused = value; }
    }

    /// <summary>Toca um som curto por cima de tudo (ex.: sino do Pomodoro). Ignora pausa e ducking.</summary>
    public void PlayOneShot(ISoundSource source, double volume = 0.7)
    {
        lock (_gate) _oneShots.Add(new Channel { Factory = () => source, Source = source, Gain = Perceptual(volume), Target = Perceptual(volume), OneShot = true });
    }

    /// <summary>Verdadeiro quando não há nada audível nem fades em andamento (o dispositivo pode ser desligado).</summary>
    public bool IsSilent
    {
        get
        {
            lock (_gate)
                return _oneShots.Count == 0 && (_master < 1e-4f && _paused || _channels.Values.All(c => c.Gain < 1e-4f && c.Target <= 0f));
        }
    }

    public bool HasAudibleChannels
    {
        get { lock (_gate) return _channels.Values.Any(c => c.Target > 0); }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        Array.Clear(buffer, offset, count);
        lock (_gate)
        {
            if (_scratch.Length < count) _scratch = new float[count];
            var masterTarget = _paused ? 0f : _masterTarget;

            foreach (var ch in _channels.Values)
            {
                if (ch.Gain <= 0f && ch.Target <= 0f) continue;
                if (ch.Source == null)
                {
                    try { ch.Source = ch.Factory(); }
                    catch { ch.Source = Silence.Instance; ch.Target = 0; ch.Gain = 0; continue; } // arquivo ausente ou inválido
                }
                ch.Source.Read(_scratch, 0, count);
                for (var i = 0; i < count; i += 2)
                {
                    ch.Gain = Approach(ch.Gain, ch.Target);
                    buffer[offset + i] += _scratch[i] * ch.Gain;
                    buffer[offset + i + 1] += _scratch[i + 1] * ch.Gain;
                }
            }

            for (var i = 0; i < count; i += 2)
            {
                _master = Approach(_master, masterTarget);
                _duck = Approach(_duck, _duckTarget);
                var g = _master * _duck;
                buffer[offset + i] *= g;
                buffer[offset + i + 1] *= g;
            }

            for (var k = _oneShots.Count - 1; k >= 0; k--)
            {
                var shot = _oneShots[k];
                var n = shot.Source!.Read(_scratch, 0, count);
                for (var i = 0; i < n; i++) buffer[offset + i] += _scratch[i] * shot.Gain;
                if (n < count) _oneShots.RemoveAt(k);
            }

            for (var i = 0; i < count; i++) buffer[offset + i] = Mix.SoftClip(buffer[offset + i]);
        }
        return count;
    }

    private static float Approach(float v, float target) =>
        v < target ? Math.Min(target, v + RampPerSample) : v > target ? Math.Max(target, v - RampPerSample) : v;

    private static float Perceptual(double v) => (float)Math.Pow(Math.Clamp(v, 0, 1), 2);
}

/// <summary>Sino suave (som finito) para marcar o fim de foco/pausa no Pomodoro.</summary>
public sealed class BellSound : ISoundSource
{
    private readonly (float F, float A, float Decay)[] _partials;
    private int _n;
    private readonly int _length;

    public BellSound(float fundamental = 660f, float seconds = 3.5f)
    {
        // Parciais inarmônicas típicas de sino.
        _partials = new[] { (fundamental, 0.5f, 1.6f), (fundamental * 2.0f, 0.25f, 1.1f), (fundamental * 2.76f, 0.18f, 0.8f), (fundamental * 5.4f, 0.08f, 0.4f), (fundamental * 0.5f, 0.15f, 2.2f) };
        _length = (int)(seconds * 44100);
    }

    public int SampleRate => 44100;

    public int Read(float[] buffer, int offset, int count)
    {
        var written = 0;
        for (var i = 0; i < count - 1 && _n < _length; i += 2, _n++)
        {
            var t = _n / 44100f;
            var s = 0f;
            foreach (var (f, a, d) in _partials) s += a * MathF.Sin(2 * MathF.PI * f * t) * MathF.Exp(-t / d);
            s *= Math.Min(1f, t / 0.004f) * 0.5f;
            buffer[offset + i] = s;
            buffer[offset + i + 1] = s;
            written += 2;
        }
        return written;
    }
}

internal sealed class Silence : ISoundSource
{
    public static readonly Silence Instance = new();
    public int SampleRate => 44100;
    public int Read(float[] buffer, int offset, int count) { Array.Clear(buffer, offset, count); return count; }
}
