using Atmosphere.Core.Text;

namespace Atmosphere.Tests;

public class JsoncEditorTests
{
    private const string Sample = """
        {
            // minhas configurações
            "editor.fontSize": 14,
            "workbench.colorTheme": "Default Dark Modern", /* tema */
            "files.exclude": { "**/.git": true, "a,b": "}" },
            "editor.rulers": [80, 120],
        }
        """;

    [Fact]
    public void Reads_top_level_values_ignoring_nested_and_comments()
    {
        Assert.Equal("\"Default Dark Modern\"", JsoncEditor.GetRaw(Sample, "workbench.colorTheme"));
        Assert.Equal("14", JsoncEditor.GetRaw(Sample, "editor.fontSize"));
        Assert.Null(JsoncEditor.GetRaw(Sample, "**/.git"));
    }

    [Fact]
    public void Replaces_only_the_value_and_keeps_comments()
    {
        var t = JsoncEditor.SetRaw(Sample, "workbench.colorTheme", JsoncEditor.Quote("Kimbie Dark"));
        Assert.Contains("\"workbench.colorTheme\": \"Kimbie Dark\", /* tema */", t);
        Assert.Contains("// minhas configurações", t);
        Assert.Equal("[80, 120]", JsoncEditor.GetRaw(t, "editor.rulers"));
    }

    [Fact]
    public void Adds_missing_key_and_removes_it_back_to_equivalent_json()
    {
        var t = JsoncEditor.SetRaw(Sample, "novo", "true");
        Assert.Equal("true", JsoncEditor.GetRaw(t, "novo"));
        var back = JsoncEditor.Remove(t, "novo");
        Assert.Null(JsoncEditor.GetRaw(back, "novo"));
        Assert.Equal("14", JsoncEditor.GetRaw(back, "editor.fontSize"));
        Assert.Equal(Sample, back);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{\n}\n")]
    public void Works_on_empty_files(string text)
    {
        var t = JsoncEditor.SetRaw(text, "workbench.colorTheme", "\"Abyss\"");
        Assert.Equal("\"Abyss\"", JsoncEditor.GetRaw(t, "workbench.colorTheme"));
        System.Text.Json.JsonDocument.Parse(t); // continua JSON válido
    }

    [Fact]
    public void Removing_last_key_keeps_valid_json()
    {
        var t = "{\n  \"a\": 1,\n  \"b\": 2\n}";
        var r = JsoncEditor.Remove(t, "b");
        System.Text.Json.JsonDocument.Parse(r);
        Assert.Equal("1", JsoncEditor.GetRaw(r, "a"));
    }
}
