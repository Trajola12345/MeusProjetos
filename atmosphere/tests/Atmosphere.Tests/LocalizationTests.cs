using System.Text.Json;
using System.Text.RegularExpressions;
using Atmosphere.Core.Models;
using Atmosphere.Core.Themes;
using Xunit;

namespace Atmosphere.Tests;

/// <summary>Garante que a versão em inglês não fica com buracos: todo texto da interface tem tradução.</summary>
public class LocalizationTests
{
    private static string Root => Directory.GetParent(ThemeRepositoryTests.RepoThemesDir())!.FullName;
    private static string AppDir => Path.Combine(Root, "src", "Atmosphere.App");

    private static Dictionary<string, string> Read(string name) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppDir, "Strings", name)))!;

    [Fact]
    public void Every_xaml_key_exists_and_has_english()
    {
        var pt = Read("pt.json");
        var en = Read("en.json");
        foreach (var file in Directory.EnumerateFiles(AppDir, "*.xaml", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"\{l:T (s\d{4})\}"))
            {
                Assert.True(pt.ContainsKey(m.Groups[1].Value), $"{Path.GetFileName(file)}: chave {m.Groups[1].Value} sem texto");
                Assert.True(en.ContainsKey(pt[m.Groups[1].Value]), $"Sem tradução: {pt[m.Groups[1].Value]}");
            }
    }

    [Fact]
    public void Every_code_string_has_english_with_same_placeholders()
    {
        var en = Read("en.json");
        var missing = new List<string>();
        foreach (var file in Directory.EnumerateFiles(AppDir, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"Loc\.[TF]\(\s*""((?:[^""\\]|\\.)*)"""))
            {
                var pt = JsonSerializer.Deserialize<string>("\"" + m.Groups[1].Value + "\"")!;
                if (pt is "Atmosphere") continue;
                if (!en.TryGetValue(pt, out var tr)) { missing.Add(pt); continue; }
                var ph = (string s) => string.Join(",", Regex.Matches(s, @"\{\d\}").Select(x => x.Value).OrderBy(x => x));
                Assert.Equal(ph(pt), ph(tr));
            }
        Assert.Empty(missing);
    }

    [Fact]
    public void Builtin_sounds_have_english_names()
    {
        var en = Read("en.json");
        foreach (var s in Atmosphere.Core.Audio.SoundCatalog.BuiltIn)
        {
            Assert.True(en.ContainsKey(s.Label), s.Label);
            Assert.True(en.ContainsKey(s.Category), s.Category);
        }
    }

    [Fact]
    public void Builtin_themes_have_english_name_and_description()
    {
        var result = new ThemeRepository().LoadAll(new[] { new ThemeSource(ThemeRepositoryTests.RepoThemesDir(), true) });
        foreach (var t in result.Themes)
        {
            Assert.True(t.Manifest.Extensions!.TryGetValue("i18n", out var i18n), t.Id);
            var e = i18n.GetProperty("en");
            Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("name").GetString()), t.Id);
            Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("description").GetString()), t.Id);
        }
    }
}
