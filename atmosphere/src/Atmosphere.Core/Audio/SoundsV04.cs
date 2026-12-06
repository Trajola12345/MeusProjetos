namespace Atmosphere.Core.Audio;

// Sons da v0.4 (mesmas regras: síntese em tempo real, sem gravações).

/// <summary>Café: murmúrio de conversas (vozes "sem palavras" por formantes), xícaras e colheres, máquina de espresso.</summary>
public sealed class CafeSound : ProceduralSound
{
    private sealed class Talker
    {
        private readonly FastRandom _r;
        private readonly PinkNoise _src;
        private readonly Biquad _f1, _f2;
        private readonly OnePoleLowPass _envLp = new(9f, 44100f);
        private float _syll, _phrase, _gate, _pan, _amp, _pitchSet;
        public float PanL, PanR;
        public Talker(FastRandom r)
        {
            _r = r; _src = new PinkNoise(r);
            _f1 = new Biquad(BiquadType.BandPass, 500, 3f, 44100f);
            _f2 = new Biquad(BiquadType.BandPass, 1500, 4f, 44100f);
            _phrase = r.Range(0.5f, 4f);
            NewVoice();
        }
        private void NewVoice()
        {
            _pan = _r.Range(0.1f, 0.9f); var a = _pan * MathF.PI / 2; PanL = MathF.Cos(a); PanR = MathF.Sin(a);
            _amp = _r.Range(0.35f, 1f); _pitchSet = _r.Range(0.85f, 1.25f);
        }
        public float Next()
        {
            const float dt = 1f / 44100f;
            _phrase -= dt;
            if (_phrase <= 0)
            {
                _gate = _gate > 0 ? 0 : 1;
                _phrase = _gate > 0 ? _r.Range(1.5f, 6f) : _r.Range(0.6f, 4f);
                if (_gate > 0 && _r.Chance(0.3f)) NewVoice();
            }
            _syll -= dt;
            float target = 0;
            if (_syll <= 0)
            {
                _syll = _r.Range(0.12f, 0.28f); // ~4-6 sílabas por segundo
                _f1.Set(_r.Range(350, 800) * _pitchSet, 3f);
                _f2.Set(_r.Range(1000, 2400) * _pitchSet, 4f);
            }
            target = _gate * (_syll > 0.05f ? 1f : 0.15f);
            var env = _envLp.Process(target);
            var x = _src.Next();
            return (_f1.Process(x) + 0.6f * _f2.Process(x)) * env * _amp;
        }
    }

    private readonly Talker[] _talkers;
    private readonly Biquad _roomL, _roomR;
    private readonly PinkNoise _bedL, _bedR;
    private readonly ToneBank _clinks = new(16);
    private readonly PinkNoise _steamSrc;
    private readonly Biquad _steamBp;
    private float _nextClink, _steamLeft, _nextSteam;

    public CafeSound(int seed = 21) : base(seed)
    {
        _talkers = Enumerable.Range(0, 9).Select(_ => new Talker(Rng)).ToArray();
        _roomL = new Biquad(BiquadType.LowPass, 2600, 0.7f, Fs); _roomR = new Biquad(BiquadType.LowPass, 2600, 0.7f, Fs);
        _bedL = new PinkNoise(Rng); _bedR = new PinkNoise(Rng);
        _steamSrc = new PinkNoise(Rng); _steamBp = new Biquad(BiquadType.BandPass, 3500, 0.8f, Fs);
        _nextClink = Rng.Range(0.5f, 2f); _nextSteam = Rng.Range(20f, 60f);
    }

    protected override float OutputGain => 7.2f;

    protected override void Frame(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        float vl = 0, vr = 0;
        foreach (var t in _talkers) { var s = t.Next(); vl += s * t.PanL; vr += s * t.PanR; }
        vl = _roomL.Process(vl) * 0.35f; vr = _roomR.Process(vr) * 0.35f;

        _nextClink -= dt;
        if (_nextClink <= 0)
        {
            var f = Rng.Range(2200, 4800);
            var pan = Rng.Next();
            var n = Rng.Chance(0.4f) ? 3 : 1; // colher batendo na xícara
            for (var i = 0; i < n; i++) _clinks.Trigger(f * Rng.Range(0.98f, 1.02f), 1f, Rng.Range(0.01f, 0.035f), Rng.Range(0.05f, 0.2f), pan, 0.0005f, 0.35f);
            _nextClink = Rng.ExpInterval(0.5f);
        }
        _clinks.Process(out var cl, out var cr);

        float steam = 0;
        _nextSteam -= dt;
        if (_nextSteam <= 0) { _steamLeft = Rng.Range(2f, 5f); _nextSteam = Rng.Range(40f, 120f); }
        if (_steamLeft > 0) { _steamLeft -= dt; steam = _steamBp.Process(_steamSrc.Next()) * 0.05f * MathF.Min(1f, _steamLeft); }

        l = vl + cl + steam + _bedL.Next() * 0.01f;
        r = vr + cr + steam * 0.6f + _bedR.Next() * 0.01f;
    }
}

/// <summary>Trem: ronco do vagão + "ta-tum ta-tum" das rodas nas emendas dos trilhos, com balanço suave.</summary>
public sealed class TrainSound : ProceduralSound
{
    private readonly BrownNoise _brownL, _brownR;
    private readonly OnePoleLowPass _rumbleL, _rumbleR;
    private readonly PinkNoise _midL, _midR;
    private readonly Biquad _midBpL, _midBpR;
    private readonly NoiseBurstBank _clacks;
    private readonly ToneBank _thumps = new(8);
    private readonly Drift _speed, _sway;
    private float _t, _nextGroup;
    private readonly Queue<float> _pending = new();

    public TrainSound(int seed = 22) : base(seed)
    {
        _brownL = new BrownNoise(Rng); _brownR = new BrownNoise(Rng);
        _rumbleL = new OnePoleLowPass(140, Fs); _rumbleR = new OnePoleLowPass(140, Fs);
        _midL = new PinkNoise(Rng); _midR = new PinkNoise(Rng);
        _midBpL = new Biquad(BiquadType.BandPass, 700, 0.8f, Fs); _midBpR = new Biquad(BiquadType.BandPass, 760, 0.8f, Fs);
        _clacks = new NoiseBurstBank(Rng, 16, (500, 1.5f), (1300, 1.8f), (2600, 2f));
        _speed = new Drift(Rng, 0.92f, 1.08f, 8f, 20f, Fs);
        _sway = new Drift(Rng, 0.8f, 1.1f, 1f, 3f, Fs);
        _nextGroup = 0.5f;
    }

    protected override float OutputGain => 0.42f;

    protected override void Frame(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        _t += dt;
        var speed = _speed.Next();
        _nextGroup -= dt;
        if (_nextGroup <= 0)
        {
            // dois truques passando pela emenda: ta-tum ... ta-tum
            var gap = 0.11f / speed;
            foreach (var o in new[] { 0f, gap, 0.42f / speed, 0.42f / speed + gap }) _pending.Enqueue(_t + o);
            _nextGroup = 1.7f / speed;
        }
        while (_pending.Count > 0 && _pending.Peek() <= _t)
        {
            _pending.Dequeue();
            for (var b = 0; b < 3; b++) _clacks.Trigger(Rng.Range(0.25f, 0.45f), Rng.Range(0.01f, 0.03f), Rng.Range(0.4f, 0.6f), b);
            _thumps.Trigger(Rng.Range(60, 80), 0.7f, 0.25f, 0.08f, 0.5f, 0.001f);
        }
        _clacks.Process(out var cl, out var cr);
        _thumps.Process(out var tl, out var tr);
        var sway = _sway.Next();
        l = _rumbleL.Process(_brownL.Next()) * 2.2f * sway + _midBpL.Process(_midL.Next()) * 0.08f + cl + tl;
        r = _rumbleR.Process(_brownR.Next()) * 2.2f * sway + _midBpR.Process(_midR.Next()) * 0.08f + cr + tr;
    }
}

/// <summary>Cidade à noite, ao longe: trânsito distante, carros passando de um lado para o outro, buzina rara.</summary>
public sealed class CitySound : ProceduralSound
{
    private sealed class Car
    {
        public float Time, Duration, Dir, Amp; public bool Active;
        public readonly Biquad Lp = new(BiquadType.LowPass, 600, 0.7f, 44100f);
        public PinkNoise Src = null!;
    }

    private readonly BrownNoise _bedL, _bedR;
    private readonly OnePoleLowPass _bedLpL, _bedLpR;
    private readonly Drift _swell;
    private readonly Car[] _cars = new Car[6];
    private readonly ToneBank _horns = new(6);
    private float _nextCar, _nextHorn;

    public CitySound(int seed = 23) : base(seed)
    {
        _bedL = new BrownNoise(Rng); _bedR = new BrownNoise(Rng);
        _bedLpL = new OnePoleLowPass(320, Fs); _bedLpR = new OnePoleLowPass(320, Fs);
        _swell = new Drift(Rng, 0.7f, 1.1f, 4f, 12f, Fs);
        for (var i = 0; i < _cars.Length; i++) _cars[i] = new Car { Src = new PinkNoise(Rng) };
        _nextCar = 1f; _nextHorn = Rng.Range(25f, 70f);
    }

    protected override float OutputGain => 0.55f;

    protected override void Frame(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        _nextCar -= dt;
        if (_nextCar <= 0)
        {
            var c = _cars.FirstOrDefault(x => !x.Active);
            if (c != null) { c.Active = true; c.Time = 0; c.Duration = Rng.Range(3f, 7f); c.Dir = Rng.Chance(0.5f) ? 1 : -1; c.Amp = Rng.Range(0.15f, 0.45f); }
            _nextCar = Rng.ExpInterval(0.35f);
        }
        float cl = 0, cr = 0;
        foreach (var c in _cars)
        {
            if (!c.Active) continue;
            c.Time += dt;
            var p = c.Time / c.Duration;
            if (p >= 1) { c.Active = false; continue; }
            var env = MathF.Sin(p * MathF.PI); env *= env;
            var pan = c.Dir > 0 ? p : 1 - p;
            var s = c.Lp.Process(c.Src.Next()) * env * c.Amp;
            var a = pan * MathF.PI / 2;
            cl += s * MathF.Cos(a); cr += s * MathF.Sin(a);
        }
        _nextHorn -= dt;
        if (_nextHorn <= 0)
        {
            var pan = Rng.Next(); var f = Rng.Range(380, 470);
            _horns.Trigger(f, 1f, 0.018f, 0.25f, pan, 0.02f, 0.6f);
            _horns.Trigger(f * 1.26f, 1f, 0.014f, 0.25f, pan, 0.02f, 0.6f);
            _nextHorn = Rng.Range(30f, 90f);
        }
        _horns.Process(out var hl, out var hr);
        var k = _swell.Next();
        l = _bedLpL.Process(_bedL.Next()) * 1.6f * k + cl + hl;
        r = _bedLpR.Process(_bedR.Next()) * 1.6f * k + cr + hr;
    }
}

/// <summary>Debaixo d'água: pressão grave abafada e bolhas subindo em grupos.</summary>
public sealed class BubblesSound : ProceduralSound
{
    private readonly BrownNoise _bedL, _bedR;
    private readonly OnePoleLowPass _lpL, _lpR;
    private readonly ToneBank _bubbles = new(32);
    private readonly Drift _current;
    private float _nextCluster, _clusterLeft, _clusterPan, _nextBubble;

    public BubblesSound(int seed = 24) : base(seed)
    {
        _bedL = new BrownNoise(Rng); _bedR = new BrownNoise(Rng);
        _lpL = new OnePoleLowPass(260, Fs); _lpR = new OnePoleLowPass(260, Fs);
        _current = new Drift(Rng, 0.75f, 1.1f, 3f, 8f, Fs);
        _nextCluster = 0.5f;
    }

    protected override float OutputGain => 0.36f;

    protected override void Frame(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        _nextCluster -= dt;
        if (_nextCluster <= 0) { _clusterLeft = Rng.Range(0.3f, 1.6f); _clusterPan = Rng.Next(); _nextCluster = Rng.Range(1.5f, 6f); }
        _nextBubble -= dt;
        var rate = _clusterLeft > 0 ? 18f : 1.2f;
        if (_clusterLeft > 0) _clusterLeft -= dt;
        if (_nextBubble <= 0)
        {
            var size = Rng.Next();
            var f = 350 + (1 - size) * 1100;
            _bubbles.Trigger(f, Rng.Range(4f, 12f), Rng.Range(0.02f, 0.06f) * (0.5f + size), Rng.Range(0.015f, 0.045f),
                Math.Clamp(_clusterPan + Rng.Range(-0.15f, 0.15f), 0, 1), 0.002f);
            _nextBubble = Rng.ExpInterval(rate);
        }
        _bubbles.Process(out var bl, out var br);
        var k = _current.Next();
        l = _lpL.Process(_bedL.Next()) * 2.2f * k + bl;
        r = _lpR.Process(_bedR.Next()) * 2.2f * k + br;
    }
}
