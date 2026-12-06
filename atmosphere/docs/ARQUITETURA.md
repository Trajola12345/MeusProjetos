# Atmosphere — Análise técnica e arquitetura

Documento da etapa 13 da especificação: viabilidade, limitações reais do Windows, arquitetura,
tecnologias, estrutura de pastas e plano de entregas. Atualizado ao fim de cada fase.

## 1. Viabilidade

O projeto é viável como **camada de personalização no nível do usuário**. A maior parte do que a
especificação pede tem um mecanismo oficial ou estável no Windows 11. O que não tem, fica fora ou
recebe uma alternativa, como mostra a tabela.

| Item | Viável? | Como | Fase |
|---|---|---|---|
| Papel de parede (por monitor) | Sim, API oficial | COM `IDesktopWallpaper` | 1 ✅ |
| Modo claro/escuro | Sim | Valores HKCU que o próprio app Configurações grava + `WM_SETTINGCHANGE` | 1 ✅ |
| Cor de destaque, cor em Iniciar/barra e títulos | Sim, sem API pública | Mesmos valores HKCU que Configurações grava (DWM / Explorer\Accent) | 1 ✅ |
| Transparência | Sim | HKCU `EnableTransparency` | 1 ✅ |
| Backup e restauração | Sim | Snapshot no SQLite + cópia dos arquivos de papel de parede | 1 ✅ |
| Bandeja, iniciar com o Windows | Sim | `NotifyIcon` + chave `Run` do usuário | 1 ✅ |
| Sons ambientes, música, mixer | Sim | Sons sintetizados em tempo real (C#) + NAudio para tocar e para arquivos do usuário | 2 ✅ |
| Silenciar durante chamadas | Parcial | Sessões de áudio de captura ativas (Core Audio) → abaixa o mixer | 2 ✅ |
| Widgets, relógio, Pomodoro, tarefas | Sim | Pomodoro + estatísticas na tela Foco; widget flutuante WPF | 2 ✅ |
| Sons do sistema (notificação etc.) | Sim | Esquema de sons em `HKCU\AppEvents\Schemes` (com backup) | 2 |
| Tela de bloqueio | Parcial | `UserProfilePersonalizationSettings` (WinRT). Bloqueado por política em contas corporativas | 4 |
| Office (Word etc.) | Parcial | Tema do Office (Colorido/Cinza escuro/Preto/Branco/Sistema) por `UI Theme` + cópia sincronizada da conta. Não há cores livres | 2 ✅ |
| Chrome / Edge | Parcial | Tema gerado no formato oficial `theme` (cores + imagem da nova aba), instalado uma vez pelo usuário; atualizado a cada troca | 2 ✅ |
| VS Code | Sim | `settings.json` do usuário (`workbench.colorTheme`), editor JSONC que preserva comentários | 2 ✅ |
| Discord / Spotify | Não oficialmente | Sem API de tema. Clientes modificados violam os termos de uso. **Não será feito** | — |
| Explorador de Arquivos | Parcial | Segue modo escuro e cor de destaque. Não há API para cores próprias | 1 (indireto) |
| Barra de tarefas | Parcial | Cor de destaque, transparência, alinhamento. Skins exigem ferramentas de terceiros (Windhawk etc.) que injetam código no Explorer: fora do escopo por segurança | — |
| Ícones do sistema | Parcial | Ícones de pastas via `desktop.ini` são possíveis, mas trocar ícones do sistema mexe em recursos protegidos: fora do escopo | — |
| Papel de parede animado | Sim, com custo | Janela de vídeo atrás dos ícones (técnica WorkerW). Não é API oficial; consome GPU | 4 |
| Troca por horário, perfis | Sim | Agendador interno do app (sem Agendador de Tarefas) | 3–4 |

## 2. Limitações reais do Windows 11

1. **Não existe API pública para cor de destaque e modo escuro.** O Atmosphere grava os mesmos
   valores que o app Configurações grava, somente em `HKEY_CURRENT_USER`, e avisa o sistema com
   `WM_SETTINGCHANGE`. Funciona há muitas versões, mas a Microsoft pode mudar isso. Por isso cada
   valor é salvo antes e pode ser restaurado exatamente.
2. **Atualização visual imediata não é garantida em tudo.** O modo claro/escuro e as barras de título
   mudam na hora. A cor em Iniciar/barra de tarefas às vezes só aparece por completo depois de sair e
   entrar de novo na conta (ou reiniciar o Explorer). O Atmosphere **não** reinicia o Explorer sozinho.
3. **"Cor em Iniciar e barra de tarefas" só funciona com o sistema em modo escuro.** É regra do Windows.
4. **Apresentação de slides e Windows Destaque** não podem ser restaurados por API. O Atmosphere
   detecta isso, restaura a última imagem e avisa para reativar em Configurações.
5. **Aplicativos de terceiros** só podem ser personalizados até onde eles oferecem mecanismos
   (configurações, temas, extensões). Nada será prometido além disso.
6. **Contas gerenciadas** (empresa/escola) podem bloquear personalização por política. As falhas
   aparecem por componente no status e no histórico.

## 3. Princípios de segurança (obrigatórios)

- Nunca pede administrador (`asInvoker` no manifesto). Nada em `HKLM`, nada em arquivos do Windows.
- Lista fechada de valores de registro que podem ser alterados (`AppearanceService.ManagedValues`).
- **Backup antes da primeira alteração**. Se o backup falhar, nada é alterado.
- O backup é do **Windows original**: trocar entre vários temas não sobrescreve o backup.
- O backup só é descartado depois de uma restauração **sem erros**. Se algo falhar, ele continua lá.
- Cada componente é aplicado de forma independente e registrado no histórico (SQLite).
- Confirmação antes de aplicar (pode ser desligada).
- Temas são validados. O arquivo de imagem precisa estar dentro da pasta do tema (bloqueia `../`).
- Nenhum dado sai do computador. Nenhuma telemetria.

## 4. Arquitetura

```
┌──────────────────────── Atmosphere.App (WPF, net8.0-windows) ────────────────────────┐
│  MainWindow + MainViewModel (MVVM)   TrayIcon (bandeja)   UiPalette (UI segue o tema) │
└───────────────┬───────────────────────────────────────────────┬──────────────────────┘
                │ usa                                           │ usa
┌───────────────▼──────────── Atmosphere.Core (net8.0, sem dependências) ──────────────┐
│ ThemeRepository (carrega/valida pacotes)   ThemeApplier (backup → aplica → registra) │
│ Models (ThemeManifest, snapshots, resultados)   Color (Rgb, AccentPalette)            │
│ Abstractions: IWallpaperService, IAppearanceService, IStateStore                      │
└───────────────▲───────────────────────────────────────────────▲──────────────────────┘
                │ implementa                                    │ implementa
┌───────────────┴──── Atmosphere.Windows ───────┐   ┌───────────┴──── Atmosphere.Data ────┐
│ WallpaperService (IDesktopWallpaper COM)      │   │ SqliteStateStore                     │
│ AppearanceService (HKCU + WM_SETTINGCHANGE)   │   │  settings · baseline · change_log    │
│ StartupService (Run), StaThread               │   │  migrações por PRAGMA user_version   │
└───────────────────────────────────────────────┘   └──────────────────────────────────────┘
```

- **Core** não conhece Windows nem SQLite: toda a lógica de segurança (backup único, restauração,
  falhas isoladas) é testada em Linux/CI com um Windows falso (`tests/Atmosphere.Tests/Fakes.cs`).
- Novas capacidades entram como novos serviços atrás de interfaces (ex.: `IAudioService`,
  `IAppIntegration` na Fase 3). O `theme.json` já reserva as seções `audio`, `widgets` e `apps`
  e o carregador as preserva, então temas de hoje continuam válidos amanhã.
- Chamadas COM do Shell rodam numa thread STA dedicada (`StaThread`), sem travar a interface.

## 5. Tecnologias escolhidas

| Tecnologia | Por quê |
|---|---|
| **C# / .NET 8 (LTS)** | Acesso direto a COM, registro e Win32. Suporte longo. Publica como um único .exe |
| **WPF** | Maduro, estável, ótimo para janelas sem borda e widgets transparentes (Fase 2). WinUI 3 exigiria Windows App SDK e empacotamento, mais atrito para instalar e para janelas na área de trabalho |
| **WinForms NotifyIcon** | Ícone de bandeja nativo sem dependência extra |
| **SQLite (Microsoft.Data.Sqlite)** | Configurações, backup e histórico num arquivo só, transacional |
| **JSON** | Formato dos pacotes de tema, legível e editável à mão |
| **xUnit** | Testes da lógica, rodam em qualquer sistema |
| **Python** | Só como ferramenta: `tools/generate_wallpapers.py` gera as imagens dos temas. O app não depende de Python |
| Fase 2: **NAudio** | Mixer com vários canais e volume individual, detecção de sessões de áudio |

## 6. Estrutura de pastas

```
Atmosphere/
├─ Atmosphere.sln
├─ Directory.Build.props          configurações comuns (.NET 8, nullable)
├─ README.md                      como compilar, rodar e testar
├─ docs/
│  ├─ ARQUITETURA.md              este documento
│  └─ FORMATO-DE-TEMA.md          especificação do theme.json
├─ src/
│  ├─ Atmosphere.Core/            modelos, temas, cores, orquestração (sem Windows)
│  ├─ Atmosphere.Data/            SQLite
│  ├─ Atmosphere.Windows/         integrações com o Windows (COM, registro)
│  └─ Atmosphere.App/             interface WPF, bandeja, inicialização
├─ themes/                        temas incluídos (copiados para Themes\ ao lado do .exe)
│  ├─ dark-academia/  nature-zen/  scifi-futurista/  cozy-cabana/
├─ tests/Atmosphere.Tests/        testes automatizados
└─ tools/generate_wallpapers.py   gerador dos papéis de parede

Dados do usuário: %LOCALAPPDATA%\Atmosphere\
├─ atmosphere.db                  configurações, backup do Windows original, histórico
├─ Backup\                        cópia do(s) papel(éis) de parede originais
├─ Themes\                        temas do usuário (sobrepõem os incluídos com mesmo id)
└─ Logs\atmosphere.log            erros técnicos
```

## 7. Entregas

| Fase | Entrega funcional | Status |
|---|---|---|
| **1 — Fundação** | App com interface, bandeja, 4 temas, aplicar/restaurar papel de parede, modo e cores, SQLite, histórico, iniciar com Windows | **Entregue (v0.1.0)** |
| **2 — Ambientação + integrações** | Sons e mixer, silenciar em chamadas, Office/Chrome/Edge/VS Code, Pomodoro, modo foco, estatísticas, widget | **Entregue (v0.2.0)** |
| ~~2 — Ambientação~~ | Motor de áudio (NAudio) com mixer por canal, sons e música por tema, mudo em chamadas, widgets de relógio/Pomodoro/tarefas, sons do sistema, áudio dos 4 temas | Próxima |
| 3 — Integrações | Office (tema da UI), Chrome/Edge (extensão de tema gerada), VS Code, perfis contextuais (Estudar, Programar, Descansar, Jogar) | |
| 4 — Expansão | Papel de parede animado, tela de bloqueio, importar/exportar `.atmosphere` (zip), troca por horário, plugins | |

## 8. Backup e restauração (v0.2)

O backup do "Windows original" agora inclui:

| Item | Como é guardado |
|---|---|
| Papel de parede | **Cópia do arquivo de imagem** de cada monitor em `%LOCALAPPDATA%\Atmosphere\Backup` + posição e cor de fundo. Na restauração usa o arquivo original se ainda for idêntico; senão, a cópia |
| Modo, cor de destaque, transparência | Cada valor de registro exatamente como estava (inclusive "não existia") |
| Office / VS Code / navegadores | Backup próprio de cada integração, feito antes da primeira alteração naquele app |
| Notificações (modo foco) | Valor original guardado no início do foco e devolvido na pausa, ao encerrar, ao sair do app ou na próxima abertura (se o app tiver sido fechado à força) |

Sons e Pomodoro não alteram o sistema.

## 9. Sons sintetizados

`Atmosphere.Core/Audio` gera cada som por síntese (ruído filtrado, eventos aleatórios, osciladores):
chuva = leito de ruído rosa + milhares de gotas com timbres diferentes; mar = ondas com envelope de
subida/quebra/escoamento em duas faixas estéreo; tempestade = chuva forte + vento + trovões com vários
"rolos"; lareira = chama grave + estalos em rajadas; etc. Vantagens: nenhum direito autoral, nenhum
arquivo grande, não repete, ~1–3% de CPU por som. `tools/SoundPreview` grava os sons em WAV para ouvir.
