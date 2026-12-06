using Atmosphere.Core.Models;
using Atmosphere.Core.Themes;

namespace Atmosphere.Tests;

public class ThemeRepositoryTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "atm-tests-" + Guid.NewGuid().ToString("N"));

    public ThemeRepositoryTests() => Directory.CreateDirectory(_tmp);
    public void Dispose() { try { Directory.Delete(_tmp, true); } catch { } }

    public static string RepoThemesDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "themes"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "themes");
    }

    [Fact]
    public void The_four_builtin_themes_are_valid()
    {
        var result = new ThemeRepository().LoadAll(new[] { new ThemeSource(RepoThemesDir(), true) });
        Assert.Empty(result.Problems);
        var ids = result.Themes.Select(t => t.Id).ToList();
        Assert.Subset(ids.ToHashSet(), new[] { "cozy-cabana", "dark-academia", "nature-zen", "scifi-futurista" }.ToHashSet());
        Assert.True(ids.Count >= 12, $"esperava ao menos 12 temas, achei {ids.Count}");
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(result.Themes, t => Assert.True(File.Exists(t.WallpaperPath)));
        Assert.All(result.Themes, t => Assert.NotEmpty(t.Manifest.Audio!.Ambience));
        Assert.All(result.Themes, t => Assert.NotNull(t.Manifest.Apps!.Office));
        // Seções ainda não usadas são preservadas, não descartadas.
        Assert.All(result.Themes, t => Assert.True(t.Manifest.Extensions!.ContainsKey("widgets")));
    }

    private string WriteTheme(string folder, string json, bool withImage = true)
    {
        var dir = Path.Combine(_tmp, folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "theme.json"), json);
        if (withImage) File.WriteAllBytes(Path.Combine(dir, "bg.png"), new byte[] { 1, 2, 3 });
        return dir;
    }

    [Fact]
    public void Invalid_theme_is_reported_not_loaded()
    {
        WriteTheme("ruim", """{ "id": "Ruim Demais", "name": "", "palette": { "accent": "azul" } }""");
        var result = new ThemeRepository().LoadAll(new[] { new ThemeSource(_tmp, false) });
        Assert.Empty(result.Themes);
        Assert.Contains(result.Problems, p => p.Contains("id deve"));
        Assert.Contains(result.Problems, p => p.Contains("name"));
        Assert.Contains(result.Problems, p => p.Contains("palette.accent"));
    }

    [Fact]
    public void Wallpaper_outside_theme_folder_is_rejected()
    {
        WriteTheme("fuga", """{ "id": "fuga", "name": "Fuga", "wallpaper": { "file": "../../etc/passwd" } }""");
        var result = new ThemeRepository().LoadAll(new[] { new ThemeSource(_tmp, false) });
        Assert.Empty(result.Themes);
        Assert.Contains(result.Problems, p => p.Contains("dentro da pasta"));
    }

    [Fact]
    public void Malformed_json_does_not_break_other_themes()
    {
        WriteTheme("quebrado", "{ isto não é json");
        WriteTheme("bom", """{ "id": "bom", "name": "Bom", "wallpaper": { "file": "bg.png", "fit": "fit" } }""");
        var result = new ThemeRepository().LoadAll(new[] { new ThemeSource(_tmp, false) });
        Assert.Single(result.Themes);
        Assert.Single(result.Problems);
    }

    [Fact]
    public void Unknown_sound_and_office_theme_are_rejected()
    {
        WriteTheme("som", """{ "id": "som", "name": "Som", "audio": { "ambience": [ { "sound": "baleia" } ] }, "apps": { "office": { "theme": "roxo" } } }""");
        var result = new ThemeRepository().LoadAll(new[] { new ThemeSource(_tmp, false) });
        Assert.Empty(result.Themes);
        Assert.Contains(result.Problems, p => p.Contains("baleia"));
        Assert.Contains(result.Problems, p => p.Contains("apps.office.theme"));
    }

    [Fact]
    public void User_theme_overrides_builtin_with_same_id()
    {
        var user = Path.Combine(_tmp, "user");
        Directory.CreateDirectory(user);
        var dir = Path.Combine(user, "meu-dark");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "theme.json"), """{ "id": "dark-academia", "name": "Minha Biblioteca" }""");

        var result = new ThemeRepository().LoadAll(new[] { new ThemeSource(RepoThemesDir(), true), new ThemeSource(user, false) });
        var t = Assert.Single(result.Themes, t => t.Id == "dark-academia");
        Assert.Equal("Minha Biblioteca", t.Name);
        Assert.False(t.IsBuiltIn);
    }
}
