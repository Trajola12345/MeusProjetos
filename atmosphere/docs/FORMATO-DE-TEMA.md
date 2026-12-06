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

  "audio": {
    "ambience": [
      { "sound": "rain", "volume": 0.5 },                  // som incluído: rain, rain-roof, storm, sea, stream,
                                                           // wind, forest, fire, ship, brown-noise, cafe, train, city, bubbles
      { "file": "sons/cafe.mp3", "label": "Café", "volume": 0.3 }  // ou arquivo do tema (.mp3 .wav .wma .m4a)
    ]
  },

  "apps": {
    "office":   { "theme": "black" },          // colorful | darkGray | black | white | system
    "browsers": { "enabled": true },           // gera o tema do Chrome/Edge a partir da paleta e do papel de parede
    "vscode":   { "colorTheme": "Kimbie Dark" } // nome exato de um tema instalado no VS Code
  },

  // Seções desconhecidas são preservadas (para versões futuras).
  "widgets": { "clock": true, "pomodoro": true }
}
```

Comentários `//` e vírgulas finais são aceitos.

## Animação (opcional, v0.6+)

```json
"animation": { "effect": "rain", "intensity": 0.6, "color": "#C8D6E8" }
```

`effect`: `rain`, `storm`, `snow`, `stars`, `fireflies`, `bubbles`, `petals`, `leaves`, `dust` ou `sparkles`.
`intensity` vai de 0.05 a 1 (quantidade de partículas). `color` é opcional. O som `lofi` (música lo-fi gerada) pode
ser usado em `audio.ambience` como os outros sons.

## Tradução (opcional, v0.5+)

Nome e descrição em inglês, usados quando o app está em inglês:

```json
"i18n": { "en": { "name": "Rainy window", "description": "Drops running down the glass..." } }
```

Sem essa seção, o tema aparece com o nome original em qualquer idioma.

## Validação

Um tema inválido não é carregado. O motivo aparece na tela **Ambientes** ("Alguns temas não foram
carregados") e no log. Regras: campos obrigatórios, cores `#RRGGBB`, `fit` e `mode` conhecidos,
imagem existente e **dentro** da pasta do tema.

## Compartilhar: arquivo `.atmosphere`

Um arquivo `.atmosphere` é simplesmente a pasta do tema compactada em zip (com `theme.json` na raiz ou dentro de
uma única pasta). No app: *Exportar / compartilhar* gera o arquivo; *Importar* (ou dois cliques no arquivo, com o
app instalado) valida e copia o tema para `%LOCALAPPDATA%\Atmosphere\Themes`. Também dá para criar o tema pelo
*Criar tema*, sem editar JSON.
