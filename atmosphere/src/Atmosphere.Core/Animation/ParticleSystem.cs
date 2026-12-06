using System.Text.Json;
using Atmosphere.Core.Audio;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;

namespace Atmosphere.Core.Animation;

/// <summary>Efeitos de papel de parede animado (v0.6). Desenhados por cima da imagem do tema.</summary>
public enum WallpaperEffect { None, Rain, Storm, Snow, Stars, Fireflies, Bubbles, Petals, Leaves, Dust, Sparkles }

public enum ParticleShape { Streak, Dot, Glow, Ring, Petal, Leaf, Star }

/// <summary>Seção "animation" do theme.json: { "effect": "rain", "intensity": 0.6, "color": "#AABBCC" }.</summary>
public sealed record ThemeAnimation(WallpaperEffect Effect, double Intensity, Rgb? Color)
{
    public static readonly ThemeAnimation Off = new(WallpaperEffect.None, 0, null);

    public static ThemeAnimation From(ThemeManifest m)
    {
        if (m.Extensions == null || !m.Extensions.TryGetValue("animation", out var a) || a.ValueKind != JsonValueKind.Object) return Off;
        try
        {
            var effect = a.TryGetProperty("effect", out var e) && e.ValueKind == JsonValueKind.String
                         && Enum.TryParse<WallpaperEffect>(e.GetString(), ignoreCase: true, out var ef) ? ef : WallpaperEffect.None;
            var intensity = a.TryGetProperty("intensity", out var i) && i.ValueKind == JsonValueKind.Number ? Math.Clamp(i.GetDouble(), 0.05, 1) : 0.5;
            Rgb? color = a.TryGetProperty("color", out var c) && c.ValueKind == JsonValueKind.String && Rgb.TryParse(c.GetString(), out var rgb) ? rgb : null;
            return effect == WallpaperEffect.None ? Off : new ThemeAnimation(effect, intensity, color);
        }
        catch (InvalidOperationException) { return Off; }
    }

    public static string Id(WallpaperEffect e) => e.ToString().ToLowerInvariant();
}

public struct Particle
{
    public float X, Y, VX, VY, Size, Alpha, Phase, Rotation, Spin, Life, Age;
    public ParticleShape Shape;
    public bool Alive;
}

/// <summary>
/// Simulação dos efeitos (sem desenho: a interface desenha cada partícula). Coordenadas em pixels da área.
/// Leve de propósito: no máximo algumas centenas de partículas, atualização a 30 quadros por segundo.
/// </summary>
public sealed class ParticleSystem
{
    private readonly FastRandom _r;
    private readonly Particle[] _p;
    private float _w, _h, _spawnAcc, _flash, _nextFlash, _shootTimer;

    public ParticleSystem(ThemeAnimation anim, float width, float height, int seed = 7)
    {
        Animation = anim;
        _r = new FastRandom((ulong)seed * 2654435761UL + 1);
        _w = Math.Max(1, width); _h = Math.Max(1, height);
        _p = new Particle[Capacity(anim)];
        _nextFlash = _r.Range(6f, 16f);
        _shootTimer = _r.Range(4f, 10f);
        // começa "em regime": efeitos contínuos já aparecem preenchidos
        if (IsPersistent) for (var i = 0; i < _p.Length; i++) Spawn(ref _p[i], initial: true);
        else for (var t = 0f; t < 6f; t += 1f / 30) Update(1f / 30);
    }

    public ThemeAnimation Animation { get; }
    public ReadOnlySpan<Particle> Particles => _p;
    public float Width => _w;
    public float Height => _h;
    /// <summary>0..1: clarão de relâmpago (efeito Storm).</summary>
    public float Flash => _flash;

    private bool IsPersistent => Animation.Effect is WallpaperEffect.Stars or WallpaperEffect.Fireflies or WallpaperEffect.Dust or WallpaperEffect.Sparkles;

    public static int Capacity(ThemeAnimation a)
    {
        var baseCount = a.Effect switch
        {
            WallpaperEffect.Rain or WallpaperEffect.Storm => 260,
            WallpaperEffect.Snow => 220,
            WallpaperEffect.Stars => 160,
            WallpaperEffect.Fireflies => 45,
            WallpaperEffect.Bubbles => 60,
            WallpaperEffect.Petals or WallpaperEffect.Leaves => 50,
            WallpaperEffect.Dust => 70,
            WallpaperEffect.Sparkles => 80,
            _ => 0,
        };
        return (int)Math.Round(baseCount * (0.3 + 0.7 * a.Intensity));
    }

    public void Resize(float width, float height)
    {
        var sx = Math.Max(1, width) / _w; var sy = Math.Max(1, height) / _h;
        _w = Math.Max(1, width); _h = Math.Max(1, height);
        for (var i = 0; i < _p.Length; i++) { _p[i].X *= sx; _p[i].Y *= sy; }
    }

    /// <summary>Velocidade de queda típica (pixels/s), proporcional à altura da tela.</summary>
    private float Fall(float factor) => _h * factor;

    public void Update(float dt)
    {
        dt = Math.Clamp(dt, 0f, 0.1f);
        var e = Animation.Effect;
        if (e == WallpaperEffect.None) return;

        // nascimentos contínuos (efeitos que entram por uma borda)
        if (!IsPersistent)
        {
            var rate = _p.Length / Lifetime(e);
            _spawnAcc += rate * dt;
            for (var i = 0; i < _p.Length && _spawnAcc >= 1f; i++)
                if (!_p[i].Alive) { Spawn(ref _p[i], initial: false); _spawnAcc -= 1f; }
            if (_spawnAcc > 4f) _spawnAcc = 4f;
        }

        for (var i = 0; i < _p.Length; i++)
        {
            ref var p = ref _p[i];
            if (!p.Alive) { if (IsPersistent) Spawn(ref p, initial: false); continue; }
            p.Age += dt;
            p.Phase += dt;
            switch (e)
            {
                case WallpaperEffect.Snow:
                    p.X += (p.VX + MathF.Sin(p.Phase * 0.9f + p.Rotation) * p.Size * 6f) * dt;
                    p.Y += p.VY * dt;
                    break;
                case WallpaperEffect.Bubbles:
                    p.X += MathF.Sin(p.Phase * 2.2f + p.Rotation) * 18f * dt;
                    p.Y += p.VY * dt;
                    break;
                case WallpaperEffect.Petals:
                case WallpaperEffect.Leaves:
                    p.X += (p.VX + MathF.Sin(p.Phase * 1.3f + p.Rotation) * 40f) * dt;
                    p.Y += p.VY * dt;
                    p.Rotation += p.Spin * dt;
                    break;
                case WallpaperEffect.Fireflies:
                    p.VX += _r.Range(-30f, 30f) * dt; p.VY += _r.Range(-30f, 30f) * dt;
                    p.VX *= 0.985f; p.VY *= 0.985f;
                    p.X += p.VX * dt; p.Y += p.VY * dt;
                    p.Alpha = 0.25f + 0.75f * MathF.Max(0, MathF.Sin(p.Phase * p.Spin));
                    break;
                case WallpaperEffect.Stars:
                case WallpaperEffect.Sparkles:
                    if (p.Shape == ParticleShape.Streak) { p.X += p.VX * dt; p.Y += p.VY * dt; p.Alpha = MathF.Max(0, 1 - p.Age / p.Life); }
                    else p.Alpha = e == WallpaperEffect.Sparkles
                        ? MathF.Max(0, MathF.Sin(MathF.PI * Math.Clamp(p.Age / p.Life, 0f, 1f))) * (0.6f + 0.4f * MathF.Sin(p.Phase * p.Spin * 3f))
                        : 0.35f + 0.65f * (0.5f + 0.5f * MathF.Sin(p.Phase * p.Spin));
                    if (e == WallpaperEffect.Sparkles) p.Y -= 6f * dt;
                    break;
                case WallpaperEffect.Dust:
                    p.X += p.VX * dt; p.Y += p.VY * dt;
                    p.Alpha = 0.6f * MathF.Sin(MathF.PI * Math.Clamp(p.Age / p.Life, 0f, 1f));
                    break;
                default: // chuva / tempestade
                    p.X += p.VX * dt; p.Y += p.VY * dt;
                    break;
            }
            if (p.Age > p.Life || p.Y > _h + 60 || p.Y < -80 || p.X < -120 || p.X > _w + 120) p.Alive = false;
        }

        // estrelas cadentes de vez em quando
        if (e == WallpaperEffect.Stars)
        {
            _shootTimer -= dt;
            if (_shootTimer <= 0)
            {
                _shootTimer = _r.Range(6f, 18f);
                for (var i = 0; i < _p.Length; i++)
                {
                    if (_p[i].Shape == ParticleShape.Streak && _p[i].Alive) continue;
                    ref var s = ref _p[i];
                    s = new Particle
                    {
                        Alive = true, Shape = ParticleShape.Streak, X = _r.Range(0.1f, 0.8f) * _w, Y = _r.Range(0.02f, 0.35f) * _h,
                        VX = _w * 0.45f, VY = _h * 0.18f, Size = 2f, Alpha = 1f, Life = 0.9f,
                    };
                    break;
                }
            }
        }

        // relâmpagos
        if (e == WallpaperEffect.Storm)
        {
            _flash = MathF.Max(0, _flash - dt * 3.5f);
            _nextFlash -= dt;
            if (_nextFlash <= 0)
            {
                _flash = _r.Range(0.5f, 0.9f);
                _nextFlash = _r.Chance(0.3f) ? _r.Range(0.12f, 0.3f) : _r.Range(7f, 20f); // às vezes, clarão duplo
            }
        }
    }

    private static float Lifetime(WallpaperEffect e) => e switch
    {
        WallpaperEffect.Rain or WallpaperEffect.Storm => 0.9f,
        WallpaperEffect.Snow => 9f,
        WallpaperEffect.Bubbles => 7f,
        WallpaperEffect.Petals or WallpaperEffect.Leaves => 10f,
        _ => 8f,
    };

    private void Spawn(ref Particle p, bool initial)
    {
        var e = Animation.Effect;
        p = new Particle { Alive = true, Alpha = 1f, Phase = _r.Range(0, 10f), Rotation = _r.Range(0, MathF.PI * 2), Life = 999f };
        float X() => _r.Range(-0.05f, 1.05f) * _w;
        switch (e)
        {
            case WallpaperEffect.Rain:
            case WallpaperEffect.Storm:
                var heavy = e == WallpaperEffect.Storm ? 1.35f : 1f;
                p.Shape = ParticleShape.Streak;
                p.VY = Fall(_r.Range(1.3f, 1.9f) * heavy);
                p.VX = p.VY * (e == WallpaperEffect.Storm ? -0.22f : -0.08f);
                p.X = X() + _w * 0.1f; p.Y = initial ? _r.Range(0, _h) : _r.Range(-60f, -10f);
                p.Size = _r.Range(0.8f, 1.6f); p.Alpha = _r.Range(0.18f, 0.45f);
                break;
            case WallpaperEffect.Snow:
                p.Shape = ParticleShape.Dot; p.Size = _r.Range(1.2f, 4.2f);
                p.VY = Fall(0.035f + 0.02f * p.Size); p.VX = _r.Range(-12f, 12f);
                p.X = X(); p.Y = initial ? _r.Range(0, _h) : -10f; p.Alpha = _r.Range(0.55f, 0.95f);
                break;
            case WallpaperEffect.Bubbles:
                p.Shape = ParticleShape.Ring; p.Size = _r.Range(3f, 12f);
                p.VY = -Fall(_r.Range(0.06f, 0.14f)); p.X = X(); p.Y = initial ? _r.Range(0, _h) : _h + 15f; p.Alpha = _r.Range(0.35f, 0.7f);
                break;
            case WallpaperEffect.Petals:
            case WallpaperEffect.Leaves:
                p.Shape = e == WallpaperEffect.Petals ? ParticleShape.Petal : ParticleShape.Leaf;
                p.Size = _r.Range(5f, e == WallpaperEffect.Petals ? 9f : 13f);
                p.VY = Fall(_r.Range(0.05f, 0.09f)); p.VX = _r.Range(10f, 45f); p.Spin = _r.Range(-1.6f, 1.6f);
                p.X = X() - _w * 0.1f; p.Y = initial ? _r.Range(0, _h) : -20f; p.Alpha = _r.Range(0.75f, 1f);
                break;
            case WallpaperEffect.Fireflies:
                p.Shape = ParticleShape.Glow; p.Size = _r.Range(3f, 6f); p.Spin = _r.Range(0.6f, 1.8f);
                p.X = X(); p.Y = _r.Range(0.35f, 0.98f) * _h; p.VX = _r.Range(-15f, 15f); p.VY = _r.Range(-10f, 10f);
                p.Life = _r.Range(10f, 30f); p.Alpha = 0;
                break;
            case WallpaperEffect.Stars:
                p.Shape = ParticleShape.Star; p.Size = _r.Range(0.6f, 2.2f); p.Spin = _r.Range(0.4f, 2.5f);
                p.X = _r.Range(0, _w); p.Y = _r.Range(0, 0.65f) * _h;
                break;
            case WallpaperEffect.Sparkles:
                p.Shape = ParticleShape.Star; p.Size = _r.Range(1.5f, 4f); p.Spin = _r.Range(0.8f, 2.2f);
                p.X = _r.Range(0, _w); p.Y = _r.Range(0, _h); p.Life = _r.Range(4f, 9f);
                break;
            case WallpaperEffect.Dust:
                p.Shape = ParticleShape.Glow; p.Size = _r.Range(1.2f, 3f);
                p.X = _r.Range(0, _w); p.Y = _r.Range(0, _h); p.VX = _r.Range(-8f, 10f); p.VY = _r.Range(-6f, 4f);
                p.Life = _r.Range(6f, 14f); p.Alpha = 0;
                break;
        }
    }

    /// <summary>Cor padrão de cada efeito (o tema pode trocar por "color").</summary>
    public static Rgb DefaultColor(WallpaperEffect e) => e switch
    {
        WallpaperEffect.Fireflies => Rgb.Parse("#F7E27A"),
        WallpaperEffect.Petals => Rgb.Parse("#F7B8CF"),
        WallpaperEffect.Leaves => Rgb.Parse("#D9822B"),
        WallpaperEffect.Dust => Rgb.Parse("#FFE9B8"),
        WallpaperEffect.Sparkles => Rgb.Parse("#FFF0FA"),
        WallpaperEffect.Bubbles => Rgb.Parse("#CFEFFF"),
        WallpaperEffect.Rain or WallpaperEffect.Storm => Rgb.Parse("#C8D6E8"),
        _ => Rgb.Parse("#FFFFFF"),
    };
}
