using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace Atmosphere.Windows.Audio;

/// <summary>
/// Detecta se algum aplicativo está usando o microfone (chamadas, reuniões, gravações),
/// pelas sessões de áudio de captura do Windows. Não grava nem escuta nada.
/// </summary>
public sealed class MicrophoneMonitor : IDisposable
{
    private readonly Timer _timer;
    private readonly int _ownPid = Environment.ProcessId;
    private bool _inUse;

    public MicrophoneMonitor()
    {
        _timer = new Timer(_ => Poll(), null, 2000, 2500);
    }

    public bool Enabled { get; set; } = true;
    public bool InUse => _inUse;
    public string? ProcessName { get; private set; }

    /// <summary>Disparado (em thread de fundo) quando o estado muda.</summary>
    public event EventHandler<bool>? Changed;

    private void Poll()
    {
        if (!Enabled)
        {
            Set(false, null);
            return;
        }
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                using (device)
                {
                    var sessions = device.AudioSessionManager.Sessions;
                    for (var i = 0; i < sessions.Count; i++)
                    {
                        var s = sessions[i];
                        if (s.State != AudioSessionState.AudioSessionStateActive) continue;
                        var pid = (int)s.GetProcessID;
                        if (pid == 0 || pid == _ownPid) continue;
                        string? name = null;
                        try { name = Process.GetProcessById(pid).ProcessName; } catch { }
                        Set(true, name);
                        return;
                    }
                }
            }
            Set(false, null);
        }
        catch
        {
            // Sem microfone ou API indisponível: não silencia.
            Set(false, null);
        }
    }

    private void Set(bool inUse, string? process)
    {
        ProcessName = process;
        if (_inUse == inUse) return;
        _inUse = inUse;
        Changed?.Invoke(this, inUse);
    }

    public void Dispose() => _timer.Dispose();
}
