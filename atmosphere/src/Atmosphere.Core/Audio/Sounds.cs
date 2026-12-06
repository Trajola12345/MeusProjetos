namespace Atmosphere.Core.Audio;

// Todos os sons abaixo são sintetizados em tempo real a partir de ruído e osciladores.
// Não usam gravações (sem direitos de terceiros) e nunca se repetem em loop.

/// <summary>Chuva: leito de ruído + milhares de gotas individuais com timbres variados.</summary>
public class RainSound : ProceduralSound
{
    private readonly PinkNoise _pinkL, _pinkR;
    private readonly OnePoleHighPass _hpL, _hpR;
    private readonly Biquad _lpL, _lpR;
    private readonly Drift _intensity;
    private readonly NoiseBurstBank _drops;
    private readonly ToneBank _drips;
    private readonly float _dropRate, _bedGain, _dripRate, _dropGain;
    private float _nextDrop, _nextDrip;

    public RainSound(int seed = 1, float intensity = 1f, bool onRoof = false) : base(seed)
    {
        _pinkL = new PinkNoise(Rng); _pinkR = new PinkNoise(Rng);
        _hpL = new OnePoleHighPass(onRoof ? 120 : 350, Fs); _hpR = new OnePoleHighPass(onRoof ? 120 : 350, Fs);
        var bedCut = onRoof ? 2200f : 7000f;
        _lpL = new Biquad(BiquadType.LowPass, bedCut, 0.6f, Fs); _lpR = new Biquad(BiquadType.LowPass, bedCut, 0.6f, Fs);
        _intensity = new Drift(Rng, 0.75f, 1.05f, 3f, 9f, Fs);
        _drops = onRoof
            ? new NoiseBurstBank(Rng, 96, (700, 1.2f), (1400, 1.4f), (2600, 1.5f))
            : new NoiseBurstBank(Rng, 96, (1900, 1.0f), (3600, 1.2f), (6200, 1.3f));
        _drips = new ToneBank(8);
        _dropRate = (onRoof ? 220 : 160) * intensity;
        _dropGain = onRoof ? 2.2f : 1.6f;
        _bedGain = (onRoof ? 0.9f : 0.55f) * MathF.Sqrt(intensity);
        _dripRate = onRoof ? 0.8f : 0.15f;
        _nextDrop = Rng.ExpInterval(_dropRate);
        _nextDrip = Rng.ExpInterval(_dripRate);
    }

    protected override float OutputGain => 1.1f;

    protected override void Frame(out float l, out float r)
    {
        var k = _intensity.Next();
        const float dt = 1f / 44100f;

        _nextDrop -= dt;
        while (_nextDrop <= 0)
        {
            var size = MathF.Pow(Rng.Next(), 3f); // muitas gotas pequenas, poucas grandes
            _drops.Trigger((0.08f + 0.9f * size) * _dropGain, Rng.Range(0.0015f, 0.012f), Rng.Next(), (int)(Rng.Next() * _drops.BusCount));
            _nextDrop += Rng.ExpInterval(_dropRate * k);
        }
        _nextDrip -= dt;
        if (_nextDrip <= 0)
        {
            _drips.Trigger(Rng.Range(1100, 2600), 0.6f, Rng.Range(0.02f, 0.06f), Rng.Range(0.03f, 0.08f), Rng.Next());
            _nextDrip = Rng.ExpInterval(_dripRate);
        }

        _drops.Process(out var dl, out var dr);
        _drips.Process(out var tl, out var tr);
        l = _lpL.Process(_hpL.Process(_pinkL.Next())) * _bedGain * k + dl + tl;
        r = _lpR.Process(_hpR.Process(_pinkR.Next())) * _bedGain * k + dr + tr;
    }
}

/// <summary>Vento: ruído em faixa com centro e intensidade variando em rajadas.</summary>
public class WindSound : ProceduralSound
{
    private readonly FastRandom _nr;
    private readonly Biquad _bpL, _bpR, _whistle;
    private readonly BrownNoise _brown;
    private readonly OnePoleLowPass _rumble;
    private readonly Drift _gust, _centerL, _centerR, _q;
    private readonly float _strength;
    private int _tick;

    public WindSound(int seed = 2, float strength = 1f) : base(seed)
    {
        _nr = Rng;
        _strength = strength;
        _bpL = new Biquad(BiquadType.BandPass, 500, 1.2f, Fs);
        _bpR = new Biquad(BiquadType.BandPass, 500, 1.2f, Fs);
        _whistle = new Biquad(BiquadType.BandPass, 1500, 9f, Fs);
        _brown = new BrownNoise(Rng);
        _rumble = new OnePoleLowPass(140, Fs);
        _gust = new Drift(Rng, 0.15f, 1f, 1.5f, 5f, Fs);
        _centerL = new Drift(Rng, 260, 950, 1.2f, 4f, Fs);
        _centerR = new Drift(Rng, 260, 950, 1.2f, 4f, Fs);
        _q = new Drift(Rng, 0.7f, 2.2f, 2f, 6f, Fs);
    }

    protected override float OutputGain => 0.95f * _strength;

    protected override void Frame(out float l, out float r)
    {
        var g = _gust.Next();
        var cl = _centerL.Next(); var cr = _centerR.Next(); var q = _q.Next();
        if ((_tick++ & 63) == 0)
        {
            _bpL.Set(cl * (0.8f + 0.4f * g), q);
            _bpR.Set(cr * (0.8f + 0.4f * g), q);
            _whistle.Set(900 + 1400 * g, 9f);
        }
        var rumble = _rumble.Process(_brown.Next()) * 0.9f * g;
        var whistle = _whistle.Process(_nr.White()) * 0.25f * g * g * g;
        l = _bpL.Process(_nr.White()) * g + rumble + whistle * 0.7f;
        r = _bpR.Process(_nr.White()) * g + rumble + whistle * 0.3f;
    }
}

/// <summary>Trovões: estrondo grave com vários "rolos", às vezes com estalo próximo.</summary>
public sealed class ThunderGenerator
{
    private readonly FastRandom _r;
    private readonly BrownNoise _bL, _bR;
    private readonly Biquad _lpL, _lpR, _crackHp;
    private readonly float _minGap, _maxGap;
    private float _untilNext, _t, _duration, _crackAmp, _pan;
    private readonly (float T, float Attack, float Decay, float Amp)[] _bumps = new (float, float, float, float)[8];
    private int _bumpCount;
    private bool _active;

    public ThunderGenerator(FastRandom r, float minGapSeconds, float maxGapSeconds)
    {
        _r = r;
        _bL = new BrownNoise(r); _bR = new BrownNoise(r);
        _lpL = new Biquad(BiquadType.LowPass, 180, 0.7f, 44100);
        _lpR = new Biquad(BiquadType.LowPass, 180, 0.7f, 44100);
        _crackHp = new Biquad(BiquadType.HighPass, 900, 0.7f, 44100);
        _minGap = minGapSeconds; _maxGap = maxGapSeconds;
        _untilNext = r.Range(4f, 12f);
    }

    private void Start()
    {
        _active = true;
        _t = 0;
        var distance = _r.Next(); // 0 = perto, 1 = longe
        var cut = 110 + 260 * (1 - distance);
        _lpL.Set(cut, 0.7f); _lpR.Set(cut * _r.Range(0.9f, 1.1f), 0.7f);
        _crackAmp = distance < 0.3f ? _r.Range(0.5f, 1f) : 0f;
        _pan = _r.Range(0.2f, 0.8f);
        _bumpCount = 3 + (int)(_r.Next() * 5);
        var t = _r.Range(0f, 0.25f);
        var amp = 2.6f * (1.2f - distance * 0.6f);
        for (var i = 0; i < _bumpCount; i++)
        {
            _bumps[i] = (t, _r.Range(0.05f, 0.4f), _r.Range(0.6f, 2.6f), amp * _r.Range(0.5f, 1f));
            t += _r.Range(0.3f, 1.6f);
            amp *= 0.8f;
        }
        _duration = t + 6f;
    }

    public void Process(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        if (!_active)
        {
            _untilNext -= dt;
            if (_untilNext <= 0) Start();
            l = r = 0;
            return;
        }
        _t += dt;
        var env = 0f;
        for (var i = 0; i < _bumpCount; i++)
        {
            var (t0, at, de, a) = _bumps[i];
            var x = _t - t0;
            if (x < 0) continue;
            env += a * (x < at ? x / at : MathF.Exp(-(x - at) / de));
        }
        var rl = _lpL.Process(_bL.Next()) * env;
        var rr = _lpR.Process(_bR.Next()) * env;
        var crack = _t < 0.6f ? _crackHp.Process(_r.White()) * _crackAmp * MathF.Exp(-_t / 0.12f) : 0f;
        l = rl * (1.4f - _pan) + crack * (1 - _pan);
        r = rr * (0.4f + _pan) + crack * _pan;
        if (_t > _duration)
        {
            _active = false;
            _untilNext = _r.Range(_minGap, _maxGap);
        }
    }
}

/// <summary>Tempestade: chuva forte + vento em rajadas + trovões.</summary>
public sealed class StormSound : ProceduralSound
{
    private readonly RainSound _rain;
    private readonly WindSound _wind;
    private readonly ThunderGenerator _thunder;
    private readonly float[] _buf = new float[2];

    public StormSound(int seed = 3) : base(seed)
    {
        _rain = new RainSound(seed * 7 + 1, intensity: 2.2f, onRoof: false);
        _wind = new WindSound(seed * 7 + 2, strength: 0.7f);
        _thunder = new ThunderGenerator(Rng, 14f, 38f);
    }

    protected override void Frame(out float l, out float r)
    {
        _rain.Read(_buf, 0, 2);
        float rl = _buf[0], rr = _buf[1];
        _wind.Read(_buf, 0, 2);
        _thunder.Process(out var tl, out var tr);
        l = rl * 0.85f + _buf[0] * 0.6f + tl;
        r = rr * 0.85f + _buf[1] * 0.6f + tr;
    }
}

/// <summary>Mar: ondas que crescem, quebram e escorrem na areia, em duas "faixas" de praia.</summary>
public sealed class SeaSound : ProceduralSound
{
    private sealed class WaveLane
    {
        private readonly FastRandom _r;
        private readonly BrownNoise _brown;
        private readonly Biquad _lp;
        private readonly OnePoleHighPass _foamHp;
        private readonly OnePoleLowPass _envSmooth;
        private float _phase, _period, _amp;
        private int _tick;

        public WaveLane(FastRandom r, float startPhase)
        {
            _r = r;
            _brown = new BrownNoise(r);
            _lp = new Biquad(BiquadType.LowPass, 400, 0.7f, 44100);
            _foamHp = new OnePoleHighPass(2500, 44100);
            _envSmooth = new OnePoleLowPass(6, 44100);
            _phase = startPhase;
            NewWave();
        }

        private void NewWave()
        {
            _period = _r.Range(7f, 12.5f);
            _amp = _r.Range(0.55f, 1f);
        }

        public float Next()
        {
            _phase += 1f / (44100f * _period);
            if (_phase >= 1f) { _phase -= 1f; NewWave(); }
            var x = _phase;
            var raw = x < 0.38f ? MathF.Pow(x / 0.38f, 2.2f) : MathF.Exp(-(x - 0.38f) * 5.5f);
            var e = _envSmooth.Process(raw * _amp);
            if ((_tick++ & 31) == 0) _lp.Set(180 + 2600 * e * e, 0.6f);
            var body = _lp.Process(_brown.Next()) * (0.12f + 0.95f * e);
            var wash = x > 0.38f ? 1f : 0.3f;
            var foam = _foamHp.Process(_r.White()) * e * e * e * 0.22f * wash;
            return body + foam;
        }
    }

    private readonly WaveLane _a, _b;
    private readonly BrownNoise _surfL, _surfR;
    private readonly OnePoleLowPass _surfLpL, _surfLpR;

    public SeaSound(int seed = 4) : base(seed)
    {
        _a = new WaveLane(Rng, 0.1f);
        _b = new WaveLane(Rng, 0.6f);
        _surfL = new BrownNoise(Rng); _surfR = new BrownNoise(Rng);
        _surfLpL = new OnePoleLowPass(280, Fs); _surfLpR = new OnePoleLowPass(280, Fs);
    }

    protected override float OutputGain => 1.3f;

    protected override void Frame(out float l, out float r)
    {
        var a = _a.Next();
        var b = _b.Next();
        l = a * 0.8f + b * 0.35f + _surfLpL.Process(_surfL.Next()) * 0.3f;
        r = a * 0.35f + b * 0.8f + _surfLpR.Process(_surfR.Next()) * 0.3f;
    }
}

/// <summary>Lareira: chama grave, chiado leve, estalos e pequenas explosões da lenha.</summary>
public sealed class FireSound : ProceduralSound
{
    private readonly BrownNoise _brownL, _brownR;
    private readonly Biquad _roarL, _roarR;
    private readonly OnePoleHighPass _hissHp;
    private readonly Drift _flame, _crackleRate;
    private readonly NoiseBurstBank _crackles, _pops;
    private float _nextCrackle, _nextPop;
    private int _burstLeft;
    private float _burstPan;

    public FireSound(int seed = 5) : base(seed)
    {
        _brownL = new BrownNoise(Rng); _brownR = new BrownNoise(Rng);
        _roarL = new Biquad(BiquadType.LowPass, 420, 0.7f, Fs); _roarR = new Biquad(BiquadType.LowPass, 420, 0.7f, Fs);
        _hissHp = new OnePoleHighPass(3500, Fs);
        _flame = new Drift(Rng, 0.55f, 1f, 0.4f, 2.5f, Fs);
        _crackleRate = new Drift(Rng, 2f, 14f, 1f, 5f, Fs);
        _crackles = new NoiseBurstBank(Rng, 48, (2200, 0.8f), (4200, 0.9f));
        _pops = new NoiseBurstBank(Rng, 8, (900, 1.2f), (1500, 1.2f));
        _nextCrackle = 0.3f; _nextPop = 2f;
    }

    protected override float OutputGain => 1.4f;

    protected override void Frame(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        var f = _flame.Next();
        var rate = _crackleRate.Next();

        _nextCrackle -= dt;
        if (_nextCrackle <= 0)
        {
            if (_burstLeft <= 0) { _burstLeft = 1 + (int)(Rng.Next() * 6); _burstPan = Rng.Range(0.15f, 0.85f); }
            _crackles.Trigger(Rng.Range(0.2f, 1.6f) * MathF.Pow(Rng.Next(), 1.5f), Rng.Range(0.0003f, 0.0018f), _burstPan, Rng.Chance(0.6f) ? 0 : 1);
            _burstLeft--;
            _nextCrackle = _burstLeft > 0 ? Rng.Range(0.002f, 0.025f) : Rng.ExpInterval(rate);
        }
        _nextPop -= dt;
        if (_nextPop <= 0)
        {
            _pops.Trigger(Rng.Range(0.6f, 1.6f), Rng.Range(0.006f, 0.02f), Rng.Range(0.2f, 0.8f), Rng.Chance(0.5f) ? 0 : 1);
            _nextPop = Rng.ExpInterval(0.35f);
        }
        _crackles.Process(out var cl, out var cr);
        _pops.Process(out var pl, out var pr);
        var hiss = _hissHp.Process(Rng.White()) * 0.025f * f;
        l = _roarL.Process(_brownL.Next()) * 0.55f * f + hiss + cl + pl;
        r = _roarR.Process(_brownR.Next()) * 0.55f * f + hiss + cr + pr;
    }
}

/// <summary>Riacho: centenas de pequenas bolhas (tons que sobem) sobre um leito de água corrente.</summary>
public sealed class StreamSound : ProceduralSound
{
    private readonly ToneBank _bubbles = new(96);
    private readonly Biquad _bedL, _bedR;
    private readonly Drift _flow;
    private float _next;

    public StreamSound(int seed = 6) : base(seed)
    {
        _bedL = new Biquad(BiquadType.BandPass, 1100, 0.5f, Fs); _bedR = new Biquad(BiquadType.BandPass, 1300, 0.5f, Fs);
        _flow = new Drift(Rng, 0.7f, 1.1f, 1f, 4f, Fs);
    }

    protected override float OutputGain => 3.8f;

    protected override void Frame(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        var k = _flow.Next();
        _next -= dt;
        while (_next <= 0)
        {
            var f = 350f * MathF.Pow(2f, Rng.Next() * 2.6f); // 350 Hz – 2,1 kHz
            var life = Rng.Range(0.006f, 0.03f);
            _bubbles.Trigger(f, MathF.Pow(1.5f, 1f / life), 0.12f * (400f / f + 0.2f) * Rng.Range(0.3f, 1f), life / 2.5f, Rng.Next(), 0.001f);
            _next += Rng.ExpInterval(140 * k);
        }
        _bubbles.Process(out var bl, out var br);
        l = bl + _bedL.Process(Rng.White()) * 0.05f * k;
        r = br + _bedR.Process(Rng.White()) * 0.05f * k;
    }
}

/// <summary>Floresta: folhas ao vento e cantos de pássaros variados, espaçados.</summary>
public sealed class ForestSound : ProceduralSound
{
    private readonly Biquad _leavesHpL, _leavesHpR, _leavesLpL, _leavesLpR, _bedL, _bedR;
    private readonly Drift _breeze;
    private readonly ToneBank _birds = new(24);
    private readonly BirdScheduler[] _singers;

    private sealed class BirdScheduler
    {
        private readonly FastRandom _r;
        private float _wait, _gap, _pan, _amp, _base;
        private int _notes, _kind;
        public BirdScheduler(FastRandom r) { _r = r; _wait = r.Range(1f, 6f); }

        public void Tick(ToneBank bank)
        {
            _wait -= 1f / 44100f;
            if (_wait > 0) return;
            if (_notes <= 0)
            {
                _kind = (int)(_r.Next() * 3);
                _notes = _kind switch { 0 => 3 + (int)(_r.Next() * 5), 1 => 2, _ => 12 + (int)(_r.Next() * 12) };
                _pan = _r.Next();
                _amp = _r.Range(0.02f, 0.06f);
                _base = _r.Range(0.85f, 1.2f);
            }
            switch (_kind)
            {
                case 0: // piado ascendente
                    bank.Trigger(2700 * _base, 2.6f, _amp, 0.045f, _pan, 0.012f, 0.12f);
                    _gap = _r.Range(0.12f, 0.24f);
                    break;
                case 1: // assobio de duas notas
                    bank.Trigger((_notes == 2 ? 2300 : 1900) * _base, 0.85f, _amp * 0.8f, 0.12f, _pan, 0.04f, 0.05f);
                    _gap = 0.32f;
                    break;
                default: // trinado
                    bank.Trigger(4800 * _base, 0.7f, _amp * 0.55f, 0.012f, _pan, 0.003f, 0.1f);
                    _gap = 0.04f;
                    break;
            }
            _notes--;
            _wait = _notes > 0 ? _gap : _r.Range(3f, 11f);
        }
    }

    public ForestSound(int seed = 7) : base(seed)
    {
        _leavesHpL = new Biquad(BiquadType.HighPass, 1600, 0.7f, Fs); _leavesHpR = new Biquad(BiquadType.HighPass, 1600, 0.7f, Fs);
        _leavesLpL = new Biquad(BiquadType.LowPass, 7500, 0.7f, Fs); _leavesLpR = new Biquad(BiquadType.LowPass, 7500, 0.7f, Fs);
        _bedL = new Biquad(BiquadType.BandPass, 380, 0.8f, Fs); _bedR = new Biquad(BiquadType.BandPass, 420, 0.8f, Fs);
        _breeze = new Drift(Rng, 0.15f, 0.9f, 1.5f, 5f, Fs);
        _singers = new[] { new BirdScheduler(Rng), new BirdScheduler(Rng), new BirdScheduler(Rng) };
    }

    protected override float OutputGain => 7f;

    protected override void Frame(out float l, out float r)
    {
        var b = _breeze.Next();
        foreach (var s in _singers) s.Tick(_birds);
        _birds.Process(out var bl, out var br);
        var leaves = b * b * 0.12f;
        l = _leavesLpL.Process(_leavesHpL.Process(Rng.White())) * leaves + _bedL.Process(Rng.White()) * 0.06f * b + bl;
        r = _leavesLpR.Process(_leavesHpR.Process(Rng.White())) * leaves + _bedR.Process(Rng.White()) * 0.06f * b + br;
    }
}

/// <summary>Nave espacial: zumbido grave de motores com batimento lento, ar circulando e bipes raros.</summary>
public sealed class ShipHumSound : ProceduralSound
{
    private readonly BrownNoise _brown;
    private readonly OnePoleLowPass _lp;
    private readonly Biquad _airL, _airR;
    private readonly ToneBank _blips = new(6);
    private readonly Drift _swell;
    private double _t;
    private float _nextBlip;

    public ShipHumSound(int seed = 8) : base(seed)
    {
        _brown = new BrownNoise(Rng);
        _lp = new OnePoleLowPass(170, Fs);
        _airL = new Biquad(BiquadType.BandPass, 800, 0.6f, Fs); _airR = new Biquad(BiquadType.BandPass, 950, 0.6f, Fs);
        _swell = new Drift(Rng, 0.8f, 1f, 3f, 9f, Fs);
        _nextBlip = 5f;
    }

    protected override float OutputGain => 0.5f;

    protected override void Frame(out float l, out float r)
    {
        _t += 1.0 / 44100.0;
        var s = _swell.Next();
        var t = (float)(_t % 10000.0);
        float Hum(float f0) =>
            0.30f * MathF.Sin(2 * MathF.PI * f0 * t) + 0.16f * MathF.Sin(2 * MathF.PI * f0 * 2 * t)
            + 0.08f * MathF.Sin(2 * MathF.PI * f0 * 3 * t) + 0.03f * MathF.Sin(2 * MathF.PI * f0 * 4 * t);
        _nextBlip -= 1f / 44100f;
        if (_nextBlip <= 0)
        {
            var pan = Rng.Next();
            _blips.Trigger(Rng.Chance(0.5f) ? 880 : 1320, 1f, 0.025f, 0.05f, pan, 0.003f);
            if (Rng.Chance(0.5f)) _blips.Trigger(1760, 1f, 0.015f, 0.04f, pan, 0.06f);
            _nextBlip = Rng.Range(7f, 20f);
        }
        _blips.Process(out var bl, out var br);
        var rumble = _lp.Process(_brown.Next()) * 0.5f;
        l = (Hum(55f) * s + rumble + _airL.Process(Rng.White()) * 0.03f) + bl;
        r = (Hum(55.35f) * s + rumble + _airR.Process(Rng.White()) * 0.03f) + br;
    }
}

/// <summary>Ruído marrom: som grave e constante, bom para foco e para mascarar barulhos.</summary>
public sealed class BrownNoiseSound : ProceduralSound
{
    private readonly BrownNoise _l, _r;
    public BrownNoiseSound(int seed = 9) : base(seed) { _l = new BrownNoise(Rng); _r = new BrownNoise(Rng); }
    protected override float OutputGain => 0.55f;
    protected override void Frame(out float l, out float r) { l = _l.Next(); r = _r.Next(); }
}
