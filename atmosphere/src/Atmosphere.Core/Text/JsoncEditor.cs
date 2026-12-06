using System.Text;

namespace Atmosphere.Core.Text;

/// <summary>
/// Edita chaves de primeiro nível em arquivos JSON com comentários (JSONC), como o settings.json do VS Code,
/// preservando comentários, formatação e todas as outras chaves do usuário.
/// </summary>
public static class JsoncEditor
{
    private sealed record Property(string Key, int Start, int ValueStart, int ValueEnd, int End);

    /// <summary>Texto JSON bruto do valor da chave (ex.: "\"Kimbie Dark\""), ou null se ausente.</summary>
    public static string? GetRaw(string text, string key)
    {
        var p = Scan(text).FirstOrDefault(p => p.Key == key);
        return p == null ? null : text[p.ValueStart..p.ValueEnd];
    }

    /// <summary>Define o valor bruto da chave; adiciona a chave no início do objeto se não existir.</summary>
    public static string SetRaw(string text, string key, string rawValue)
    {
        if (string.IsNullOrWhiteSpace(text)) text = "{\n}";
        var p = Scan(text).FirstOrDefault(p => p.Key == key);
        if (p != null) return text[..p.ValueStart] + rawValue + text[p.ValueEnd..];

        var open = FindRootOpen(text);
        var hasOthers = Scan(text).Count > 0;
        var insert = $"\n    {Quote(key)}: {rawValue}{(hasOthers ? "," : "")}";
        if (!hasOthers)
        {
            // Objeto vazio: insere e fecha a linha antes do "}".
            insert += "\n";
            var close = FindRootClose(text, open);
            var between = text[(open + 1)..close];
            if (string.IsNullOrWhiteSpace(between)) return text[..(open + 1)] + insert + text[close..];
        }
        return text[..(open + 1)] + insert + text[(open + 1)..];
    }

    /// <summary>Remove a chave (e a vírgula correspondente). Sem efeito se não existir.</summary>
    public static string Remove(string text, string key)
    {
        var props = Scan(text);
        var idx = props.FindIndex(p => p.Key == key);
        if (idx < 0) return text;
        var p = props[idx];
        int start = p.Start, end = p.End;
        // p.End já inclui a vírgula seguinte, se houver. Se for a última, remove a vírgula anterior.
        if (idx == props.Count - 1 && idx > 0)
        {
            var prev = props[idx - 1];
            var comma = text.LastIndexOf(',', p.Start - 1, p.Start - prev.ValueEnd);
            if (comma >= 0) start = comma;
        }
        // Remove também a quebra de linha/indentação antes da chave.
        while (start > 0 && (text[start - 1] == ' ' || text[start - 1] == '\t')) start--;
        if (start > 0 && text[start - 1] == '\n') start--;
        if (start > 0 && text[start - 1] == '\r') start--;
        return text[..start] + text[end..];
    }

    public static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append($"\\u{(int)c:x4}"); else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    private static int FindRootOpen(string t)
    {
        var i = 0;
        SkipTrivia(t, ref i);
        if (i >= t.Length || t[i] != '{') throw new FormatException("O arquivo não começa com um objeto JSON.");
        return i;
    }

    private static int FindRootClose(string t, int open)
    {
        var i = open;
        SkipValue(t, ref i);
        return i - 1;
    }

    private static List<Property> Scan(string t)
    {
        var list = new List<Property>();
        if (string.IsNullOrWhiteSpace(t)) return list;
        var i = FindRootOpen(t) + 1;
        while (true)
        {
            SkipTrivia(t, ref i);
            if (i >= t.Length) throw new FormatException("JSON incompleto.");
            if (t[i] == '}') return list;
            if (t[i] == ',') { i++; continue; }
            if (t[i] != '"') throw new FormatException($"Esperava uma chave na posição {i}.");
            var start = i;
            var key = ReadString(t, ref i);
            SkipTrivia(t, ref i);
            if (i >= t.Length || t[i] != ':') throw new FormatException($"Esperava ':' na posição {i}.");
            i++;
            SkipTrivia(t, ref i);
            var vs = i;
            SkipValue(t, ref i);
            var ve = i;
            var end = i;
            var j = i;
            SkipTrivia(t, ref j);
            if (j < t.Length && t[j] == ',') end = j + 1;
            list.Add(new Property(key, start, vs, ve, end));
        }
    }

    private static void SkipTrivia(string t, ref int i)
    {
        while (i < t.Length)
        {
            if (char.IsWhiteSpace(t[i])) { i++; continue; }
            if (t[i] == '/' && i + 1 < t.Length && t[i + 1] == '/') { while (i < t.Length && t[i] != '\n') i++; continue; }
            if (t[i] == '/' && i + 1 < t.Length && t[i + 1] == '*')
            {
                var e = t.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = e < 0 ? t.Length : e + 2;
                continue;
            }
            break;
        }
    }

    private static string ReadString(string t, ref int i)
    {
        var sb = new StringBuilder();
        i++; // aspas
        while (i < t.Length && t[i] != '"')
        {
            if (t[i] == '\\' && i + 1 < t.Length) { sb.Append(t[i + 1]); i += 2; continue; }
            sb.Append(t[i++]);
        }
        i++;
        return sb.ToString();
    }

    private static void SkipValue(string t, ref int i)
    {
        if (i >= t.Length) return;
        var c = t[i];
        if (c == '"') { ReadString(t, ref i); return; }
        if (c == '{' || c == '[')
        {
            var close = c == '{' ? '}' : ']';
            i++;
            while (true)
            {
                SkipTrivia(t, ref i);
                if (i >= t.Length) throw new FormatException("JSON incompleto.");
                if (t[i] == close) { i++; return; }
                if (t[i] == ',' || t[i] == ':') { i++; continue; }
                SkipValue(t, ref i);
            }
        }
        while (i < t.Length && !char.IsWhiteSpace(t[i]) && t[i] != ',' && t[i] != '}' && t[i] != ']' && t[i] != '/') i++;
    }
}
