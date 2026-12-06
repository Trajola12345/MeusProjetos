using System.Runtime.InteropServices;

namespace Atmosphere.Windows.Native;

// API oficial do Windows 8+ para papel de parede por monitor (shobjidl_core.h).
// https://learn.microsoft.com/windows/win32/api/shobjidl_core/nn-shobjidl_core-idesktopwallpaper

[StructLayout(LayoutKind.Sequential)]
internal struct RECT { public int Left, Top, Right, Bottom; }

internal enum DESKTOP_SLIDESHOW_DIRECTION { Forward = 0, Backward = 1 }

[Flags]
internal enum DESKTOP_SLIDESHOW_STATE
{
    Enabled = 0x1,
    Slideshow = 0x2,
    DisabledByRemoteSession = 0x4,
}

[ComImport]
[Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDesktopWallpaper
{
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

    [return: MarshalAs(UnmanagedType.LPWStr)]
    string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorID);

    [return: MarshalAs(UnmanagedType.LPWStr)]
    string GetMonitorDevicePathAt(uint monitorIndex);

    uint GetMonitorDevicePathCount();

    RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorID);

    void SetBackgroundColor(uint color);
    uint GetBackgroundColor();

    void SetPosition(int position);
    int GetPosition();

    void SetSlideshow(IntPtr items);
    IntPtr GetSlideshow();

    void SetSlideshowOptions(int options, uint slideshowTick);
    void GetSlideshowOptions(out int options, out uint slideshowTick);

    void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string? monitorID, DESKTOP_SLIDESHOW_DIRECTION direction);

    DESKTOP_SLIDESHOW_STATE GetStatus();

    void Enable([MarshalAs(UnmanagedType.Bool)] bool enable);
}

[ComImport]
[Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
internal class DesktopWallpaperClass { }

internal static class DesktopWallpaperFactory
{
    public static IDesktopWallpaper Create() => (IDesktopWallpaper)new DesktopWallpaperClass();
}
