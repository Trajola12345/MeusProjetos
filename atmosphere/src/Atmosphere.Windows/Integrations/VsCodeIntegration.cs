using System.Text;
using System.Text.Json;
using Atmosphere.Core.Abstractions;
using Atmosphere.Core.Models;
using Atmosphere.Core.Text;

namespace Atmosphere.Windows.Integrations;

/// <summary>
/// Visual Studio Code: troca "workbench.colorTheme" no settings.json do usuário.
/// Só essa chave é alterada; comentários e demais configurações são preservados. O VS Code aplica na hora.
/// </summary>
public sealed class VsCodeIntegration : IAppIntegration
{
    private const string Key = "workbench.colorTheme";
    private sealed record Snapshot(bool FileExisted, string? RawValue);

    private static string UserDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Code", "User");
    private static string SettingsPath => Path.Combine(UserDir, "settings.json");

    public string Id => "vscode";
    public string Name => "Visual Studio Code";
    public string Description => "Tema de cores do editor (muda na hora, sem reiniciar).";

    public IntegrationDetection Detect() =>
        Directory.Exists(UserDir)
            ? new IntegrationDetection(true, "Configurações do usuário encontradas")
            : new IntegrationDetection(false, "VS Code não encontrado");

    public bool AppliesTo(ThemePackage theme) => !string.IsNullOrWhiteSpace(theme.Manifest.Apps?.Vscode?.ColorTheme);

    public string Capture()
    {
        var exists = File.Exists(SettingsPath);
        var raw = exists ? JsoncEditor.GetRaw(File.ReadAllText(SettingsPath), Key) : null;
        return JsonSerializer.Serialize(new Snapshot(exists, raw));
    }

    public (ComponentStatus Status, string Message) Apply(ThemePackage theme)
    {
        var name = theme.Manifest.Apps!.Vscode!.ColorTheme!;
        var text = File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : "{\n}\n";
        WriteAtomic(JsoncEditor.SetRaw(text, Key, JsoncEditor.Quote(name)));
        return (ComponentStatus.Applied, $"Tema \"{name}\".");
    }

    public void Restore(string snapshot)
    {
        var s = JsonSerializer.Deserialize<Snapshot>(snapshot)!;
        if (!File.Exists(SettingsPath)) return;
        var text = File.ReadAllText(SettingsPath);
        WriteAtomic(s.RawValue == null ? JsoncEditor.Remove(text, Key) : JsoncEditor.SetRaw(text, Key, s.RawValue));
    }

    private static void WriteAtomic(string text)
    {
        Directory.CreateDirectory(UserDir);
        var tmp = SettingsPath + ".atmosphere.tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        File.Move(tmp, SettingsPath, overwrite: true);
    }
}
