namespace Atmosphere.Core.Audio;

/// <summary>Gerador pseudoaleatório rápido (xorshift) — determinístico por semente, sem alocação.</summary>
public sealed class FastRandom
{
    private ulong _s;
    public FastRandom(ulong seed) => _s = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;

    public ulong NextULong()
    {
        _s ^= _s << 13;
        _s ^= _s >> 7;
        _s ^= _s << 17;
        return _s;
    }

    /// <summary>[0, 1)</summary>
    public float Next() => (NextULong() >> 40) * (1f / (1 << 24));
    /// <summary>[-1, 1)</summary>
    public float White() => Next() * 2f - 1f;
    public float Range(float min, float max) => min + (max - min) * Next();
    public bool Chance(float p) => Next() < p;
    /// <summary>Intervalo até o próximo evento de um processo de Poisson com taxa <paramref name="ratePerSecond"/>.</summary>
    public float ExpInterval(float ratePerSecond) => -MathF.Log(1f - Next() + 1e-9f) / ratePerSecond;
}

public sealed class OnePoleLowPass
{
    private float _a, _y;
    public OnePoleLowPass(float cutoff, float sampleRate) => SetCutoff(cutoff, sampleRate);
    public void SetCutoff(float cutoff, float sampleRate) => _a = 1f - MathF.Exp(-2f * MathF.PI * cutoff / sampleRate);
    public float Process(float x) => _y += _a * (x - _y);
}

public sealed class OnePoleHighPass
{
    private readonly OnePoleLowPass _lp;
    public OnePoleHighPass(float cutoff, float sampleRate) => _lp = new OnePoleLowPass(cutoff, sampleRate);
    public float Process(float x) => x - _lp.Process(x);
}

public enum BiquadType { LowPass, HighPass, BandPass }

/// <summary>Filtro biquad (fórmulas RBJ). Coeficientes podem ser recalculados em tempo real.</summary>
public sealed class Biquad
{
    private float _b0, _b1, _b2, _a1, _a2, _z1, _z2;
    private readonly BiquadType _type;
    private readonly float _fs;

    public Biquad(BiquadType type, float freq, float q, float sampleRate)
    {
        _type = type;
        _fs = sampleRate;
        Set(freq, q);
    }

    public void Set(float freq, float q)
    {
        freq = Math.Clamp(freq, 10f, _fs * 0.45f);
        var w = 2 * Math.PI * freq / _fs;
        var cos = Math.Cos(w);
        var alpha = Math.Sin(w) / (2 * Math.Max(q, 0.05));
        double b0, b1, b2;
        switch (_type)
        {
            case BiquadType.LowPass: b0 = (1 - cos) / 2; b1 = 1 - cos; b2 = (1 - cos) / 2; break;
            case BiquadType.HighPass: b0 = (1 + cos) / 2; b1 = -(1 + cos); b2 = (1 + cos) / 2; break;
            default: b0 = alpha; b1 = 0; b2 = -alpha; break; // passa-faixa, ganho 0 dB no pico
        }
        var a0 = 1 + alpha;
        _b0 = (float)(b0 / a0); _b1 = (float)(b1 / a0); _b2 = (float)(b2 / a0);
        _a1 = (float)(-2 * cos / a0); _a2 = (float)((1 - alpha) / a0);
    }

    public float Process(float x)
    {
        var y = _b0 * x + _z1;
        _z1 = _b1 * x - _a1 * y + _z2;
        _z2 = _b2 * x - _a2 * y;
        return y;
    }
}

/// <summary>Ruído rosa (filtro de Paul Kellet).</summary>
public sealed class PinkNoise
{
    private readonly FastRandom _r;
    private float _b0, _b1, _b2, _b3, _b4, _b5, _b6;
    public PinkNoise(FastRandom r) => _r = r;

    public float Next()
    {
        var w = _r.White();
        _b0 = 0.99886f * _b0 + w * 0.0555179f;
        _b1 = 0.99332f * _b1 + w * 0.0750759f;
        _b2 = 0.96900f * _b2 + w * 0.1538520f;
        _b3 = 0.86650f * _b3 + w * 0.3104856f;
        _b4 = 0.55000f * _b4 + w * 0.5329522f;
        _b5 = -0.7616f * _b5 - w * 0.0168980f;
        var p = _b0 + _b1 + _b2 + _b3 + _b4 + _b5 + _b6 + w * 0.5362f;
        _b6 = w * 0.115926f;
        return p * 0.11f;
    }
}

/// <summary>Ruído marrom (integração com vazamento), grave e encorpado.</summary>
public sealed class BrownNoise
{
    private readonly FastRandom _r;
    private float _y;
    public BrownNoise(FastRandom r) => _r = r;
    public float Next()
    {
        _y = (_y + 0.02f * _r.White()) / 1.02f;
        return _y * 3.5f;
    }
}

/// <summary>Valor que deriva lentamente entre alvos aleatórios (rajadas, variações naturais).</summary>
public sealed class Drift
{
    private readonly FastRandom _r;
    private readonly float _min, _max, _minHold, _maxHold, _fs;
    private float _value, _target, _coef;
    private int _countdown;

    public Drift(FastRandom r, float min, float max, float minHoldSeconds, float maxHoldSeconds, float sampleRate)
    {
        _r = r; _min = min; _max = max; _minHold = minHoldSeconds; _maxHold = maxHoldSeconds; _fs = sampleRate;
        _value = _target = r.Range(min, max);
        Retarget();
    }

    public float Value => _value;

    public float Next()
    {
        if (--_countdown <= 0) Retarget();
        _value += _coef * (_target - _value);
        return _value;
    }

    private void Retarget()
    {
        _target = _r.Range(_min, _max);
        var hold = _r.Range(_minHold, _maxHold);
        _countdown = Math.Max(1, (int)(hold * _fs));
        _coef = 1f - MathF.Exp(-3f / (hold * _fs)); // chega ~95% do alvo no tempo de permanência
    }
}

public static class Mix
{
    /// <summary>Saturação suave para evitar estalos se a soma passar de 1.</summary>
    public static float SoftClip(float x) => x < -3f ? -1f : x > 3f ? 1f : x * (27f + x * x) / (27f + 9f * x * x);
    public static (float L, float R) Pan(float x, float pan) // pan 0 = esquerda, 1 = direita
    {
        var a = pan * MathF.PI / 2;
        return (x * MathF.Cos(a), x * MathF.Sin(a));
    }
}
