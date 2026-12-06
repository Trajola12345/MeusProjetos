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
├─ Themes\                        temas do usuário (criados no editor ou importados)
├─ Inbox\                         pedidos de uma 2ª execução (abrir .atmosphere, fechar para atualizar)
└─ Logs\atmosphere.log            erros técnicos
```

## 7. Entregas

| Fase | Entrega funcional | Status |
|---|---|---|
| **1 — Fundação** | App com interface, bandeja, 4 temas, aplicar/restaurar papel de parede, modo e cores, SQLite, histórico, iniciar com Windows | **Entregue (v0.1.0)** |
| **2 — Ambientação + integrações** | Sons e mixer, silenciar em chamadas, Office/Chrome/Edge/VS Code, Pomodoro, modo foco, estatísticas, widget | **Entregue (v0.2.0)** |
| **3 — Distribuição + automação** | Instalador por usuário, atualização automática pelo GitHub, agenda por horário, atalhos globais, editor de temas, importar/exportar `.atmosphere`, boas-vindas | **Entregue (v0.3.0)** |
| 4 — Expansão | 16 temas novos (incluindo um bem rosa) com sons novos | Próxima (v0.4) |
| Depois | Papel de parede animado, tela de bloqueio, perfis contextuais, plugins | |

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

## 10. Instalação e atualização (v0.3)

- **Instalador (NSIS, `installer/atmosphere.nsi`)**: instala em `%LOCALAPPDATA%\Programs\Atmosphere`, sem administrador
  (`RequestExecutionLevel user`). Grava apenas em `HKCU`: entrada de desinstalação, associação de `.atmosphere`
  (`HKCU\Software\Classes`) e, se o início automático já estava ligado, atualiza o caminho na chave Run.
- **Desinstalação**: fecha o app (`Atmosphere.exe --quit`), roda `Atmosphere.exe --uninstall` (restaura o Windows a
  partir do backup, religa notificações, remove o início automático) e só então apaga os arquivos. Os dados do usuário
  só são apagados se a restauração deu certo e o usuário pedir.
- **Atualização**: `GET https://api.github.com/repos/Trajola12345/MeusProjetos/releases` (anônimo, sem dados do usuário),
  no máximo 1 vez a cada 20 h. Considera tags `atmosphere-vX.Y.Z` não-rascunho e não-prévia, com o anexo
  `Atmosphere-Setup-*.exe` e a linha `SHA256: …` nas notas. Só instala após o clique do usuário; baixa, confere o
  SHA-256 e executa `Setup.exe /S /UPDATE`, que fecha o app, atualiza e abre de novo.
- **Sem assinatura digital** (decisão de 6/12/2026): o SmartScreen avisa na primeira execução. A conferência por SHA-256
  garante que a atualização é exatamente o arquivo publicado no repositório.

## 11. Agenda e atalhos (v0.3)

- `ThemeScheduler` (Core, testado): a regra vigente é a última cujo horário já passou (olhando até 7 dias para trás);
  só dispara quando a regra vigente muda, então trocas manuais são respeitadas. Durante um Pomodoro que troca
  ambientes, a agenda espera.
- Atalhos via `RegisterHotKey` numa janela de mensagens invisível. Evitamos Ctrl+Alt+setas, que em muitos PCs com
  vídeo Intel giram a tela. Combinações recusadas pelo Windows aparecem como "em uso por outro programa".

## 12. Editor de temas e arquivos .atmosphere (v0.3)

- O editor grava em `%LOCALAPPDATA%\Atmosphere\Themes\<id>`, montando o tema numa pasta temporária, validando com
  as mesmas regras do carregamento e só então substituindo. Temas incluídos nunca são alterados: viram uma cópia.
- A paleta sugerida vem de um k-means (k=6) sobre a imagem reduzida a 64 px (`PaletteExtractor`).
- `.atmosphere` é a pasta do tema em zip. A importação limita tamanho (300 MB) e quantidade de itens, bloqueia caminhos
  que saiam da pasta (zip-slip) e valida o tema antes de copiar para a biblioteca.

## 13. Tarefas, metas, conquistas e idiomas (v0.5)

- **Tarefas**: tabela `tasks` (schema 3) e coluna `focus_sessions.task_id`. Cada foco concluído soma 1 Pomodoro à
  tarefa escolhida. A lista mostra as tarefas abertas e as concluídas hoje.
- **Conquistas**: `Core/Focus/Achievements.cs` calcula tudo a partir do histórico de sessões e tarefas (nada novo é
  gravado além da lista de medalhas já anunciadas, em `achievements.seen`). Meta diária em `goal.dailyMinutes`.
- **Idiomas**: `App/Services/Loc.cs`. A XAML usa chaves (`{l:T s0042}` → `Strings/pt.json`); o código usa o próprio
  texto em português como chave (`Loc.T("Abrir pasta")`, `Loc.F("{0} aplicado.", nome)`). `Strings/en.json` mapeia
  português → inglês; texto sem tradução aparece em português. Mensagens do Core são traduzidas na exibição.
  Temas trazem `i18n.en` no theme.json. Os testes de `LocalizationTests` falham se algum texto ficar sem tradução.
  A troca de idioma vale ao reiniciar o app.

## 14. Animados, lo-fi, rádio e nova aba (v0.6)

- **Papel de parede animado**: `Core/Animation/ParticleSystem.cs` simula os efeitos (testável, sem desenho);
  `App/Services/AnimatedWallpaper.cs` desenha em uma janela WPF colocada atrás dos ícones por
  `Windows/DesktopLayer.cs`. Não existe API pública para isso: usamos a mensagem 0x052C do Progman (mesma técnica do
  Wallpaper Engine e do Lively), com suporte ao layout do Windows 11 24H2. Nada é gravado no sistema; o papel de
  parede real continua sendo a imagem estática. Pausa via SHQueryUserNotificationState (API oficial), janela
  maximizada e bateria. Se a camada não for encontrada, fica só a imagem estática.
- **Lo-fi**: `Core/Audio/LofiSound.cs`, composição por regras (progressões de acordes de jazz, pentatônica, swing),
  ~4% de um núcleo.
- **Rádio**: `Windows/Audio/RadioPlayer.cs` com Media Foundation (NAudio.MediaFoundationReader); `Core/Radio/RadioUrl.cs`
  só aceita http/https e resolve .pls/.m3u. HLS (.m3u8) ainda não.
- **Nova aba**: `Windows/Integrations/BrowserNewTab.cs` gera uma extensão MV3 com `chrome_url_overrides.newtab`.
  A página lê `state.json` do disco a cada 2 s, então muda sem reiniciar. Testado: recarregar a extensão de tema por
  `chrome.management.setEnabled` NÃO relê o tema do disco, e a política BrowserThemeColor exigiria administrador
  (HKCU\Software\Policies é protegido) e deixaria o navegador como "gerenciado"; por isso as cores das abas seguem
  mudando ao reiniciar.
