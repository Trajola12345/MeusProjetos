namespace Atmosphere.App.Services;

/// <summary>Garante uma única instância; a segunda apenas pede para a primeira mostrar a janela.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\Atmosphere.SingleInstance.v1";
    private const string EventName = @"Local\Atmosphere.ShowWindow.v1";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _event;
    private RegisteredWaitHandle? _wait;

    public bool IsFirst { get; }

    public SingleInstance()
    {
        _mutex = new Mutex(true, MutexName, out var created);
        IsFirst = created;
        _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    public void SignalFirstInstance() => _event.Set();

    public void ListenForActivation(Action onActivate)
    {
        _wait = ThreadPool.RegisterWaitForSingleObject(_event, (_, _) => onActivate(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        if (IsFirst) { try { _mutex.ReleaseMutex(); } catch { } }
        _mutex.Dispose();
        _event.Dispose();
    }
}
