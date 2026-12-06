using Atmosphere.Core.Audio;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Atmosphere.Windows.Audio;

/// <summary>Arquivo de áudio (.wav, .mp3, .wma, .aac/.m4a) tocado em loop, convertido para 44,1 kHz estéreo.</summary>
public sealed class FileLoopSource : ISoundSource, IDisposable
{
    private readonly AudioFileReader _reader;
    private readonly ISampleProvider _provider;

    public FileLoopSource(string path)
    {
        _reader = new AudioFileReader(path);
        ISampleProvider p = _reader;
        if (p.WaveFormat.Channels == 1) p = new MonoToStereoSampleProvider(p);
        else if (p.WaveFormat.Channels > 2) throw new NotSupportedException("Use arquivos mono ou estéreo.");
        if (p.WaveFormat.SampleRate != 44100) p = new WdlResamplingSampleProvider(p, 44100);
        _provider = p;
    }

    public int SampleRate => 44100;

    public int Read(float[] buffer, int offset, int count)
    {
        var total = 0;
        var guard = 0;
        while (total < count && guard++ < 4)
        {
            var n = _provider.Read(buffer, offset + total, count - total);
            total += n;
            if (n == 0 || total < count) _reader.Position = 0; // recomeça do início
        }
        if (total < count) Array.Clear(buffer, offset + total, count - total);
        return count;
    }

    public void Dispose() => _reader.Dispose();
}
