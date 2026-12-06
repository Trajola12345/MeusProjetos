namespace Atmosphere.Core.Audio;

/// <summary>
/// Banco de "estalos" de ruído com decaimento exponencial (gotas, estalos de lenha...).
/// Cada evento vai para um barramento estéreo com filtro passa-faixa próprio; assim o custo
/// é fixo, não importa quantos eventos estejam soando.
/// </summary>
public sealed class NoiseBurstBank
{
    private struct Voice { public float Env, Decay, PanL, PanR; public int Bus; public bool Active; }

    private readonly FastRandom _r;
    private readonly Voice[] _voices;
    private readonly Biquad[] _busL, _busR;
    private readonly float[] _inL, _inR;

    public NoiseBurstBank(FastRandom r, int maxVoices, params (float Freq, float Q)[] buses)
    {
        _r = r;
        _voices = new Voice[maxVoices];
        _busL = buses.Select(b => new Biquad(BiquadType.BandPass, b.Freq, b.Q, 44100)).ToArray();
        _busR = buses.Select(b => new Biquad(BiquadType.BandPass, b.Freq, b.Q, 44100)).ToArray();
        _inL = new float[buses.Length];
        _inR = new float[buses.Length];
    }

    public int BusCount => _busL.Length;

    public void Trigger(float amplitude, float decaySeconds, float pan, int bus)
    {
        for (var i = 0; i < _voices.Length; i++)
        {
            if (_voices[i].Active) continue;
            var a = pan * MathF.PI / 2;
            _voices[i] = new Voice
            {
                Active = true,
                Env = amplitude,
                Decay = MathF.Exp(-1f / (decaySeconds * 44100f)),
                PanL = MathF.Cos(a),
                PanR = MathF.Sin(a),
                Bus = Math.Clamp(bus, 0, _busL.Length - 1),
            };
            return;
        }
    }

    public void Process(out float left, out float right)
    {
        Array.Clear(_inL);
        Array.Clear(_inR);
        for (var i = 0; i < _voices.Length; i++)
        {
            ref var v = ref _voices[i];
            if (!v.Active) continue;
            var s = _r.White() * v.Env;
            _inL[v.Bus] += s * v.PanL;
            _inR[v.Bus] += s * v.PanR;
            v.Env *= v.Decay;
            if (v.Env < 1e-4f) v.Active = false;
        }
        left = right = 0;
        for (var b = 0; b < _busL.Length; b++)
        {
            left += _busL[b].Process(_inL[b]);
            right += _busR[b].Process(_inR[b]);
        }
    }
}

/// <summary>Banco de tons senoidais curtos com glissando (bolhas, pingos metálicos, pássaros, bipes).</summary>
public sealed class ToneBank
{
    private struct Voice
    {
        public bool Active;
        public float Phase, Freq, FreqMul, Amp, Decay, Age, Attack, PanL, PanR, Harmonic;
    }

    private readonly Voice[] _voices;
    public ToneBank(int maxVoices) => _voices = new Voice[maxVoices];

    /// <param name="glide">Multiplicador de frequência por segundo (1 = fixo, 2 = sobe uma oitava por segundo).</param>
    public void Trigger(float freq, float glide, float amplitude, float decaySeconds, float pan, float attackSeconds = 0.002f, float harmonic = 0f)
    {
        for (var i = 0; i < _voices.Length; i++)
        {
            if (_voices[i].Active) continue;
            var a = pan * MathF.PI / 2;
            _voices[i] = new Voice
            {
                Active = true, Phase = 0, Freq = freq,
                FreqMul = MathF.Pow(glide, 1f / 44100f),
                Amp = amplitude,
                Decay = MathF.Exp(-1f / (decaySeconds * 44100f)),
                Attack = Math.Max(1f, attackSeconds * 44100f),
                Age = 0, PanL = MathF.Cos(a), PanR = MathF.Sin(a), Harmonic = harmonic,
            };
            return;
        }
    }

    public void Process(out float left, out float right)
    {
        left = right = 0;
        for (var i = 0; i < _voices.Length; i++)
        {
            ref var v = ref _voices[i];
            if (!v.Active) continue;
            v.Phase += v.Freq / 44100f;
            if (v.Phase > 1f) v.Phase -= 1f;
            v.Freq *= v.FreqMul;
            var att = v.Age < v.Attack ? v.Age / v.Attack : 1f;
            var p = v.Phase * 2 * MathF.PI;
            var s = (MathF.Sin(p) + v.Harmonic * MathF.Sin(2 * p)) * v.Amp * att;
            left += s * v.PanL;
            right += s * v.PanR;
            v.Age++;
            if (v.Age >= v.Attack) v.Amp *= v.Decay;
            if (v.Amp < 1e-4f || v.Freq > 18000f) v.Active = false;
        }
    }
}
