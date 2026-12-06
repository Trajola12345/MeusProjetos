namespace Atmosphere.App.Services;

/// <summary>
/// Garante uma única instância. Uma segunda execução (ex.: abrir um arquivo .atmosphere no Explorer,
/// ou o instalador pedindo para fechar) deixa os argumentos numa "caixa de entrada" e avisa a primeira.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\Atmosphere.SingleInstance.v1";
    private const string EventName = @"Local\Atmosphere.ShowWindow.v1";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _event;
    private readonly string _inbox;
    private RegisteredWaitHandle? _wait;

    public bool IsFirst { get; }

    public SingleInstance(string dataDirectory)
    {
        _inbox = Path.Combine(dataDirectory, "Inbox");
        _mutex = new Mutex(true, MutexName, out var created);
        IsFirst = created;
        _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    /// <summary>Envia os argumentos para a instância já aberta.</summary>
    public void SignalFirstInstance(IEnumerable<string> args)
    {
        var list = args.ToList();
        if (list.Count > 0)
        {
            try
            {
                Directory.CreateDirectory(_inbox);
                File.WriteAllLines(Path.Combine(_inbox, $"{DateTime.UtcNow.Ticks}-{Guid.NewGuid():N}.txt"), list);
            }
            catch { /* sem a caixa de entrada, ao menos mostra a janela */ }
        }
        _event.Set();
    }

    /// <summary>Recebe os pedidos (uma lista de argumentos por pedido; vazia = só mostrar a janela).</summary>
    public void ListenForActivation(Action<IReadOnlyList<string>> onActivate)
    {
        _wait = ThreadPool.RegisterWaitForSingleObject(_event, (_, _) =>
        {
            var any = false;
            foreach (var args in DrainInbox()) { any = true; onActivate(args); }
            if (!any) onActivate(Array.Empty<string>());
        }, null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private IEnumerable<IReadOnlyList<string>> DrainInbox()
    {
        if (!Directory.Exists(_inbox)) yield break;
        foreach (var f in Directory.GetFiles(_inbox, "*.txt").OrderBy(x => x))
        {
            string[] lines;
            try { lines = File.ReadAllLines(f); File.Delete(f); }
            catch { continue; }
            yield return lines.Where(l => l.Length > 0).ToList();
        }
    }

    public void Dispose()
    {
        _wait?.Unregister(null);
        if (IsFirst) { try { _mutex.ReleaseMutex(); } catch { } }
        _mutex.Dispose();
        _event.Dispose();
    }
}
