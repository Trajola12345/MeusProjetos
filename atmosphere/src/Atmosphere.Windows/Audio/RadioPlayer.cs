using System.Net.Http;
using Atmosphere.Core.Radio;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Atmosphere.Windows.Audio;

public enum RadioState { Stopped, Connecting, Playing, Error }

/// <summary>
/// Rádio online por endereço (v0.6). Toca streams MP3/AAC diretos e listas .pls/.m3u, usando o
/// Media Foundation do próprio Windows (NAudio.MediaFoundationReader). Reconecta sozinho se a conexão cair.
/// Nada é enviado além do pedido normal do stream ao servidor da rádio escolhida pelo usuário.
/// </summary>
public sealed class RadioPlayer : IDisposable
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private WaveOutEvent? _out;
    private MediaFoundationReader? _reader;
    private VolumeSampleProvider? _vol;
    private float _volume = 0.7f;
    private bool _ducked;

    static RadioPlayer() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("Atmosphere/0.6 (Windows)");

    public RadioState State { get; private set; }
    public string? Error { get; private set; }
    public Uri? Current { get; private set; }

    /// <summary>Disparado em outra thread; quem mostra na tela deve voltar para a thread da interface.</summary>
    public event EventHandler? StateChanged;

    public float Volume { get => _volume; set { _volume = Math.Clamp(value, 0f, 1f); ApplyVolume(); } }
    /// <summary>Abaixa a rádio enquanto o microfone está em uso (mesma regra dos sons).</summary>
    public bool Ducked { get => _ducked; set { _ducked = value; ApplyVolume(); } }

    private void ApplyVolume() { if (_vol != null) _vol.Volume = _ducked ? _volume * 0.12f : _volume; }

    public void Play(Uri url)
    {
        Stop();
        var cts = new CancellationTokenSource();
        lock (_gate) _cts = cts;
        Current = url;
        _ = Task.Run(() => RunAsync(url, cts.Token));
    }

    public void Stop()
    {
        CancellationTokenSource? cts;
        lock (_gate) { cts = _cts; _cts = null; }
        cts?.Cancel();
        CloseOutput();
        Set(RadioState.Stopped, null);
    }

    private async Task RunAsync(Uri url, CancellationToken ct)
    {
        var attempt = 0;
        while (!ct.IsCancellationRequested)
        {
            Set(RadioState.Connecting, null);
            try
            {
                var stream = await ResolveAsync(url, ct);
                var ended = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
                Open(stream, ended);
                attempt = 0;
                Set(RadioState.Playing, null);
                using (ct.Register(() => ended.TrySetResult(null)))
                {
                    var error = await ended.Task;
                    if (ct.IsCancellationRequested) return;
                    if (error != null) throw error;
                }
                // fim do stream sem erro: a rádio fechou a conexão; reconecta
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                CloseOutput();
                if (ct.IsCancellationRequested) return;
                attempt++;
                if (attempt > 3) { Set(RadioState.Error, Friendly(ex)); return; }
                Set(RadioState.Connecting, Friendly(ex));
            }
            CloseOutput();
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Min(2 * Math.Max(attempt, 1), 10)), ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private static async Task<Uri> ResolveAsync(Uri url, CancellationToken ct)
    {
        if (RadioUrl.IsHls(url)) throw new NotSupportedException("hls");
        if (!RadioUrl.LooksLikePlaylist(url)) return url;
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (body.Length > 64 * 1024) body = body[..(64 * 1024)];
        return RadioUrl.FirstStream(body) ?? throw new InvalidDataException("playlist");
    }

    private void Open(Uri stream, TaskCompletionSource<Exception?> ended)
    {
        var reader = new MediaFoundationReader(stream.AbsoluteUri); // conecta (bloqueia até o servidor responder)
        var vol = new VolumeSampleProvider(reader.ToSampleProvider());
        var output = new WaveOutEvent { DesiredLatency = 400, NumberOfBuffers = 4 };
        output.Init(vol);
        output.PlaybackStopped += (_, e) => ended.TrySetResult(e.Exception);
        lock (_gate) { _reader = reader; _vol = vol; _out = output; }
        ApplyVolume();
        output.Play();
    }

    private void CloseOutput()
    {
        WaveOutEvent? o; MediaFoundationReader? r;
        lock (_gate) { o = _out; r = _reader; _out = null; _reader = null; _vol = null; }
        try { o?.Stop(); } catch { }
        try { o?.Dispose(); } catch { }
        try { r?.Dispose(); } catch { }
    }

    private void Set(RadioState s, string? error)
    {
        State = s; Error = error;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Mensagens em português; a interface traduz.</summary>
    private static string Friendly(Exception ex) => ex switch
    {
        NotSupportedException { Message: "hls" } => "Este endereço é HLS (.m3u8), que ainda não é suportado. Procure o link MP3 ou AAC da rádio.",
        InvalidDataException => "A lista da rádio não tem nenhum endereço de stream.",
        HttpRequestException or TaskCanceledException => "Não consegui conectar à rádio. Confira o endereço e a internet.",
        System.Runtime.InteropServices.COMException => "O Windows não conseguiu abrir este stream. Use o link direto (MP3 ou AAC) da rádio.",
        _ => "A rádio parou: " + ex.Message,
    };

    public void Dispose() => Stop();
}
