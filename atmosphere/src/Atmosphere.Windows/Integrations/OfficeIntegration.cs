using System.Text.Json;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Models;
using Microsoft.Win32;

namespace Atmosphere.Windows.Integrations;

/// <summary>
/// Microsoft 365 / Office 2016+: muda o "Tema do Office" (Colorido, Cinza-escuro, Preto, Branco ou
/// "Usar configuração do sistema"). É a única personalização de cores que o Office oferece.
/// Grava o mesmo valor que Arquivo → Conta → Tema do Office, inclusive na cópia sincronizada da conta.
/// </summary>
public sealed class OfficeIntegration : IAppIntegration
{
    private const string Common = @"Software\Microsoft\Office\16.0\Common";
    private const string Identities = Common + @"\Roaming\Identities";
    private const string RoamingThemeSubKey = @"Settings\1186\{00000000-0000-0000-0000-000000000000}";

    public string Id => "office";
    public string Name => "Microsoft Office";
    public string Description => "Tema do Office (Preto, Cinza-escuro, Branco, Colorido ou igual ao Windows). Vale para Word, Excel, PowerPoint e Outlook ao reabrir.";

    public IntegrationDetection Detect()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Common);
        return key != null
            ? new IntegrationDetection(true, "Office 2016 ou Microsoft 365 encontrado")
            : new IntegrationDetection(false, "Office não encontrado");
    }

    public bool AppliesTo(ThemePackage theme) => theme.Manifest.Apps?.Office != null;

    public string Capture()
    {
        var values = new List<RegistryValueSnapshot> { RegistryValues.Read(Common, "UI Theme") };
        foreach (var path in RoamingThemeKeys())
            values.Add(RegistryValues.Read(path, "Data"));
        return JsonSerializer.Serialize(values);
    }

    public (ComponentStatus Status, string Message) Apply(ThemePackage theme)
    {
        var (value, label) = theme.Manifest.Apps!.Office!.Theme switch
        {
            "colorful" => (0, "Colorido"),
            "darkGray" => (3, "Cinza-escuro"),
            "black" => (4, "Preto"),
            "white" => (5, "Branco"),
            _ => (6, "Usar configuração do sistema"),
        };
        RegistryValues.WriteDword(Common, "UI Theme", value);
        foreach (var path in RoamingThemeKeys())
            RegistryValues.WriteBinary(path, "Data", BitConverter.GetBytes(value));
        return (ComponentStatus.Applied, $"Tema {label}. Reabra o Word/Excel/Outlook para ver.");
    }

    public void Restore(string snapshot)
    {
        var values = JsonSerializer.Deserialize<List<RegistryValueSnapshot>>(snapshot) ?? new();
        foreach (var v in values)
        {
            // Segurança: só restaura as chaves que esta integração pode tocar.
            var allowed = v.KeyPath == Common && v.Name == "UI Theme"
                          || v.KeyPath.StartsWith(Identities, StringComparison.OrdinalIgnoreCase) && v.Name == "Data";
            if (allowed) RegistryValues.Restore(v);
        }
    }

    /// <summary>Chaves de tema sincronizado das contas conectadas ao Office (só as que já existem).</summary>
    private static IEnumerable<string> RoamingThemeKeys()
    {
        using var ids = Registry.CurrentUser.OpenSubKey(Identities);
        if (ids == null) yield break;
        foreach (var id in ids.GetSubKeyNames())
        {
            var path = $@"{Identities}\{id}\{RoamingThemeSubKey}";
            using var k = Registry.CurrentUser.OpenSubKey(path);
            if (k != null) yield return path;
        }
    }
}
