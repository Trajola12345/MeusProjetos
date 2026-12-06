using Atmosphere.Core.Models;
using Atmosphere.Windows.Native;

namespace Atmosphere.Windows;

/// <summary>
/// Modo foco: desliga as notificações em pop-up (banners) do Windows durante o Pomodoro e religa depois.
/// Usa a mesma opção de Configurações → Sistema → Notificações, somente no perfil do usuário.
/// O valor original é guardado e devolvido exatamente.
/// </summary>
public sealed class FocusModeService
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
    private const string Name = "ToastEnabled";

    public RegistryValueSnapshot Silence()
    {
        var before = RegistryValues.Read(Key, Name);
        RegistryValues.WriteDword(Key, Name, 0);
        NativeMethods.BroadcastSettingChange("PushNotifications");
        return before;
    }

    public void Restore(RegistryValueSnapshot before)
    {
        if (before.KeyPath != Key || before.Name != Name) return;
        RegistryValues.Restore(before);
        NativeMethods.BroadcastSettingChange("PushNotifications");
    }
}
