using System.Globalization;
using Atmosphere.Core.Models;
using Microsoft.Win32;

namespace Atmosphere.Windows;

/// <summary>Leitura/escrita de valores em HKEY_CURRENT_USER (nunca HKLM, nunca exige administrador).</summary>
internal static class RegistryValues
{
    public static RegistryValueSnapshot Read(string keyPath, string name)
    {
        var snap = new RegistryValueSnapshot { KeyPath = keyPath, Name = name, Exists = false };
        using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: false);
        if (key == null) return snap;
        var raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (raw == null) return snap;

        var kind = key.GetValueKind(name);
        snap.Exists = true;
        snap.Kind = kind.ToString();
        snap.Data = raw switch
        {
            int i => i.ToString(CultureInfo.InvariantCulture),
            long l => l.ToString(CultureInfo.InvariantCulture),
            byte[] b => Convert.ToBase64String(b),
            string s => s,
            string[] arr => string.Join("\0", arr),
            _ => raw.ToString(),
        };
        return snap;
    }

    public static void WriteDword(string keyPath, string name, int value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
        // Alguns valores (ex.: AutoColorization em versões antigas) existem como texto: mantém o tipo original.
        if (key.GetValue(name) is string)
            key.SetValue(name, value.ToString(CultureInfo.InvariantCulture), RegistryValueKind.String);
        else
            key.SetValue(name, value, RegistryValueKind.DWord);
    }

    public static void WriteBinary(string keyPath, string name, byte[] value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath, writable: true);
        key.SetValue(name, value, RegistryValueKind.Binary);
    }

    public static void Restore(RegistryValueSnapshot s)
    {
        using var key = Registry.CurrentUser.CreateSubKey(s.KeyPath, writable: true);
        if (!s.Exists)
        {
            key.DeleteValue(s.Name, throwOnMissingValue: false);
            return;
        }

        var kind = Enum.TryParse<RegistryValueKind>(s.Kind, out var k) ? k : RegistryValueKind.String;
        object data = kind switch
        {
            RegistryValueKind.DWord => int.Parse(s.Data ?? "0", CultureInfo.InvariantCulture),
            RegistryValueKind.QWord => long.Parse(s.Data ?? "0", CultureInfo.InvariantCulture),
            RegistryValueKind.Binary => Convert.FromBase64String(s.Data ?? ""),
            RegistryValueKind.MultiString => (s.Data ?? "").Split('\0'),
            _ => s.Data ?? "",
        };
        key.SetValue(s.Name, data, kind);
    }
}
