using System.Globalization;
using System.Text.Json;
using System.Windows.Markup;

namespace Atmosphere.App.Services;

/// <summary>
/// Idiomas da interface: português (original) e inglês.
/// - XAML usa chaves: Text="{l:T s0042}" (o texto em português fica em Strings/pt.json).
/// - Código usa o próprio texto em português como chave: Loc.T("Abrir pasta"), Loc.F("{0} aplicado.", nome).
/// Texto sem tradução aparece em português (nunca fica em branco).
/// </summary>
public static class Loc
{
    private static Dictionary<string, string> _keys = new();     // chave -> texto em português
    private static Dictionary<string, string> _en = new();       // português -> inglês

    public static bool English { get; private set; }

    /// <param name="language">"pt", "en" ou "auto" (idioma do Windows).</param>
    public static void Init(string? language)
    {
        _keys = Load("pt.json");
        _en = Load("en.json");
        English = language switch
        {
            "en" => true,
            "pt" => false,
            _ => !CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("pt", StringComparison.OrdinalIgnoreCase),
        };
    }

    private static Dictionary<string, string> Load(string name)
    {
        try
        {
            var info = System.Windows.Application.GetResourceStream(new Uri($"pack://application:,,,/Strings/{name}"));
            if (info == null) return new();
            using var s = info.Stream;
            return JsonSerializer.Deserialize<Dictionary<string, string>>(s) ?? new();
        }
        catch (Exception ex) { Log.Write("Idiomas: " + name, ex); return new(); }
    }

    public static string T(string pt) => English && _en.TryGetValue(pt, out var en) && en.Length > 0 ? en : pt;

    public static string F(string ptFormat, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(ptFormat), args);

    public static string Key(string key) => _keys.TryGetValue(key, out var pt) ? T(pt) : key;

    /// <summary>Nome/descrição traduzidos do tema: theme.json pode ter "i18n": { "en": { "name": "...", "description": "..." } }.</summary>
    public static string ThemeText(Atmosphere.Core.Models.ThemeManifest m, string field, string fallback)
    {
        if (!English || m.Extensions == null || !m.Extensions.TryGetValue("i18n", out var i18n)) return fallback;
        try
        {
            if (i18n.ValueKind == JsonValueKind.Object && i18n.TryGetProperty("en", out var en) && en.ValueKind == JsonValueKind.Object
                && en.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } text)
                return text;
        }
        catch (InvalidOperationException) { }
        return fallback;
    }

    public static CultureInfo Culture => English ? new CultureInfo("en-US") : new CultureInfo("pt-BR");
}

/// <summary>{l:T s0001} na XAML.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) => Key = key;
    [ConstructorArgument("key")] public string Key { get; set; } = "";
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.Key(Key);
}
