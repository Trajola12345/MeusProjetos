using Atmosphere.Core.Audio;
using NAudio.Wave;

namespace Atmosphere.Windows.Audio;

/// <summary>
/// Toca o <see cref="SoundMixer"/> no dispositivo de saída padrão do Windows.
/// O dispositivo só fica aberto enquanto há som (economia de CPU e bateria).
/// </summary>
public sealed class AudioEngine : IDisposable
{
    private readonly object _gate = new();
    private readonly Timer _watchdog;
    private WaveOutEvent? _output;
    private DateTime _silentSince = DateTime.MaxValue;
    private bool _disposed;

    public AudioEngine()
    {
        _watchdog = new Timer(_ => Watch(), null, 1000, 1000);
    }

    public SoundMixer Mixer { get; } = new();

    /// <summary>Último erro do dispositivo de áudio (ex.: nenhum alto-falante), para mostrar na interface.</summary>
    public string? LastError { get; private set; }

    public void Play()
    {
        Mixer.Paused = false;
        EnsureOutput();
    }

    public void Pause() => Mixer.Paused = true;

    public void PlayOneShot(ISoundSource source, double volume = 0.7)
    {
        Mixer.PlayOneShot(source, volume);
        EnsureOutput();
    }

    /// <summary>Cria a fonte de um canal: som incluído ou arquivo de áudio.</summary>
    public static ISoundSource CreateSource(string channelId)
    {
        if (channelId.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            return new FileLoopSource(channelId[5..]);
        return SoundCatalog.Find(channelId)?.Create() ?? throw new InvalidOperationException($"Som desconhecido: {channelId}");
    }

    private void EnsureOutput()
    {
        lock (_gate)
        {
            if (_disposed || _output != null) return;
            try
            {
                var output = new WaveOutEvent { DesiredLatency = 250, NumberOfBuffers = 3 };
                output.Init(new SampleProviderAdapter(Mixer));
                output.PlaybackStopped += (_, e) =>
                {
                    if (e.Exception != null) LastError = e.Exception.Message;
                    lock (_gate) { if (ReferenceEquals(_output, output)) _output = null; }
                    output.Dispose();
                };
                output.Play();
                _output = output;
                _silentSince = DateTime.MaxValue;
                LastError = null;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
        }
    }

    private void Watch()
    {
        try
        {
            var shouldPlay = !Mixer.Paused && Mixer.HasAudibleChannels;
            if (shouldPlay) { EnsureOutput(); _silentSince = DateTime.MaxValue; return; }
            if (!Mixer.IsSilent) return;
            if (_silentSince == DateTime.MaxValue) { _silentSince = DateTime.UtcNow; return; }
            if (DateTime.UtcNow - _silentSince < TimeSpan.FromSeconds(3)) return;
            lock (_gate)
            {
                _output?.Stop(); // PlaybackStopped libera o dispositivo
            }
        }
        catch { /* o watchdog nunca derruba o app */ }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _watchdog.Dispose();
            _output?.Stop();
            _output?.Dispose();
            _output = null;
        }
    }

    private sealed class SampleProviderAdapter : ISampleProvider
    {
        private readonly ISoundSource _source;
        public SampleProviderAdapter(ISoundSource source) => _source = source;
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        public int Read(float[] buffer, int offset, int count)
        {
            _source.Read(buffer, offset, count);
            return count; // sempre devolve o pedido: o silêncio também é tocado
        }
    }
}
