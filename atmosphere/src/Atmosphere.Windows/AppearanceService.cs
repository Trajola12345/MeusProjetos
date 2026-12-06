using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Color;
using Atmosphere.Core.Models;
using Atmosphere.Windows.Native;
using Microsoft.Win32;

namespace Atmosphere.Windows;

/// <summary>
/// Modo claro/escuro, cor de destaque e transparência.
/// O Windows não tem API pública para escrever essas preferências; o próprio app Configurações grava
/// os valores abaixo em HKCU (somente do usuário atual, sem administrador) e avisa o sistema com WM_SETTINGCHANGE.
/// Todos os valores tocados são salvos antes (Capture) e podem ser devolvidos exatamente (Restore).
/// </summary>
public sealed class AppearanceService : IAppearanceService
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string Dwm = @"Software\Microsoft\Windows\DWM";
    private const string Accent = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    private const string Desktop = @"Control Panel\Desktop";

    /// <summary>Todos os valores que o Atmosphere pode alterar. Nada fora desta lista é tocado.</summary>
    public static readonly (string Key, string Name)[] ManagedValues =
    {
        (Personalize, "AppsUseLightTheme"),
        (Personalize, "SystemUsesLightTheme"),
        (Personalize, "ColorPrevalence"),
        (Personalize, "EnableTransparency"),
        (Dwm, "AccentColor"),
        (Dwm, "ColorizationColor"),
        (Dwm, "ColorizationAfterglow"),
        (Dwm, "ColorPrevalence"),
        (Accent, "AccentPalette"),
        (Accent, "AccentColorMenu"),
        (Accent, "StartColorMenu"),
        (Desktop, "AutoColorization"),
    };

    public AppearanceSnapshot Capture()
    {
        var snapshot = new AppearanceSnapshot();
        foreach (var (keyPath, name) in ManagedValues)
            snapshot.Values.Add(RegistryValues.Read(keyPath, name));
        return snapshot;
    }

    public void ApplyMode(ThemeMode mode)
    {
        if (mode == ThemeMode.Keep) return;
        var light = mode == ThemeMode.Light ? 1 : 0;
        RegistryValues.WriteDword(Personalize, "AppsUseLightTheme", light);
        RegistryValues.WriteDword(Personalize, "SystemUsesLightTheme", light);
        Notify();
    }

    public void ApplyTransparency(bool enabled)
    {
        RegistryValues.WriteDword(Personalize, "EnableTransparency", enabled ? 1 : 0);
        Notify();
    }

    public void ApplyAccent(Rgb accent, bool? onStartAndTaskbar, bool? onTitleBars)
    {
        var palette = AccentPalette.Generate(accent);

        // Desliga "escolher cor automaticamente a partir do papel de parede", senão o Windows sobrescreve.
        RegistryValues.WriteDword(Desktop, "AutoColorization", 0);

        RegistryValues.WriteBinary(Accent, "AccentPalette", palette.ToRegistryBytes());
        RegistryValues.WriteDword(Accent, "AccentColorMenu", unchecked((int)palette.Dark1.ToAbgr()));
        RegistryValues.WriteDword(Accent, "StartColorMenu", unchecked((int)palette.Dark2.ToAbgr()));

        RegistryValues.WriteDword(Dwm, "AccentColor", unchecked((int)accent.ToAbgr()));
        RegistryValues.WriteDword(Dwm, "ColorizationColor", unchecked((int)accent.ToArgb(0xC4)));
        RegistryValues.WriteDword(Dwm, "ColorizationAfterglow", unchecked((int)accent.ToArgb(0xC4)));

        if (onTitleBars is { } tb) RegistryValues.WriteDword(Dwm, "ColorPrevalence", tb ? 1 : 0);
        if (onStartAndTaskbar is { } st) RegistryValues.WriteDword(Personalize, "ColorPrevalence", st ? 1 : 0);

        Notify();
    }

    public void Restore(AppearanceSnapshot snapshot)
    {
        var errors = new List<string>();
        foreach (var value in snapshot.Values)
        {
            // Segurança extra: só restaura valores que pertencem à lista gerenciada.
            if (!ManagedValues.Any(m => m.Key == value.KeyPath && m.Name == value.Name)) continue;
            try { RegistryValues.Restore(value); }
            catch (Exception ex) { errors.Add($"{value.Name}: {ex.Message}"); }
        }
        Notify();
        if (errors.Count > 0) throw new InvalidOperationException("Alguns valores não foram restaurados: " + string.Join("; ", errors));
    }

    private static void Notify()
    {
        NativeMethods.BroadcastSettingChange("ImmersiveColorSet");
        NativeMethods.BroadcastSettingChange("WindowsThemeElement");
    }
}
