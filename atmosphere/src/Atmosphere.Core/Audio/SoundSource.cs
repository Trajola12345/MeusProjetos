namespace Atmosphere.Core.Audio;

/// <summary>Fonte de áudio estéreo 44,1 kHz, float, intercalado (L,R,L,R...).</summary>
public interface ISoundSource
{
    int SampleRate { get; }
    /// <summary>Preenche <paramref name="count"/> amostras (count = quadros × 2). Retorna quantas foram escritas.</summary>
    int Read(float[] buffer, int offset, int count);
}

/// <summary>Base dos sons gerados em tempo real: infinitos, sem repetição perceptível e sem arquivos.</summary>
public abstract class ProceduralSound : ISoundSource
{
    protected const float Fs = 44100f;
    protected readonly FastRandom Rng;

    protected ProceduralSound(int seed) => Rng = new FastRandom((ulong)(seed * 2654435761L + 12345));

    public int SampleRate => 44100;

    /// <summary>Ganho final para deixar todos os sons com volume percebido parecido.</summary>
    protected virtual float OutputGain => 1f;

    public int Read(float[] buffer, int offset, int count)
    {
        var g = OutputGain;
        for (var i = 0; i < count - 1; i += 2)
        {
            Frame(out var l, out var r);
            buffer[offset + i] = Mix.SoftClip(l * g);
            buffer[offset + i + 1] = Mix.SoftClip(r * g);
        }
        return count;
    }

    protected abstract void Frame(out float left, out float right);
}
