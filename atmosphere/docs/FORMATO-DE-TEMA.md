# Formato de pacote de tema (schemaVersion 1)

Um tema é uma **pasta** com um arquivo `theme.json` e seus arquivos (imagens, sons…).
Para criar um tema seu, copie uma pasta de `themes\` para `%LOCALAPPDATA%\Atmosphere\Themes\`,
mude o `id` e edite. Clique em **Recarregar** no app. Nenhum código precisa ser alterado.

Se o seu tema tiver o mesmo `id` de um tema incluído, o seu é usado no lugar dele.

```jsonc
{
  "schemaVersion": 1,                 // obrigatório
  "id": "meu-tema",                   // obrigatório: minúsculas, números e hífen (2–64)
  "name": "Meu Tema",                 // obrigatório
  "description": "Texto curto",
  "version": "1.0.0",
  "author": "Você",
  "tags": ["estudo"],

  "palette": {                        // usada pela interface do Atmosphere (e pelos widgets na Fase 2)
    "background": "#17110C",
    "surface": "#241A13",
    "primary": "#5C3A24",
    "accent": "#C9A45C",
    "text": "#EFE6D6",
    "textMuted": "#B3A389",
    "extra": ["#2F4A3A"]
  },

  "wallpaper": {
    "file": "wallpaper.jpg",          // relativo à pasta do tema (.jpg .jpeg .png .bmp)
    "fit": "fill",                    // fill | fit | stretch | center | tile | span
    "backgroundColor": "#17110C"      // cor atrás da imagem (opcional)
  },

  "windows": {
    "mode": "dark",                   // dark | light | keep
    "accentColor": "#9C7A3C",         // cor de destaque do Windows (opcional)
    "accentOnStartAndTaskbar": true,  // opcional; só funciona com o sistema em modo escuro
    "accentOnTitleBars": true,        // opcional
    "transparency": true              // opcional
  },

  // Seções reservadas para as próximas fases. Já podem existir: são preservadas e ignoradas na Fase 1.
  "audio":   { "ambience": [ { "id": "chuva", "label": "Chuva", "file": "sounds/chuva.ogg", "volume": 0.5 } ] },
  "widgets": { "clock": true, "pomodoro": true },
  "apps":    { "office": { "theme": "black" }, "browsers": { "colorScheme": "dark" } }
}
```

Comentários `//` e vírgulas finais são aceitos.

## Validação

Um tema inválido não é carregado. O motivo aparece na tela **Ambientes** ("Alguns temas não foram
carregados") e no log. Regras: campos obrigatórios, cores `#RRGGBB`, `fit` e `mode` conhecidos,
imagem existente e **dentro** da pasta do tema.
