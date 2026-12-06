using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media.Imaging;

namespace Atmosphere.Windows.Integrations;

/// <summary>
/// Extensão "Atmosphere — Nova aba" (opcional, instalada uma vez como a do tema).
/// O Chrome/Edge só relê um tema quando o navegador é reiniciado, e não existe API para trocar tema sem
/// reiniciar. A página de nova aba, porém, é uma página comum da extensão: ela lê o arquivo state.json do
/// disco a cada 2 segundos, então o papel de parede, as cores e o nome do ambiente mudam na hora,
/// inclusive em abas já abertas. Não pede nenhuma permissão além de "search" (busca no buscador padrão).
/// </summary>
public sealed class BrowserNewTab
{
    public const int AssetsVersion = 1;
    private readonly string _folder;

    public BrowserNewTab(string dataDirectory) => _folder = Path.Combine(dataDirectory, "BrowserNewTab");

    public string Folder => _folder;

    public sealed record State(string? Name, string Background, string Surface, string Text, string Muted, string Accent,
        string? ImagePath, string Language);

    /// <summary>Cria os arquivos fixos da extensão (só reescreve se a versão mudou).</summary>
    public void EnsureFiles(string language = "pt")
    {
        Directory.CreateDirectory(_folder);
        var marker = Path.Combine(_folder, ".assets");
        if (File.Exists(marker) && File.ReadAllText(marker) == AssetsVersion.ToString() && File.Exists(Path.Combine(_folder, "manifest.json")))
            return;
        var manifest = new JsonObject
        {
            ["manifest_version"] = 3,
            ["name"] = language == "en" ? "Atmosphere — New tab" : "Atmosphere — Nova aba",
            ["version"] = $"1.0.{AssetsVersion}",
            ["description"] = language == "en"
                ? "Shows the active Atmosphere theme on the new tab and updates it instantly when you switch themes."
                : "Mostra o ambiente ativo do Atmosphere na nova aba e muda na hora quando você troca de ambiente.",
            ["chrome_url_overrides"] = new JsonObject { ["newtab"] = "newtab.html" },
            ["permissions"] = new JsonArray("search"),
        };
        File.WriteAllText(Path.Combine(_folder, "manifest.json"), manifest.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(_folder, "newtab.html"), Html);
        File.WriteAllText(Path.Combine(_folder, "newtab.css"), Css);
        File.WriteAllText(Path.Combine(_folder, "newtab.js"), Js);
        if (!File.Exists(Path.Combine(_folder, "state.json"))) WriteState(new State(null, "#1E1F22", "#2B2D31", "#EDEDED", "#A0A4AB", "#7C9CBF", null, language));
        File.WriteAllText(marker, AssetsVersion.ToString());
    }

    /// <summary>Atualiza o ambiente mostrado (as abas abertas mudam em até 2 segundos).</summary>
    public void WriteState(State s)
    {
        Directory.CreateDirectory(_folder);
        var stamp = DateTime.UtcNow.Ticks.ToString();
        string? image = null;
        if (s.ImagePath != null && File.Exists(s.ImagePath))
        {
            image = $"bg-{stamp}.jpg"; // nome novo a cada troca: o navegador nunca mostra a imagem antiga do cache
            SaveJpeg(s.ImagePath, Path.Combine(_folder, image), 2560);
        }
        foreach (var old in Directory.EnumerateFiles(_folder, "bg-*.jpg"))
            if (Path.GetFileName(old) != image) TryDelete(old);

        var en = s.Language == "en";
        var json = new JsonObject
        {
            ["stamp"] = stamp,
            ["name"] = s.Name ?? "",
            ["image"] = image,
            ["background"] = s.Background,
            ["surface"] = s.Surface,
            ["text"] = s.Text,
            ["muted"] = s.Muted,
            ["accent"] = s.Accent,
            ["lang"] = en ? "en-US" : "pt-BR",
            ["title"] = en ? "New tab" : "Nova aba",
            ["search"] = en ? "Search the web" : "Pesquisar na web",
        };
        var tmp = Path.Combine(_folder, "state.json.tmp");
        File.WriteAllText(tmp, json.ToJsonString());
        File.Move(tmp, Path.Combine(_folder, "state.json"), overwrite: true); // troca atômica: a página nunca lê meio arquivo
    }

    private static void TryDelete(string path) { try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    private static void SaveJpeg(string source, string target, int maxWidth)
    {
        var img = new BitmapImage();
        img.BeginInit();
        img.UriSource = new Uri(source);
        img.DecodePixelWidth = maxWidth;
        img.CacheOption = BitmapCacheOption.OnLoad;
        img.EndInit();
        var enc = new JpegBitmapEncoder { QualityLevel = 90 };
        enc.Frames.Add(BitmapFrame.Create(img));
        using var fs = File.Create(target);
        enc.Save(fs);
    }

    public const string Html = """
<!doctype html>
<html lang="pt-BR">
<head>
<meta charset="utf-8">
<title>Nova aba</title>
<link rel="stylesheet" href="newtab.css">
</head>
<body>
<div id="shade"></div>
<main>
  <div id="clock"></div>
  <div id="date"></div>
  <form id="f" autocomplete="off"><input id="q" type="search" autofocus></form>
</main>
<footer id="theme"></footer>
<script src="newtab.js"></script>
</body>
</html>
""";

    public const string Css = """
:root { --bg:#1E1F22; --surface:#2B2D31; --text:#EDEDED; --muted:#A0A4AB; --accent:#7C9CBF; }
html, body { height:100%; margin:0; }
body { background:var(--bg) center/cover no-repeat; color:var(--text); font-family:"Segoe UI Variable Display","Segoe UI",system-ui,sans-serif;
       transition:background-color .6s; overflow:hidden; }
#shade { position:fixed; inset:0; background:radial-gradient(ellipse at center, transparent 30%, rgba(0,0,0,.35)); pointer-events:none; }
main { position:relative; height:100%; display:flex; flex-direction:column; align-items:center; justify-content:center; gap:6px; }
#clock { font-size:min(16vw,120px); font-weight:300; letter-spacing:-2px; text-shadow:0 2px 24px rgba(0,0,0,.45); }
#date { font-size:19px; color:var(--text); padding:4px 16px; border-radius:16px; background:rgba(0,0,0,.28); backdrop-filter:blur(8px); margin-bottom:28px; }
#date::first-letter { text-transform:uppercase; }
#q { width:min(560px,80vw); padding:14px 22px; border-radius:28px; border:1px solid color-mix(in srgb, var(--accent) 45%, transparent);
     background:color-mix(in srgb, var(--surface) 82%, transparent); color:var(--text); font-size:17px; outline:none;
     backdrop-filter:blur(12px); box-shadow:0 8px 30px rgba(0,0,0,.25); }
#q::placeholder { color:var(--muted); }
#q:focus { border-color:var(--accent); }
footer { position:fixed; left:20px; bottom:16px; font-size:13px; color:var(--text); opacity:.85; text-shadow:0 1px 8px rgba(0,0,0,.6); }
""";

    public const string Js = """
const $ = id => document.getElementById(id);
let stamp = null, lang = 'pt-BR';
async function load() {
  try {
    const r = await fetch('state.json?t=' + Date.now(), { cache: 'no-store' });
    const s = await r.json();
    if (s.stamp === stamp) return;
    stamp = s.stamp; lang = s.lang || lang;
    const root = document.documentElement.style;
    for (const k of ['background', 'surface', 'text', 'muted', 'accent']) if (s[k]) root.setProperty(k === 'background' ? '--bg' : '--' + k, s[k]);
    document.body.style.backgroundImage = s.image ? 'url("' + s.image + '")' : 'none';
    $('theme').textContent = s.name ? 'Atmosphere · ' + s.name : '';
    $('q').placeholder = s.search || '';
    document.title = s.title || document.title;
    document.documentElement.lang = lang;
    tick();
  } catch (e) { /* arquivo sendo trocado: tenta de novo em 2 s */ }
}
function tick() {
  const d = new Date();
  $('clock').textContent = d.toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit' });
  $('date').textContent = d.toLocaleDateString(lang, { weekday: 'long', day: 'numeric', month: 'long' });
}
$('f').addEventListener('submit', e => {
  e.preventDefault();
  const text = $('q').value.trim();
  if (text) chrome.search.query({ text, disposition: 'CURRENT_TAB' });
});
load(); tick();
setInterval(load, 2000);
setInterval(tick, 1000);
""";
}
