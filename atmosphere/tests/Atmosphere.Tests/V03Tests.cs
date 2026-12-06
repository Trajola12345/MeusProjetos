using System.IO.Compression;
using Atmosphere.Core.Color;
using Atmosphere.Core.Scheduling;
using Atmosphere.Core.Themes;
using Atmosphere.Core.Updates;

namespace Atmosphere.Tests;

public class SchedulerTests
{
    private static readonly List<ScheduleRule> Rules = new()
    {
        new() { Time = "07:00", ThemeId = "manha" },
        new() { Time = "18:30", ThemeId = "noite" },
        new() { Time = "09:00", ThemeId = "fds", Days = new() { 0, 6 } },
    };

    [Fact]
    public void Picks_latest_rule_already_passed()
    {
        var wed = new DateTime(2026, 12, 9, 12, 0, 0); // quarta
        Assert.Equal("manha", ThemeScheduler.Current(Rules, wed)!.Rule.ThemeId);
        Assert.Equal("noite", ThemeScheduler.Current(Rules, wed.AddHours(7))!.Rule.ThemeId);
    }

    [Fact]
    public void Before_first_rule_uses_previous_day()
    {
        var wedEarly = new DateTime(2026, 12, 9, 5, 0, 0);
        var due = ThemeScheduler.Current(Rules, wedEarly)!;
        Assert.Equal("noite", due.Rule.ThemeId);
        Assert.Equal(new DateTime(2026, 12, 8, 18, 30, 0), due.Since);
    }

    [Fact]
    public void Day_filter_is_respected()
    {
        var sat = new DateTime(2026, 12, 12, 10, 0, 0); // sábado
        Assert.Equal("fds", ThemeScheduler.Current(Rules, sat)!.Rule.ThemeId);
        var fri = new DateTime(2026, 12, 11, 10, 0, 0);
        Assert.Equal("manha", ThemeScheduler.Current(Rules, fri)!.Rule.ThemeId);
    }

    [Fact]
    public void Fires_only_when_the_rule_changes()
    {
        var t = new DateTime(2026, 12, 9, 12, 0, 0);
        var first = ThemeScheduler.ToFire(Rules, t, null)!;
        Assert.Null(ThemeScheduler.ToFire(Rules, t.AddHours(1), first.Key));
        Assert.NotNull(ThemeScheduler.ToFire(Rules, t.AddHours(7), first.Key));
    }

    [Fact]
    public void Empty_or_invalid_rules_do_nothing()
    {
        Assert.Null(ThemeScheduler.Current(new[] { new ScheduleRule { Time = "xx", ThemeId = "a" } }, DateTime.Now));
        Assert.Null(ThemeScheduler.Current(Array.Empty<ScheduleRule>(), DateTime.Now));
    }
}

public class ThemeArchiveTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "atm-arch-" + Guid.NewGuid().ToString("N"));
    public ThemeArchiveTests() => Directory.CreateDirectory(_tmp);
    public void Dispose() { try { Directory.Delete(_tmp, true); } catch { } }

    private ThemePackageInfo Builtin(string id)
    {
        var r = new ThemeRepository().LoadAll(new[] { new ThemeSource(ThemeRepositoryTests.RepoThemesDir(), true) });
        var p = r.Themes.Single(t => t.Id == id);
        return new ThemePackageInfo(p);
    }

    public sealed record ThemePackageInfo(Atmosphere.Core.Models.ThemePackage Package);

    [Fact]
    public void Export_then_import_roundtrip()
    {
        var theme = Builtin("cozy-cabana").Package;
        var file = Path.Combine(_tmp, "cozy.atmosphere");
        ThemeArchive.Export(theme, file);
        var user = Path.Combine(_tmp, "user");

        var r = ThemeArchive.Import(file, user, overwrite: false);
        Assert.True(r.Success, r.Message);
        Assert.Equal("cozy-cabana", r.ThemeId);
        Assert.True(File.Exists(Path.Combine(user, "cozy-cabana", "wallpaper.jpg")));

        var again = ThemeArchive.Import(file, user, overwrite: false);
        Assert.False(again.Success);
        Assert.True(again.AlreadyExisted);
        Assert.True(ThemeArchive.Import(file, user, overwrite: true).Success);
    }

    [Fact]
    public void Accepts_theme_inside_single_folder()
    {
        var theme = Builtin("nature-zen").Package;
        var file = Path.Combine(_tmp, "nz.zip");
        ZipFile.CreateFromDirectory(theme.Directory, file, CompressionLevel.Fastest, includeBaseDirectory: true);
        Assert.True(ThemeArchive.Import(file, Path.Combine(_tmp, "u"), false).Success);
    }

    [Fact]
    public void Rejects_zip_slip_and_garbage()
    {
        var evil = Path.Combine(_tmp, "evil.atmosphere");
        using (var z = ZipFile.Open(evil, ZipArchiveMode.Create))
        {
            var e = z.CreateEntry("../../fora.txt");
            using var w = new StreamWriter(e.Open());
            w.Write("x");
        }
        var r = ThemeArchive.Import(evil, Path.Combine(_tmp, "u"), false);
        Assert.False(r.Success);
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "fora.txt")));

        var junk = Path.Combine(_tmp, "junk.atmosphere");
        File.WriteAllText(junk, "isto não é zip");
        Assert.False(ThemeArchive.Import(junk, Path.Combine(_tmp, "u"), false).Success);
    }

    [Fact]
    public void Rejects_invalid_theme()
    {
        var src = Path.Combine(_tmp, "bad");
        Directory.CreateDirectory(src);
        File.WriteAllText(Path.Combine(src, "theme.json"), "{\"schemaVersion\":1,\"id\":\"Bad Id\",\"name\":\"x\"}");
        var file = Path.Combine(_tmp, "bad.atmosphere");
        ZipFile.CreateFromDirectory(src, file);
        Assert.False(ThemeArchive.Import(file, Path.Combine(_tmp, "u"), false).Success);
    }

    [Fact]
    public void WriteManifest_produces_loadable_theme()
    {
        var m = Builtin("dark-academia").Package.Manifest;
        m.Id = "meu-tema"; m.Name = "Meu tema ção";
        var dir = Path.Combine(_tmp, "meu-tema");
        ThemeArchive.CopyDirectory(Builtin("dark-academia").Package.Directory, dir);
        ThemeArchive.WriteManifest(m, dir);
        var (p, problems) = new ThemeRepository().Load(dir, false);
        Assert.NotNull(p);
        Assert.Empty(problems);
        Assert.Contains("Meu tema ção", File.ReadAllText(Path.Combine(dir, "theme.json")));
    }
}

public class PaletteAndUpdateTests
{
    [Fact]
    public void Dark_image_gives_dark_palette_with_readable_text()
    {
        var px = new List<byte>();
        for (var i = 0; i < 2000; i++) px.AddRange(i % 10 == 0 ? new byte[] { 220, 120, 40 } : new byte[] { 20, 25, 40 });
        var p = PaletteExtractor.Suggest(px.ToArray());
        Assert.True(p.IsDark);
        Assert.True(p.Text.RelativeLuminance() > p.Background.RelativeLuminance() + 0.5);
        var (h, _, _) = p.Accent.ToHsl();
        Assert.InRange(h * 360, 15, 45); // laranja da imagem (matiz em 0..1)
    }

    [Fact]
    public void Light_image_gives_light_palette()
    {
        var px = Enumerable.Repeat(new byte[] { 235, 230, 220 }, 1000).SelectMany(x => x).ToArray();
        var p = PaletteExtractor.Suggest(px);
        Assert.False(p.IsDark);
        Assert.True(p.Text.RelativeLuminance() < 0.1);
    }

    private const string Releases = """
    [
      {"tag_name":"atmosphere-v0.4.0","draft":false,"prerelease":true,"name":"pre","body":"","html_url":"h",
       "assets":[{"name":"Atmosphere-Setup-0.4.0.exe","browser_download_url":"u4"}]},
      {"tag_name":"atmosphere-v0.3.1","draft":false,"prerelease":false,"name":"Atmosphere 0.3.1",
       "body":"Novidades\n\nSHA256: ABCDEF0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789","html_url":"page",
       "assets":[{"name":"Atmosphere-Setup-0.3.1.exe","browser_download_url":"u31"}]},
      {"tag_name":"atmosphere-v0.9.0","draft":true,"prerelease":false,"name":"d","body":"","html_url":"h",
       "assets":[{"name":"Atmosphere-Setup-0.9.0.exe","browser_download_url":"u9"}]},
      {"tag_name":"outro-projeto-v5.0.0","draft":false,"prerelease":false,"name":"x","body":"","html_url":"h",
       "assets":[{"name":"Atmosphere-Setup-5.exe","browser_download_url":"x"}]},
      {"tag_name":"atmosphere-v0.3.5","draft":false,"prerelease":false,"name":"sem instalador","body":"","html_url":"h","assets":[]}
    ]
    """;

    [Fact]
    public void Finds_newest_stable_release_with_installer()
    {
        var u = UpdateParser.Newest(Releases, new Version(0, 3, 0))!;
        Assert.Equal(new Version(0, 3, 1), u.Version);
        Assert.Equal("u31", u.DownloadUrl);
        Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", u.Sha256);
    }

    [Fact]
    public void Prerelease_only_when_asked_and_none_when_up_to_date()
    {
        Assert.Equal("u4", UpdateParser.Newest(Releases, new Version(0, 3, 0), includePrereleases: true)!.DownloadUrl);
        Assert.Null(UpdateParser.Newest(Releases, new Version(0, 3, 1, 0)));
        Assert.Null(UpdateParser.Newest("[]", new Version(0, 1, 0)));
    }
}

public class ThemeIdTests
{
    [Theory]
    [InlineData("Café Parisiense", "cafe-parisiense")]
    [InlineData("  Rosa  Choque!! ", "rosa-choque")]
    [InlineData("☆", "meu-tema")]
    public void Slugifies_names(string name, string expected) => Assert.Equal(expected, ThemeIds.FromName(name, Array.Empty<string>()));

    [Fact]
    public void Avoids_taken_ids()
    {
        Assert.Equal("zen-3", ThemeIds.FromName("Zen", new[] { "zen", "zen-2" }));
    }
}

public class TolerantUpdateTests
{
    [Fact]
    public void Version_comes_from_installer_name_and_sha_from_github_digest()
    {
        // Caso real: tag sem hífen e com número diferente, notas sem SHA.
        const string json = """
        [{"tag_name":"atmospherev0.4.1","draft":false,"prerelease":false,"name":"atmosphereV0.4.1","body":"","html_url":"p",
          "assets":[{"name":"Atmosphere-Setup-0.3.2.exe","browser_download_url":"u",
                     "digest":"sha256:670e3a9434fa5807f8f9935d9bc3e9a21f58a6c9d69b2cb87443ab699effc72a"}]}]
        """;
        var u = UpdateParser.Newest(json, new Version(0, 3, 1))!;
        Assert.Equal(new Version(0, 3, 2), u.Version);
        Assert.Equal("670e3a9434fa5807f8f9935d9bc3e9a21f58a6c9d69b2cb87443ab699effc72a", u.Sha256);
        Assert.Null(UpdateParser.Newest(json, new Version(0, 3, 2))); // depois de instalar, não oferece de novo
    }

    [Theory]
    [InlineData("atmosphere-v0.5.0")]
    [InlineData("atmospherev0.5.0")]
    [InlineData("v0.5.0")]
    [InlineData("0.5.0")]
    public void Tag_variants_work_when_installer_has_no_version(string tag)
    {
        var json = $$"""
        [{"tag_name":"{{tag}}","draft":false,"prerelease":false,"name":"x","body":"SHA256: {{new string('a', 64)}}","html_url":"p",
          "assets":[{"name":"Atmosphere-Setup.exe","browser_download_url":"u"}]}]
        """;
        Assert.Equal(new Version(0, 5, 0), UpdateParser.Newest(json, new Version(0, 3, 1))!.Version);
    }
}

public class TasksAndAchievementsTests : IDisposable
{
    private readonly string _db = Path.Combine(Path.GetTempPath(), "atm-tasks-" + Guid.NewGuid().ToString("N") + ".db");
    public void Dispose() { try { File.Delete(_db); } catch { } }

    [Fact]
    public void Tasks_roundtrip_and_done_ones_disappear_after_the_day()
    {
        var store = new Atmosphere.Data.SqliteStateStore(_db);
        var a = new Atmosphere.Core.Focus.TaskItem { Title = "Estudar cálculo", Estimate = 3 };
        var b = new Atmosphere.Core.Focus.TaskItem { Title = "Ler capítulo 2" };
        store.AddTask(a); store.AddTask(b);
        a.Pomodoros = 2; a.DoneAt = DateTimeOffset.Now.AddDays(-2); store.UpdateTask(a);
        var today = store.GetTasks(DateTimeOffset.Now.Date);
        Assert.Single(today);
        Assert.Equal("Ler capítulo 2", today[0].Title);
        Assert.Equal(1, store.CountDoneTasks());
        store.LogFocusSession(new Atmosphere.Core.Models.FocusSession { StartedAt = DateTimeOffset.Now, Seconds = 1500, Completed = true, TaskId = b.Id });
        Assert.Equal(b.Id, store.GetFocusSessions(DateTimeOffset.Now.AddHours(-1)).Single().TaskId);
        store.DeleteTask(b.Id);
        Assert.Empty(store.GetTasks(DateTimeOffset.Now.Date));
    }

    [Fact]
    public void Achievements_are_computed_from_local_history()
    {
        var now = new DateTime(2026, 12, 9, 23, 0, 0);
        var sessions = new List<Atmosphere.Core.Models.FocusSession>();
        for (var d = 0; d < 7; d++)
            for (var k = 0; k < (d == 0 ? 8 : 1); k++)
                sessions.Add(new() { StartedAt = new DateTimeOffset(now.Date.AddDays(-d).AddHours(9 + k)), Seconds = 1500, Completed = true, ThemeId = "t" + (k % 3) });
        sessions.Add(new() { StartedAt = new DateTimeOffset(now.AddMinutes(-25)), Seconds = 1500, Completed = true, ThemeId = "t9" });
        var res = Atmosphere.Core.Focus.Achievements.Evaluate(new(sessions, 12, 100, now)).ToDictionary(a => a.Definition.Id);
        Assert.True(res["first-focus"].Unlocked);
        Assert.True(res["sessions-10"].Unlocked);
        Assert.False(res["sessions-50"].Unlocked);
        Assert.Equal("15/50", res["sessions-50"].ProgressText);
        Assert.True(res["streak-7"].Unlocked);
        Assert.True(res["marathon"].Unlocked);
        Assert.True(res["night-owl"].Unlocked);
        Assert.False(res["early-bird"].Unlocked);
        Assert.True(res["tasks-10"].Unlocked);
        Assert.True(res["goal-1"].Unlocked);
        Assert.False(res["explorer"].Unlocked); // 4 ambientes
        Assert.Equal(1, Atmosphere.Core.Focus.Achievements.GoalStreak(new(sessions, 0, 100, now)));
    }
}
