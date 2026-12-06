using System.Runtime.InteropServices;
using System.Text;

namespace Atmosphere.Windows;

/// <summary>
/// Coloca uma janela do Atmosphere ATRÁS dos ícones da área de trabalho e na frente do papel de parede, que é
/// como funcionam os papéis de parede animados (Wallpaper Engine, Lively). O Windows não tem API pública para
/// isso: usamos a mensagem 0x052C do Progman, que cria a camada "WorkerW" entre o fundo e os ícones.
/// Nada é gravado no sistema: fechar a janela devolve a área de trabalho como estava.
/// Funciona no layout antigo (WorkerW de nível superior) e no do Windows 11 24H2+ (WorkerW filho do Progman).
/// </summary>
public static class DesktopLayer
{
    public sealed record Host(IntPtr Parent, bool Raised, IntPtr ShellView, IntPtr WorkerW);

    /// <summary>Encontra (ou cria) a camada do fundo. Retorna null se não for possível (fica só a imagem estática).</summary>
    public static Host? Find()
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return null;
        SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1), SMTO_NORMAL, 1000, out _);
        SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, SMTO_NORMAL, 1000, out _);

        // Windows 11 24H2+: ícones (SHELLDLL_DefView) e WorkerW ficam DENTRO do Progman.
        var innerWorker = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        var innerShell = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (innerWorker != IntPtr.Zero && innerShell != IntPtr.Zero)
            return new Host(progman, Raised: true, innerShell, innerWorker);

        // Layout clássico: a janela de nível superior que contém os ícones; a WorkerW seguinte é o fundo.
        IntPtr workerw = IntPtr.Zero;
        EnumWindows((top, _) =>
        {
            var shell = FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (shell != IntPtr.Zero) workerw = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return true;
        }, IntPtr.Zero);
        return workerw != IntPtr.Zero ? new Host(workerw, Raised: false, IntPtr.Zero, workerw) : null;
    }

    /// <summary>Torna <paramref name="window"/> filha da camada do fundo, cobrindo toda a área de trabalho virtual.</summary>
    public static bool Attach(IntPtr window, Host host)
    {
        var style = GetWindowLongPtr(window, GWL_STYLE).ToInt64();
        style = (style & ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME)) | WS_CHILD;
        SetWindowLongPtr(window, GWL_STYLE, new IntPtr(style));
        var ex = GetWindowLongPtr(window, GWL_EXSTYLE).ToInt64() | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        if (host.Raised) ex |= WS_EX_LAYERED; // 24H2: filhas do Progman precisam ser "layered" para aparecer
        SetWindowLongPtr(window, GWL_EXSTYLE, new IntPtr(ex));
        if (host.Raised) SetLayeredWindowAttributes(window, 0, 255, LWA_ALPHA);

        if (SetParent(window, host.Parent) == IntPtr.Zero) return false;
        var x = GetSystemMetrics(SM_XVIRTUALSCREEN); var y = GetSystemMetrics(SM_YVIRTUALSCREEN);
        var w = GetSystemMetrics(SM_CXVIRTUALSCREEN); var h = GetSystemMetrics(SM_CYVIRTUALSCREEN);
        // Coordenadas do pai começam no canto da área virtual (que pode ser negativo com vários monitores).
        var insertAfter = host.Raised ? host.ShellView : IntPtr.Zero; // 24H2: logo abaixo dos ícones
        SetWindowPos(window, insertAfter, 0, 0, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW | (host.Raised ? 0 : SWP_NOZORDER));
        _ = x; _ = y;
        return true;
    }

    /// <summary>Pede ao Windows para redesenhar o fundo (depois de fechar a janela animada).</summary>
    public static void Refresh(Host? host)
    {
        var target = host?.WorkerW ?? FindWindow("Progman", null);
        if (target != IntPtr.Zero) RedrawWindow(target, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW);
    }

    /// <summary>Área de trabalho virtual em pixels físicos (todos os monitores).</summary>
    public static (int X, int Y, int Width, int Height) VirtualScreen() =>
        (GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN), GetSystemMetrics(SM_CXVIRTUALSCREEN), GetSystemMetrics(SM_CYVIRTUALSCREEN));

    /// <summary>
    /// Deve pausar a animação? Jogo/vídeo em tela cheia, apresentação, tela bloqueada, ou uma janela maximizada
    /// cobrindo o monitor principal (o fundo nem aparece). Usa SHQueryUserNotificationState (API oficial).
    /// </summary>
    public static bool DesktopHidden()
    {
        if (SHQueryUserNotificationState(out var state) == 0 && state is 1 or 2 or 3 or 4 or 7) return true;
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || !IsZoomed(fg)) return false;
        var cls = new StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        if (cls.ToString() is "Progman" or "WorkerW") return false;
        return GetSystemMetrics(SM_CMONITORS) == 1;
    }

    // ----- Win32 -----
    private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    private const long WS_CHILD = 0x40000000L, WS_POPUP = 0x80000000L, WS_CAPTION = 0x00C00000L, WS_THICKFRAME = 0x00040000L;
    private const long WS_EX_TOOLWINDOW = 0x80L, WS_EX_NOACTIVATE = 0x08000000L, WS_EX_LAYERED = 0x80000L;
    private const uint LWA_ALPHA = 0x2, SMTO_NORMAL = 0;
    private const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    private const uint RDW_INVALIDATE = 0x1, RDW_ERASE = 0x4, RDW_ALLCHILDREN = 0x80, RDW_UPDATENOW = 0x100;
    private const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79, SM_CMONITORS = 80;

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? name);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr rgn, uint flags);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
}
