using System.Runtime.InteropServices;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;
using Atmosphere.Windows.Native;
using Microsoft.Win32;

namespace Atmosphere.Windows;

/// <summary>
/// Papel de parede via IDesktopWallpaper (API COM oficial). Deve ser chamado em uma thread STA.
/// </summary>
public sealed class WallpaperService : IWallpaperService
{
    public WallpaperSnapshot Capture(string backupDirectory)
    {
        var dw = DesktopWallpaperFactory.Create();
        try
        {
            var snapshot = new WallpaperSnapshot
            {
                Position = SafeGet(() => dw.GetPosition(), (int)WallpaperFit.Fill),
                BackgroundColor = SafeGet(() => dw.GetBackgroundColor(), 0u),
                SlideshowWasActive = SafeGet(() => dw.GetStatus().HasFlag(DESKTOP_SLIDESHOW_STATE.Slideshow), false)
                                     || IsSpotlightActive(),
            };

            Directory.CreateDirectory(backupDirectory);
            var copies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var count = dw.GetMonitorDevicePathCount();
            for (uint i = 0; i < count; i++)
            {
                var monitorId = dw.GetMonitorDevicePathAt(i);
                var path = SafeGet(() => dw.GetWallpaper(monitorId), "") ?? "";
                var entry = new MonitorWallpaper { MonitorId = monitorId, OriginalPath = path };

                if (path.Length > 0 && File.Exists(path))
                {
                    if (!copies.TryGetValue(path, out var copy))
                    {
                        // TranscodedWallpaper (cache do Windows) não tem extensão, mas é JPEG.
                        var ext = Path.GetExtension(path);
                        copy = Path.Combine(backupDirectory, $"wallpaper-{copies.Count + 1}{(ext.Length == 0 ? ".jpg" : ext)}");
                        File.Copy(path, copy, overwrite: true);
                        copies[path] = copy;
                    }
                    entry.BackupPath = copy;
                }
                snapshot.Monitors.Add(entry);
            }
            return snapshot;
        }
        finally
        {
            Marshal.FinalReleaseComObject(dw);
        }
    }

    public void Apply(string imagePath, WallpaperFit fit, Rgb? backgroundColor)
    {
        if (!File.Exists(imagePath)) throw new FileNotFoundException("Imagem do papel de parede não encontrada.", imagePath);
        var full = Path.GetFullPath(imagePath);

        var dw = DesktopWallpaperFactory.Create();
        try
        {
            if (backgroundColor is { } bg) dw.SetBackgroundColor(bg.ToColorRef());
            dw.SetPosition((int)fit);
            dw.SetWallpaper(null, full); // null = todos os monitores
        }
        finally
        {
            Marshal.FinalReleaseComObject(dw);
        }
    }

    public void Restore(WallpaperSnapshot snapshot)
    {
        var dw = DesktopWallpaperFactory.Create();
        try
        {
            dw.SetBackgroundColor(snapshot.BackgroundColor);
            dw.SetPosition(snapshot.Position);

            var current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var count = dw.GetMonitorDevicePathCount();
            for (uint i = 0; i < count; i++) current.Add(dw.GetMonitorDevicePathAt(i));

            var matched = snapshot.Monitors.Where(m => current.Contains(m.MonitorId)).ToList();
            if (matched.Count > 0)
            {
                foreach (var m in matched)
                {
                    var path = Usable(m);
                    if (path != null) dw.SetWallpaper(m.MonitorId, path);
                    else SetSolidColorOnly();
                }
            }
            else
            {
                // Os monitores mudaram desde o backup: aplica a primeira imagem original em todos.
                var first = snapshot.Monitors.Select(Usable).FirstOrDefault(p => p != null);
                if (first != null) dw.SetWallpaper(null, first);
                else SetSolidColorOnly();
            }
        }
        finally
        {
            Marshal.FinalReleaseComObject(dw);
        }
    }

    /// <summary>
    /// Prefere o arquivo original (mantém o caminho que o usuário escolheu) se ele ainda tem o mesmo conteúdo;
    /// senão usa a cópia de segurança (o original pode ter sido apagado ou, no caso do cache do Windows, sobrescrito).
    /// </summary>
    private static string? Usable(MonitorWallpaper m)
    {
        var hasOriginal = m.OriginalPath.Length > 0 && File.Exists(m.OriginalPath);
        var hasBackup = m.BackupPath != null && File.Exists(m.BackupPath);
        if (hasOriginal && hasBackup && SameContent(m.OriginalPath, m.BackupPath!)) return m.OriginalPath;
        if (hasBackup) return m.BackupPath;
        return hasOriginal ? m.OriginalPath : null;
    }

    private static bool SameContent(string a, string b)
    {
        try
        {
            var fa = new FileInfo(a);
            var fb = new FileInfo(b);
            if (fa.Length != fb.Length) return false;
            using var sa = fa.OpenRead();
            using var sb = fb.OpenRead();
            return System.Security.Cryptography.SHA256.HashData(sa).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(sb));
        }
        catch { return false; }
    }

    /// <summary>Sem imagem: apenas a cor sólida de fundo (via SystemParametersInfo, que aceita caminho vazio).</summary>
    private static void SetSolidColorOnly() =>
        NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETDESKWALLPAPER, 0, "", NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);

    private static bool IsSpotlightActive()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\DesktopSpotlight\Settings");
        return key?.GetValue("EnabledState") is int v && v != 0;
    }

    private static T SafeGet<T>(Func<T> f, T fallback)
    {
        try { return f(); } catch { return fallback; }
    }
}
