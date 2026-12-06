"""Gera os theme.json dos temas da v0.4 (uso interno ao criar a versão)."""
import json, os, sys
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "themes")

def theme(id, name, desc, tags, pal, mode, accent, sounds, office, vscode, widget_style, extra=()):
    bg, surface, primary, acc, text, muted = pal
    return {
        "schemaVersion": 1, "id": id, "name": name, "description": desc, "version": "1.0.0", "author": "Atmosphere",
        "tags": tags,
        "palette": {"background": bg, "surface": surface, "primary": primary, "accent": acc, "text": text, "textMuted": muted, "extra": list(extra)},
        "wallpaper": {"file": "wallpaper.jpg", "fit": "fill", "backgroundColor": bg},
        "windows": {"mode": mode, "accentColor": accent, "accentOnStartAndTaskbar": mode == "dark", "accentOnTitleBars": True, "transparency": True},
        "audio": {"ambience": [{"sound": s, "volume": v} for s, v in sounds]},
        "widgets": {"clock": True, "pomodoro": True, "tasks": True, "style": widget_style},
        "apps": {"office": {"theme": office}, "browsers": {"enabled": True}, "vscode": {"colorTheme": vscode}},
    }

THEMES = [
    theme("praia-entardecer", "Praia ao entardecer", "Sol se pondo no mar, céu lilás e laranja e o som das ondas. Para desacelerar no fim do dia.",
          ["descansar", "mar", "pôr do sol", "quente"], ("#1F2238", "#2A2D48", "#8A4F7D", "#FF9D5C", "#FBEDE2", "#C9B3B8"),
          "dark", "#E07A4A", [("sea", 0.6), ("wind", 0.12)], "darkGray", "Tomorrow Night Blue", "warm", ("#F08A5D", "#FFC78A")),
    theme("montanha-nevada", "Montanha nevada", "Picos cobertos de neve, pinheiros e flocos caindo devagar. Claro, frio e silencioso.",
          ["concentrar", "inverno", "neve", "claro"], ("#EEF3F7", "#FFFFFF", "#5E7690", "#3B6EA5", "#1E2B38", "#5A6B7C"),
          "light", "#3B6EA5", [("wind", 0.45), ("brown-noise", 0.12)], "white", "Quiet Light", "minimal", ("#CFE0EE", "#8FA6BD")),
    theme("fundo-do-mar", "Fundo do mar", "Raios de sol atravessando a água, corais coloridos e cardumes. Calmo e azul.",
          ["descansar", "oceano", "azul"], ("#06263A", "#0B3550", "#0D5C80", "#3FD0E0", "#E2F7FB", "#8FBFCC"),
          "dark", "#1F9FB8", [("stream", 0.35), ("brown-noise", 0.25)], "darkGray", "Abyss", "cool", ("#E0607E", "#F2A65A")),
    theme("cyberpunk-neon", "Cyberpunk neon", "Cidade de prédios infinitos, letreiros em rosa e ciano e chuva fina caindo à noite.",
          ["programar", "noite", "neon", "chuva"], ("#0A0614", "#160B26", "#5A1450", "#FF2E88", "#F5E9FF", "#B49AC9"),
          "dark", "#D6246E", [("rain", 0.4), ("ship", 0.18)], "black", "Red", "neon", ("#33E1FF", "#B84DFF")),
    theme("chuva-na-janela", "Chuva na janela", "Gotas escorrendo no vidro e as luzes da cidade desfocadas lá fora. Noite aconchegante para estudar.",
          ["estudar", "chuva", "cidade", "noite"], ("#0D1424", "#16203A", "#2A3A5C", "#FFB35C", "#ECEFF6", "#A3ACC0"),
          "dark", "#C98A3C", [("rain", 0.55), ("wind", 0.1)], "black", "Default Dark Modern", "warm", ("#6BC7FF", "#FF6B6B")),
    theme("estacao-espacial", "Estação espacial", "Em órbita: painéis solares, a curva azul da Terra e o zumbido calmo da nave.",
          ["programar", "espaço", "futurista"], ("#05070F", "#0D1220", "#1B2C5C", "#6FC3FF", "#E6EEFA", "#93A2B9"),
          "dark", "#3A7BD5", [("ship", 0.5), ("brown-noise", 0.2)], "black", "Abyss", "futuristic", ("#C9A64A", "#2F6E4A")),
    theme("templo-zen", "Templo zen", "Portal vermelho, sol nascente, galhos de cerejeira e areia rastelada. Paz e foco.",
          ["meditar", "concentrar", "japão", "claro"], ("#F3E6D3", "#FBF5EC", "#A8322B", "#C2463C", "#2E2420", "#7A6A5E"),
          "light", "#A8322B", [("stream", 0.3), ("wind", 0.2)], "white", "Solarized Light", "minimal", ("#F2A8B8", "#C9B8A6")),
    theme("fazenda-amanhecer", "Fazenda ao amanhecer", "O sol nascendo atrás das colinas, celeiro vermelho e plantação. Começo de dia leve.",
          ["manhã", "campo", "claro", "natureza"], ("#F7EFE0", "#FFFBF3", "#5E8A44", "#D9772E", "#2E2A20", "#6E6656"),
          "light", "#4F7F38", [("forest", 0.5), ("wind", 0.15)], "colorful", "Light+", "warm", ("#A83A2E", "#FFE0A8")),
]

if __name__ == "__main__":
    for t in THEMES:
        d = os.path.join(OUT, t["id"]); os.makedirs(d, exist_ok=True)
        with open(os.path.join(d, "theme.json"), "w", encoding="utf-8") as f:
            json.dump(t, f, ensure_ascii=False, indent=2); f.write("\n")
        print("ok", t["id"])
