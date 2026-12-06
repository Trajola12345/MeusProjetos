using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace Atmosphere.App.Services;

public sealed record HotkeyDefinition(string Id, string Label, ModifierKeys Modifiers, Key Key)
{
    public string Gesture
    {
        get
        {
            var parts = new List<string>();
            if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
            if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
            if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
            if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
            parts.Add(Key switch
            {
                Key.PageDown => "Page Down", Key.PageUp => "Page Up",
                Key.OemPlus => "+", Key.OemMinus => "-", _ => Key.ToString(),
            });
            return string.Join(" + ", parts);
        }
    }
}

/// <summary>
/// Atalhos globais (funcionam com o Atmosphere em segundo plano) via RegisterHotKey, a API oficial
/// do Windows. Se outro programa já usa a combinação, o atalho é ignorado e marcado como indisponível.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModNoRepeat = 0x4000;

    private readonly HwndSource _source;
    private readonly Dictionary<int, HotkeyDefinition> _registered = new();
    private readonly Dictionary<string, Action> _actions = new();
    private int _nextId = 0xA700;

    public HotkeyService()
    {
        // Janela invisível só para receber mensagens.
        _source = new HwndSource(new HwndSourceParameters("AtmosphereHotkeys") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = new IntPtr(-3) });
        _source.AddHook(WndProc);
    }

    // Evita Ctrl+Alt+setas: em muitos PCs com vídeo Intel essas combinações giram a tela.
    public static readonly IReadOnlyList<HotkeyDefinition> Defaults = new[]
    {
        new HotkeyDefinition("next", "Próximo ambiente", ModifierKeys.Control | ModifierKeys.Alt, Key.PageDown),
        new HotkeyDefinition("previous", "Ambiente anterior", ModifierKeys.Control | ModifierKeys.Alt, Key.PageUp),
        new HotkeyDefinition("sounds", "Tocar / pausar sons", ModifierKeys.Control | ModifierKeys.Alt, Key.S),
        new HotkeyDefinition("volumeUp", "Aumentar volume dos sons", ModifierKeys.Control | ModifierKeys.Alt, Key.OemPlus),
        new HotkeyDefinition("volumeDown", "Diminuir volume dos sons", ModifierKeys.Control | ModifierKeys.Alt, Key.OemMinus),
        new HotkeyDefinition("pomodoro", "Começar / pausar Pomodoro", ModifierKeys.Control | ModifierKeys.Alt, Key.P),
        new HotkeyDefinition("widget", "Mostrar / esconder widget", ModifierKeys.Control | ModifierKeys.Alt, Key.W),
        new HotkeyDefinition("open", "Abrir o Atmosphere", ModifierKeys.Control | ModifierKeys.Alt, Key.A),
    };

    /// <summary>Atalhos que o Windows recusou (já usados por outro programa).</summary>
    public HashSet<string> Unavailable { get; } = new();

    public void Bind(string id, Action action) => _actions[id] = action;

    public void Enable(IEnumerable<HotkeyDefinition> keys)
    {
        Disable();
        foreach (var k in keys)
        {
            var id = _nextId++;
            var vk = (uint)KeyInterop.VirtualKeyFromKey(k.Key);
            if (RegisterHotKey(_source.Handle, id, ToNative(k.Modifiers) | ModNoRepeat, vk)) _registered[id] = k;
            else { Unavailable.Add(k.Id); Log.Write($"Atalho {k.Gesture} indisponível (em uso por outro programa)."); }
        }
    }

    public void Disable()
    {
        foreach (var id in _registered.Keys) UnregisterHotKey(_source.Handle, id);
        _registered.Clear();
        Unavailable.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _registered.TryGetValue(wParam.ToInt32(), out var k) && _actions.TryGetValue(k.Id, out var action))
        {
            handled = true;
            try { action(); } catch (Exception ex) { Log.Write("Atalho " + k.Id, ex); }
        }
        return IntPtr.Zero;
    }

    private static uint ToNative(ModifierKeys m) =>
        (m.HasFlag(ModifierKeys.Alt) ? 1u : 0) | (m.HasFlag(ModifierKeys.Control) ? 2u : 0) |
        (m.HasFlag(ModifierKeys.Shift) ? 4u : 0) | (m.HasFlag(ModifierKeys.Windows) ? 8u : 0);

    public void Dispose()
    {
        Disable();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
