# Atmosphere

Camada de ambientação para o Windows 11. Você escolhe um ambiente e o Atmosphere aplica papel de
parede, modo claro/escuro, cor de destaque e transparência. Ele guarda o estado original e pode
desfazer tudo com um clique.

**Versão atual: 0.2.0 (sons, aplicativos, foco).** Arquitetura, limitações e próximas fases estão em
[docs/ARQUITETURA.md](docs/ARQUITETURA.md). O formato de tema está em
[docs/FORMATO-DE-TEMA.md](docs/FORMATO-DE-TEMA.md).

## Novidades da v0.2

- **Sons ambientes** gerados em tempo real (sem arquivos, sem internet, nunca repetem): Chuva, Chuva no telhado,
  Tempestade (com trovões), Mar, Riacho, Vento, Floresta, Lareira, Nave espacial e Ruído marrom.
- **Mixer**: ligue vários sons ao mesmo tempo, com volume separado e volume geral. Adicione seus próprios MP3/WAV.
  Cada ambiente liga seus sons automaticamente (opcional).
- **Silenciar em chamadas**: os sons abaixam sozinhos quando algum app usa o microfone (Teams, Zoom, Meet, Discord).
- **Aplicativos**: o ambiente também muda o tema do **Office** (Word, Excel, PowerPoint, Outlook), do **VS Code**
  e gera um tema para **Chrome e Edge** (cores + papel de parede na nova aba; instalação única pela tela Aplicativos).
- **Pomodoro** com fases de foco/pausa, sino, troca automática de ambiente entre foco e pausa e opção de pausar os sons.
- **Modo foco**: desliga os pop-ups de notificação do Windows durante o foco e religa depois.
- **Estatísticas**: minutos de foco hoje, na semana, dias seguidos e gráfico dos últimos 7 dias.
- **Widget flutuante** com relógio, Pomodoro, sons e ambiente ativo.
- **Backup do seu PC** em Configurações: mostra o que está guardado (cópia da imagem do papel de parede original,
  modo, cor de destaque, aplicativos) e o botão **Voltar ao padrão do meu PC**.

## O que já existia (v0.1)

- Interface com prévia grande do ambiente, galeria de temas, relógio, ambiente ativo e status de cada personalização.
- A interface muda de cores junto com o tema selecionado, com transição suave.
- 4 temas completos: **Dark Academia**, **Nature Zen**, **Sci-Fi Futurista** e **Cozy Cabana**.
- O tema aplica papel de parede (todos os monitores), modo claro/escuro, cor de destaque, cor em Iniciar/barra/títulos e transparência.
- **Backup automático** do Windows original antes da primeira mudança. **Restaurar Windows original** devolve tudo.
- Histórico de todas as alterações (SQLite).
- Ícone na bandeja: trocar de ambiente, restaurar e sair. Fechar a janela mantém o app rodando.
- Opções: confirmação antes de aplicar, iniciar com o Windows (minimizado), fechar para a bandeja.
- Temas próprios em `%LOCALAPPDATA%\Atmosphere\Themes` sem mexer no código.

## Opção A: rodar o executável pronto

1. Copie a pasta `Atmosphere-win-x64` para onde quiser (ex.: `C:\Users\<você>\Apps\Atmosphere`).
2. Execute `Atmosphere.exe`. Não precisa instalar .NET nem ser administrador.
3. Na primeira execução o Windows SmartScreen pode avisar "aplicativo não reconhecido", porque o
   executável não tem assinatura digital. Clique em **Mais informações → Executar assim mesmo**.

A pasta `Themes` precisa ficar ao lado do `Atmosphere.exe`.

**Desinstalar:** em Configurações do app, desligue "Iniciar com o Windows" e clique em
"Restaurar Windows original". Depois feche pelo menu da bandeja e apague a pasta do app e
`%LOCALAPPDATA%\Atmosphere`.

## Opção B: compilar a partir do código

Requisitos: Windows 10/11 e o [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
Visual Studio 2022 (carga ".NET desktop") ou VS Code com C# Dev Kit são opcionais.

```powershell
cd Atmosphere
dotnet build                       # compila tudo
dotnet test                        # 48 testes automatizados
dotnet run --project src/Atmosphere.App
```

Gerar o executável único (≈70 MB, inclui o .NET):

```powershell
dotnet publish src/Atmosphere.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish
```

## Roteiro de teste manual (Fase 1)

Faça antes um print de **Configurações → Personalização → Cores** e da área de trabalho, para comparar.

1. **Abrir.** Execute o app. A janela abre com o tema selecionado em destaque e o relógio na lateral.
   O status mostra "Original" nos três itens.
2. **Prévia.** Clique nos 4 cartões. A prévia e as cores da própria janela mudam, mas o Windows **não** muda.
3. **Aplicar.** Selecione *Dark Academia → Aplicar ambiente → Sim*. Confira:
   - papel de parede da biblioteca em todos os monitores;
   - Windows em modo escuro;
   - cor de destaque dourada em Configurações → Personalização → Cores;
   - status com ✓ em Papel de parede, Modo claro/escuro e Cor de destaque, e a data do backup.
4. **Trocar.** Aplique *Nature Zen*. O Windows fica em modo claro, verde-acinzentado.
5. **Restaurar.** Clique em *Restaurar Windows original*. Papel de parede, modo e cores voltam a ser
   como estavam no passo 0 (compare com o print).
6. **Bandeja.** Feche a janela no X. O app continua no ícone da bandeja (perto do relógio). Use o menu
   para aplicar um tema e para restaurar.
7. **Persistência.** Aplique um tema, saia pelo menu da bandeja e abra de novo. O tema aparece como
   ativo e "Restaurar" continua disponível.
8. **Histórico.** A aba *Histórico* lista cada alteração com data, componente e resultado.
9. **Início automático.** Ligue *Iniciar com o Windows*, saia da conta e entre de novo. O app aparece
   só na bandeja.
10. **Tema próprio.** *Abrir pasta dos meus temas*, copie `dark-academia` para lá, troque `id` para
    `minha-biblioteca`, `name` e `accentColor`, e clique em *Recarregar*.
11. **Tema inválido.** Coloque uma vírgula a mais fora do lugar ou um `accentColor` como `"azul"`.
    O app avisa qual tema e o motivo, e os outros continuam funcionando.

### Testes da v0.2

12. **Sons.** Na tela *Sons*, ligue *Mar* e *Tempestade*, mexa nos volumes, pause e toque de novo.
13. **Ambiente com sons.** Aplique *Cozy Cabana*: devem tocar chuva no telhado, lareira e vento.
14. **Chamada.** Com sons tocando, entre numa chamada (ou abra o Gravador de Voz). Os sons abaixam e voltam ao sair.
15. **Office.** Aplique *Dark Academia* e reabra o Word: tema Preto. *Nature Zen*: Branco.
16. **VS Code.** Com o VS Code aberto, aplique *Sci-Fi*: o tema muda na hora para "Abyss".
17. **Chrome/Edge.** Em *Aplicativos → Instalar no Chrome*, siga os passos, reinicie o navegador e veja as cores e a nova aba.
18. **Pomodoro.** Em *Foco*, defina 1 minuto de foco e 1 de pausa, escolha ambientes diferentes para foco e pausa e comece.
    Ao fim do minuto: sino, troca de ambiente, e o minuto aparece nas estatísticas.
19. **Modo foco.** Durante o foco, notificações não aparecem; na pausa voltam.
20. **Widget.** Em *Configurações*, ligue o widget, arraste para um canto, feche e abra o app: ele volta no mesmo lugar.
21. **Voltar ao padrão.** Em *Configurações → Backup do seu PC*, confira a miniatura do seu papel de parede original e
    clique em *Voltar ao padrão do meu PC*: Windows, Office e VS Code voltam a ser como eram.

Se algo falhar, o motivo aparece no status e no Histórico. Erros técnicos ficam em
`%LOCALAPPDATA%\Atmosphere\Logs\atmosphere.log`.

## Observações conhecidas

- A cor em Iniciar e na barra de tarefas às vezes só aparece por completo depois de sair e entrar de
  novo na conta. É comportamento do Windows; o app não reinicia o Explorer sozinho.
- "Mostrar cor de destaque em Iniciar e na barra de tarefas" só funciona com o sistema em modo escuro
  (por isso *Nature Zen*, que é claro, não a usa).
- Se você usava **apresentação de slides** ou **Windows Destaque**, a restauração volta à última imagem
  e avisa para reativar o recurso em Configurações.
