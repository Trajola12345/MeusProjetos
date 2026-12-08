using System.Runtime.InteropServices;
using System.Text;

namespace Atmosphere.Windows;

/// <summary>
/// Coloca uma janela do Atmosphere ATRÁS dos ícones da área de trabalho e na frente do papel de parede, que é
/// como funcionam os papéis de parede animados (Wallpaper Engine, Lively). O Windows não tem API pública para
/// isso: usamos a mensagem 0x052C do Progman, que cria a camada "WorkerW" entre o fundo e os ícones.
/// Nada é gravado no sistema: fechar a janela devolve a área de trabalho como estava.
///
/// Dois layouts:
/// - Clássico (Windows 10 / 11 até 23H2): WorkerW de nível superior logo depois da janela que contém os ícones.
/// - "Raised desktop" (Windows 11 24H2+): Progman tem WS_EX_NOREDIRECTIONBITMAP; ícones (SHELLDLL_DefView) e o
///   WorkerW do fundo são FILHOS do Progman. Uma janela filha comum ali não é composta pelo DWM (fica invisível):
///   ela precisa ser WS_EX_LAYERED com alfa 255 ANTES do SetParent, e ficar logo abaixo dos ícones.
/// </summary>
public static class DesktopLayer
{
    public sealed record Host(IntPtr Parent, bool Raised, IntPtr ShellView, IntPtr WorkerW);

    private const long WS_EX_NOREDIRECTIONBITMAP = 0x00200000L;

    /// <summary>Encontra (ou cria) a camada do fundo. Retorna null se não for possível (fica só a imagem estática).</summary>
    public static Host? Find(Action<string>? log = null)
    {
        var progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) { log?.Invoke("Progman não encontrado"); return null; }

        var host = Classify(progman);
        if (host == null)
        {
            // Só pede a camada se ela ainda não existe (mandar variantes extras pode desfazer a camada nova no 24H2).
            SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(0x1), SMTO_NORMAL, 1000, out _);
            Thread.Sleep(150);
            host = Classify(progman);
            if (host == null)
            {
                SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, SMTO_NORMAL, 1000, out _);
                Thread.Sleep(150);
                host = Classify(progman);
            }
        }
        log?.Invoke(Describe(progman));
        return host;
    }

    private static Host? Classify(IntPtr progman)
    {
        var ex = GetWindowLongPtr(progman, GWL_EXSTYLE).ToInt64();
        var innerShell = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (innerShell != IntPtr.Zero && ((ex & WS_EX_NOREDIRECTIONBITMAP) != 0 || FindWallpaperWorker(progman) != IntPtr.Zero))
        {
            // Raised desktop (24H2+): ícones dentro do Progman.
            return new Host(progman, Raised: true, innerShell, FindWallpaperWorker(progman));
        }

        // Clássico: a janela de nível superior que contém os ícones; a WorkerW seguinte é o fundo.
        IntPtr workerw = IntPtr.Zero;
        EnumWindows((top, _) =>
        {
            if (FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                workerw = FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return true;
        }, IntPtr.Zero);
        return workerw != IntPtr.Zero ? new Host(workerw, Raised: false, IntPtr.Zero, workerw) : null;
    }

    /// <summary>WorkerW filho do Progman que cobre a tela (ignora as pequenas auxiliares do Explorer).</summary>
    private static IntPtr FindWallpaperWorker(IntPtr progman)
    {
        var w = IntPtr.Zero;
        while ((w = FindWindowEx(progman, w, "WorkerW", null)) != IntPtr.Zero)
            if (GetWindowRect(w, out var r) && r.Right - r.Left > 200 && r.Bottom - r.Top > 200) return w;
        return IntPtr.Zero;
    }

    /// <summary>
    /// Torna <paramref name="window"/> filha da camada do fundo, cobrindo toda a área virtual.
    /// A janela deve ter sido criada SEM WS_VISIBLE.
    /// </summary>
    public static bool Attach(IntPtr window, Host host, Action<string>? log = null)
    {
        // 1) estilos: popup -> filha; layered + alfa 255 antes do SetParent (exigência do 24H2)
        var style = GetWindowLongPtr(window, GWL_STYLE).ToInt64();
        style = (style & ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME | WS_VISIBLE)) | WS_CHILD;
        SetWindowLongPtr(window, GWL_STYLE, new IntPtr(style));
        var ex = GetWindowLongPtr(window, GWL_EXSTYLE).ToInt64() | WS_EX_NOACTIVATE;
        if (host.Raised) ex |= WS_EX_LAYERED;
        SetWindowLongPtr(window, GWL_EXSTYLE, new IntPtr(ex));
        if (host.Raised) SetLayeredWindowAttributes(window, 0, 255, LWA_ALPHA);

        // 2) pai
        SetParent(window, host.Parent);
        if (GetParent(window) != host.Parent) { log?.Invoke("SetParent falhou: erro " + Marshal.GetLastWin32Error()); return false; }

        // 3) tamanho e ordem: no 24H2, logo abaixo dos ícones (acima do WorkerW do fundo)
        Place(window, host);
        log?.Invoke(Describe(host.Raised ? host.Parent : FindWindow("Progman", null), window));
        return IsWindowVisible(window);
    }

    /// <summary>Reafirma tamanho e ordem (o Explorer às vezes recria o WorkerW por cima). Retorna false se o pai sumiu.</summary>
    public static bool Reassert(IntPtr window, Host host)
    {
        if (!IsWindow(host.Parent) || GetParent(window) != host.Parent) return false;
        if (host.Raised)
        {
            // esperado: [ícones, nós, ...WorkerW]
            var above = GetWindow(window, GW_HWNDPREV);
            if (above != host.ShellView) Place(window, host);
        }
        return true;
    }

    private static void Place(IntPtr window, Host host)
    {
        var w = GetSystemMetrics(SM_CXVIRTUALSCREEN); var h = GetSystemMetrics(SM_CYVIRTUALSCREEN);
        if (host.Raised)
            SetWindowPos(window, host.ShellView, 0, 0, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        else
            SetWindowPos(window, IntPtr.Zero, 0, 0, w, h, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOZORDER);
        ShowWindow(window, SW_SHOWNOACTIVATE);
    }

    /// <summary>Pede ao Windows para redesenhar o fundo (depois de fechar a janela animada).</summary>
    public static void Refresh(Host? host)
    {
        var target = host?.Raised == true ? host.Parent : host?.WorkerW ?? FindWindow("Progman", null);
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
        var cls = ClassOf(fg);
        if (cls is "Progman" or "WorkerW") return false;
        return GetSystemMetrics(SM_CMONITORS) == 1;
    }

    // ----- diagnóstico (vai para o log; ajuda a entender o layout de cada PC) -----

    private static string ClassOf(IntPtr h)
    {
        var sb = new StringBuilder(64);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    public static string Describe(IntPtr progman, IntPtr mine = default)
    {
        var sb = new StringBuilder();
        sb.Append($"Windows {Environment.OSVersion.Version}; Progman ex=0x{GetWindowLongPtr(progman, GWL_EXSTYLE).ToInt64():X}; filhos:");
        var c = GetWindow(progman, GW_CHILD);
        var n = 0;
        while (c != IntPtr.Zero && n++ < 12)
        {
            GetWindowRect(c, out var r);
            sb.Append($" [{(c == mine ? "ATMOSPHERE " : "")}{ClassOf(c)} vis={IsWindowVisible(c)} ex=0x{GetWindowLongPtr(c, GWL_EXSTYLE).ToInt64():X} {r.Right - r.Left}x{r.Bottom - r.Top}]");
            c = GetWindow(c, GW_HWNDNEXT);
        }
        if (mine != IntPtr.Zero && GetParent(mine) != progman)
        {
            GetWindowRect(mine, out var r);
            sb.Append($"; Atmosphere pai={ClassOf(GetParent(mine))} vis={IsWindowVisible(mine)} {r.Right - r.Left}x{r.Bottom - r.Top}");
        }
        return sb.ToString();
    }

    // ----- Win32 -----
    private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    private const long WS_CHILD = 0x40000000L, WS_POPUP = 0x80000000L, WS_CAPTION = 0x00C00000L, WS_THICKFRAME = 0x00040000L, WS_VISIBLE = 0x10000000L;
    private const long WS_EX_NOACTIVATE = 0x08000000L, WS_EX_LAYERED = 0x80000L;
    private const uint LWA_ALPHA = 0x2, SMTO_NORMAL = 0;
    private const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    private const uint RDW_INVALIDATE = 0x1, RDW_ERASE = 0x4, RDW_ALLCHILDREN = 0x80, RDW_UPDATENOW = 0x100;
    private const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79, SM_CMONITORS = 80;
    private const uint GW_HWNDNEXT = 2, GW_HWNDPREV = 3, GW_CHILD = 5;
    private const int SW_SHOWNOACTIVATE = 4;

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? name);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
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
