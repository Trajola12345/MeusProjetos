namespace Atmosphere.Core.Audio;

/// <summary>
/// Música lo-fi composta na hora (v0.6): piano elétrico (FM) com acordes de jazz, baixo, bateria com swing,
/// melodia esparsa em pentatônica e chiado de vinil. Nenhuma gravação nem música de terceiros: tudo é
/// gerado por regras, e a sequência de acordes, o tom e os fills mudam o tempo todo, então nunca repete igual.
/// </summary>
public sealed class LofiSound : ProceduralSound
{
    // Progressões em graus (semitons a partir da tônica) — acordes de 4 a 5 notas, voicings fechados.
    private static readonly int[][][] Progressions =
    {
        new[] { new[] { 2, 5, 9, 12, 16 }, new[] { 7, 11, 14, 17, 21 }, new[] { 0, 4, 7, 11, 14 }, new[] { 9, 12, 16, 19, 23 } }, // ii9 V13 Imaj9 vi9
        new[] { new[] { 5, 9, 12, 16 }, new[] { 4, 7, 11, 14 }, new[] { 2, 5, 9, 12 }, new[] { 0, 4, 7, 11 } },                       // IVmaj7 iii7 ii7 Imaj7
        new[] { new[] { 9, 12, 16, 19, 23 }, new[] { 5, 9, 12, 16, 19 }, new[] { 0, 4, 7, 11, 14 }, new[] { 7, 11, 14, 17 } },     // vi9 IVmaj9 Imaj9 V7
        new[] { new[] { 0, 4, 7, 11, 14 }, new[] { 9, 12, 16, 19 }, new[] { 2, 5, 9, 12, 16 }, new[] { 7, 10, 14, 17, 21 } },      // Imaj9 vi7 ii9 V9sus
        new[] { new[] { 4, 7, 11, 14 }, new[] { 9, 12, 16, 19 }, new[] { 2, 5, 9, 12 }, new[] { 7, 11, 14, 17 } },                  // iii7 vi7 ii7 V7
    };
    private static readonly int[] Pentatonic = { 0, 2, 4, 7, 9 };
    private static readonly int[] Keys = { 57, 58, 60, 62, 63, 65 }; // A, Bb, C, D, Eb, F (tônica perto do dó central)

    private sealed class Ep // piano elétrico: FM 1:1 + "tine" 14:1 no ataque
    {
        public bool Active;
        public float PhaseC, PhaseM, PhaseT, Freq, Amp, Env, EnvMul, Mod, ModMul, Tine, TineMul, PanL, PanR, Delay;
    }

    private readonly Ep[] _ep = Enumerable.Range(0, 28).Select(_ => new Ep()).ToArray();
    private readonly float _bpm, _spb, _swing;
    private float _barPos;
    private int _step, _bar, _key, _prog, _lastMelody = -1;
    private bool _drumsOff;

    // bateria
    private float _kickEnv, _kickPhase, _kickFreq, _snareEnv, _snareTone, _hatEnv, _hatAmp;
    private readonly Biquad _snareBp, _hatHp1, _hatHp2;
    // baixo
    private float _bassPhase, _bassFreq, _bassEnv;
    private readonly OnePoleLowPass _bassLp = new(500f, Fs);
    // vinil e "fita"
    private readonly PinkNoise _hiss;
    private readonly OnePoleHighPass _hissHp = new(2500f, Fs);
    private float _crackle, _nextCrackle, _wowPhase, _flutterPhase, _duck = 1f;
    private readonly Biquad _toneL, _toneR;
    private readonly OnePoleLowPass _wobbleLp = new(0.3f, Fs);
    private int _filterTick;

    public LofiSound(int seed = 25) : base(seed)
    {
        _bpm = Rng.Range(70f, 82f);
        _spb = Fs * 60f / _bpm;
        _swing = Rng.Range(0.58f, 0.64f);
        _key = Keys[(int)(Rng.Next() * Keys.Length) % Keys.Length];
        _prog = (int)(Rng.Next() * Progressions.Length) % Progressions.Length;
        _snareBp = new Biquad(BiquadType.BandPass, 1800f, 0.9f, Fs);
        _hatHp1 = new Biquad(BiquadType.HighPass, 7000f, 0.7f, Fs);
        _hatHp2 = new Biquad(BiquadType.HighPass, 7000f, 0.7f, Fs);
        _hiss = new PinkNoise(Rng);
        _toneL = new Biquad(BiquadType.LowPass, 4200f, 0.6f, Fs);
        _toneR = new Biquad(BiquadType.LowPass, 4200f, 0.6f, Fs);
        _nextCrackle = Rng.ExpInterval(5f);
    }

    public float Bpm => _bpm;
    protected override float OutputGain => 0.75f;

    // Seno por tabela (fase em ciclos, 0..1): ~5x mais barato que MathF.Sin, erro inaudível.
    private const int TableSize = 4096;
    private static readonly float[] SinTable = Enumerable.Range(0, TableSize + 1).Select(i => MathF.Sin(2f * MathF.PI * i / TableSize)).ToArray();
    private static float Sin01(float phase)
    {
        phase -= MathF.Floor(phase);
        var x = phase * TableSize;
        var i = (int)x;
        return SinTable[i] + (SinTable[i + 1] - SinTable[i]) * (x - i);
    }

    private static float Hz(float midi) => 440f * MathF.Pow(2f, (midi - 69f) / 12f);

    private float StepTime(int s) => (s / 2 + (s % 2 == 0 ? 0f : _swing)) * _spb;

    private void PlayEp(float midi, float amp, float decaySeconds, float delaySeconds, float pan)
    {
        var v = _ep.FirstOrDefault(e => !e.Active) ?? _ep.OrderBy(e => e.Env).First();
        v.Active = true; v.PhaseC = v.PhaseM = v.PhaseT = 0;
        v.Freq = Hz(midi) * (1f + Rng.Range(-0.002f, 0.002f));
        v.Amp = amp; v.Env = 0; v.Delay = delaySeconds * Fs;
        v.EnvMul = MathF.Exp(-1f / (decaySeconds * Fs));
        v.Mod = 1.4f * MathF.Min(1f, amp * 2.2f); v.ModMul = MathF.Exp(-1f / (0.45f * Fs));
        v.Tine = 0.35f; v.TineMul = MathF.Exp(-1f / (0.03f * Fs));
        var a = pan * MathF.PI / 2; v.PanL = MathF.Cos(a); v.PanR = MathF.Sin(a);
    }

    private void OnStep()
    {
        var chord = Progressions[_prog][_bar % 4];
        var s = _step;

        // acordes: tempo 1 (dedilhado), às vezes antecipa no "e" do 2 ou repete no 3
        if (s == 0 || (s == 3 && Rng.Chance(0.35f)) || (s == 4 && Rng.Chance(0.25f)))
        {
            var vel = s == 0 ? Rng.Range(0.16f, 0.21f) : Rng.Range(0.09f, 0.13f);
            var strum = Rng.Range(0.012f, 0.03f);
            for (var i = 0; i < chord.Length; i++)
                PlayEp(_key - 12 + chord[i], vel * (i == 0 ? 0.8f : 1f), s == 0 ? 1.3f : 0.8f, i * strum, 0.35f + 0.3f * i / chord.Length);
        }

        // melodia esparsa: pentatônica do tom, oitava acima, passos pequenos
        if (s != 0 && Rng.Chance(_bar % 4 == 3 ? 0.12f : 0.2f))
        {
            var idx = _lastMelody < 0 ? (int)(Rng.Next() * 5) : Math.Clamp(_lastMelody + (int)MathF.Round(Rng.Range(-2.4f, 2.4f)), 0, 9);
            _lastMelody = idx;
            var note = _key + 12 + Pentatonic[idx % 5] + 12 * (idx / 5);
            PlayEp(note, Rng.Range(0.09f, 0.14f), 0.7f, Rng.Range(0f, 0.02f), Rng.Range(0.4f, 0.75f));
        }

        // baixo: fundamental no 1, e no 3 ou na antecipação do 3
        if (s == 0 || (s == 4 && Rng.Chance(0.6f)) || (s == 3 && Rng.Chance(0.25f)) || (s == 7 && Rng.Chance(0.15f)))
        {
            var root = chord[0] % 12;
            _bassFreq = Hz(_key - 24 + root + (s == 7 ? 7 : 0));
            _bassEnv = s == 0 ? 0.5f : 0.38f;
        }

        if (_drumsOff) return;
        // bombo: 1 e 3, com variações; caixa: 2 e 4; chimbal: colcheias com swing
        if (s == 0 || s == 4 || (s == 5 && Rng.Chance(0.3f)) || (s == 7 && Rng.Chance(0.12f)))
        {
            _kickEnv = 1f; _kickFreq = 130f; _kickPhase = 0;
            _duck = 0.55f;
        }
        if (s == 2 || s == 6) { _snareEnv = Rng.Range(0.75f, 1f); _snareTone = 0; }
        if (Rng.Chance(s % 2 == 0 ? 0.95f : 0.75f)) { _hatEnv = 1f; _hatAmp = s % 2 == 0 ? Rng.Range(0.6f, 0.8f) : Rng.Range(0.3f, 0.5f); }
    }

    private void NextBar()
    {
        _bar++;
        if (_bar % 8 == 0)
        {
            if (Rng.Chance(0.5f)) _prog = (int)(Rng.Next() * Progressions.Length) % Progressions.Length;
            if (_bar % 32 == 0 && Rng.Chance(0.5f)) _key = Keys[(int)(Rng.Next() * Keys.Length) % Keys.Length];
            _drumsOff = Rng.Chance(0.15f); // de vez em quando, 8 compassos só com piano
        }
    }

    protected override void Frame(out float l, out float r)
    {
        const float dt = 1f / 44100f;
        const float twoPi = MathF.PI * 2f;

        // relógio musical
        if (_step < 8 && _barPos >= StepTime(_step)) { OnStep(); _step++; }
        _barPos += 1f;
        if (_barPos >= 4f * _spb) { _barPos -= 4f * _spb; _step = 0; NextBar(); }

        // "fita": wow lento + flutter rápido + leve deriva
        _wowPhase += 0.33f * dt; _flutterPhase += 6.5f * dt;
        if (_wowPhase > 1f) _wowPhase -= 1f;
        if (_flutterPhase > 1f) _flutterPhase -= 1f;
        var pitch = 1f + 0.0035f * MathF.Sin(twoPi * _wowPhase) + 0.0007f * MathF.Sin(twoPi * _flutterPhase);

        // piano elétrico
        float el = 0, er = 0;
        foreach (var v in _ep)
        {
            if (!v.Active) continue;
            if (v.Delay > 0) { v.Delay -= 1f; continue; }
            if (v.Env == 0 && v.Mod > 0) v.Env = v.Amp;
            var f = v.Freq * pitch;
            v.PhaseC += f * dt; v.PhaseM += f * dt; v.PhaseT += f * 14f * dt;
            if (v.PhaseC > 1f) v.PhaseC -= 1f;
            if (v.PhaseM > 1f) v.PhaseM -= 1f;
            if (v.PhaseT > 1f) v.PhaseT -= 1f;
            var mod = Sin01(v.PhaseM) * v.Mod + (v.Tine > 1e-3f ? Sin01(v.PhaseT) * v.Tine : 0f);
            var x = Sin01(v.PhaseC + mod * (1f / twoPi)) * v.Env;
            v.Env *= v.EnvMul; v.Mod *= v.ModMul; v.Tine *= v.TineMul;
            if (v.Env < 1.5e-3f) { v.Active = false; v.Env = 0; continue; }
            el += x * v.PanL; er += x * v.PanR;
        }
        _duck += (1f - _duck) * 0.00012f; // "sidechain" suave do bombo
        el *= _duck; er *= _duck;

        // baixo: seno + 2º harmônico, filtrado
        _bassPhase += _bassFreq * pitch * dt;
        if (_bassPhase > 1f) _bassPhase -= 1f;
        var bass = (MathF.Sin(twoPi * _bassPhase) + 0.25f * MathF.Sin(2f * twoPi * _bassPhase)) * _bassEnv;
        _bassEnv *= 0.99993f;
        bass = _bassLp.Process(bass) * 0.7f;

        // bateria
        float drums = 0, hatL = 0, hatR = 0;
        if (_kickEnv > 1e-4f)
        {
            _kickFreq = 45f + (_kickFreq - 45f) * 0.9993f;
            _kickPhase += _kickFreq * dt;
            drums += MathF.Sin(twoPi * _kickPhase) * _kickEnv * 0.55f;
            _kickEnv *= 0.99985f;
        }
        if (_snareEnv > 1e-4f)
        {
            _snareTone += 185f * dt;
            var n = _snareBp.Process(Rng.White()) * 1.6f + MathF.Sin(twoPi * _snareTone) * 0.25f;
            drums += n * _snareEnv * 0.32f;
            _snareEnv *= 0.99965f;
        }
        if (_hatEnv > 1e-4f)
        {
            var h = _hatHp2.Process(_hatHp1.Process(Rng.White())) * _hatEnv * _hatAmp * 0.05f;
            hatL = h * 0.8f; hatR = h;
            _hatEnv *= 0.9988f;
        }

        // vinil: chiado + estalos
        var hiss = _hissHp.Process(_hiss.Next()) * 0.012f;
        _nextCrackle -= dt;
        if (_nextCrackle <= 0) { _crackle = Rng.Range(0.05f, 0.25f) * (Rng.Chance(0.5f) ? 1 : -1); _nextCrackle = Rng.ExpInterval(5f); }
        var crack = _crackle; _crackle *= 0.6f;

        // mixagem e "tom" de fita (sem agudos), com leve oscilação do filtro
        var wobble = _wobbleLp.Process(Rng.White());
        var ml = el + bass + drums;
        var mr = er + bass + drums;
        if ((++_filterTick & 63) == 0) { _toneL.Set(4200f + wobble * 1500f, 0.6f); _toneR.Set(4200f + wobble * 1500f, 0.6f); }
        // o chimbal entra depois do filtro (senão o brilho dele sumiria)
        l = _toneL.Process(ml) + hatL + hiss + crack * 0.5f;
        r = _toneR.Process(mr) + hatR + hiss * 0.9f + crack * 0.4f;
    }
}
