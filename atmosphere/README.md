# Atmosphere

Camada de ambientação para o Windows 11. Você escolhe um ambiente e o Atmosphere aplica papel de
parede, modo claro/escuro, cor de destaque e transparência. Ele guarda o estado original e pode
desfazer tudo com um clique.

**Versão atual: 0.6.0 (papéis de parede animados, lo-fi, rádio e nova aba no navegador).** Arquitetura, limitações e próximas fases estão em
[docs/ARQUITETURA.md](docs/ARQUITETURA.md). O formato de tema está em
[docs/FORMATO-DE-TEMA.md](docs/FORMATO-DE-TEMA.md).

## Novidades da v0.6

- **Papéis de parede animados**: chuva, tempestade com relâmpagos, neve, estrelas (com estrelas cadentes), vaga-lumes,
  bolhas, pétalas, folhas, poeira dourada e brilhos, desenhados por cima da imagem do ambiente em 18 dos 20 ambientes.
  Pausa sozinho com jogos/vídeos em tela cheia, janela maximizada, tela bloqueada e (opcional) na bateria.
  Liga/desliga em *Configurações*; no editor de tema dá para escolher a animação.
- **Lo-fi para estudar**: música lo-fi composta pelo próprio app em tempo real (piano elétrico, baixo, bateria com
  swing e chiado de vinil). Sem gravações nem músicas de terceiros, então não tem problema de direitos autorais.
  Está em *Sons* e no ambiente *Lo-fi aconchegante*.
- **Rádio online**: em *Sons*, cole o endereço do stream da rádio (MP3/AAC, .pls ou .m3u). Guarda as recentes,
  reconecta sozinho e também abaixa quando o microfone está em uso.
- **Nova aba do Chrome/Edge que muda na hora**: uma segunda extensão (instalação única, guia em *Aplicativos*) mostra
  o ambiente, o relógio e a busca na nova aba, e troca junto com o ambiente sem reiniciar o navegador. As cores das
  abas e da barra continuam mudando só ao reiniciar: o Chrome e o Edge não deixam nenhum programa trocar o tema com o
  navegador aberto.

## Novidades da v0.5

- **Tarefas do dia ligadas ao Pomodoro** (tela *Foco*): escreva a tarefa e aperte Enter, ajuste quantos Pomodoros
  ela deve levar (−/+) e clique em *Trabalhar nesta tarefa*. Cada foco concluído conta para ela (ex.: 2/4 🍅) e ela
  aparece no cartão do Pomodoro e no widget.
- **Meta diária** de minutos de foco (padrão 100 min) com barra de progresso e sequência de dias batendo a meta.
- **17 conquistas** (medalhas): primeiro Pomodoro, 10/50/100 Pomodoros, 10 e 50 horas, 3/7/30 dias seguidos,
  maratona de 8 num dia, metas batidas, madrugador, coruja, tarefas concluídas e explorador de ambientes. Um aviso
  aparece quando você ganha uma.
- **App em inglês**: *Configurações → Idioma* (Automático, Português ou English). Automático segue o idioma do
  Windows. Os 20 ambientes, os sons e as mensagens também foram traduzidos. Reinicie o app para trocar.

## Novidades da v0.4

- **16 ambientes novos** (20 no total), cada um com papel de parede próprio, cores, sons e tema de Office/VS Code:
  Biblioteca antiga, Café parisiense, Chuva na janela, Praia ao entardecer, Tempestade na cabana, Floresta japonesa,
  Montanha nevada, Estação espacial, Cyberpunk neon, Lo-fi aconchegante, Templo zen, Fazenda ao amanhecer,
  Fundo do mar, Trem noturno, Minimalista monocromático e **Rosa encantado**.
- **4 sons novos**: Café movimentado, Trem nos trilhos, Cidade ao longe e Debaixo d'água.
- **Chrome/Edge**: guia passo a passo com botões "Copiar endereço" e "Copiar pasta" (o Chrome não deixa programas
  abrirem a página de extensões).
- **Atualizador mais tolerante**: lê a versão pelo nome do instalador e usa o SHA-256 que o GitHub mostra no anexo.

## Novidades da v0.3

- **Instalador** `Atmosphere-Setup-0.3.1.exe`: instala só para o seu usuário (sem administrador), cria atalho no
  menu Iniciar (e, se quiser, na área de trabalho) e aparece em *Configurações → Aplicativos instalados*.
  **Desinstalar devolve o Windows ao padrão original** antes de remover o app, e pergunta se quer apagar seus dados.
- **Atualização automática**: o app consulta uma vez por dia os releases públicos do projeto no GitHub. Quando houver
  versão nova, aparece um aviso com *Atualizar agora*. O instalador baixado só roda se o SHA-256 conferir com o
  publicado. Dá para desligar em Configurações.
- **Agenda**: troca de ambiente por horário e dia da semana (ex.: Nature Zen às 07:00, Cozy Cabana às 19:00).
  Ela só age quando chega um novo horário, então uma troca manual vale até a próxima regra. Pomodoro tem prioridade.
- **Atalhos globais** (funcionam com o app na bandeja): Ctrl+Alt+Page Down/Page Up próximo/anterior ambiente,
  Ctrl+Alt+S sons, Ctrl+Alt+ + / - volume, Ctrl+Alt+P Pomodoro, Ctrl+Alt+W widget, Ctrl+Alt+A abrir o app.
  Se outro programa já usa uma combinação, a tela *Agenda e atalhos* avisa.
- **Criar e editar temas no app**: escolha uma imagem e o app sugere as cores a partir dela; ajuste cores, modo,
  cor de destaque, sons e volumes, Office, VS Code e navegadores. Temas incluídos podem virar uma cópia sua.
- **Importar e exportar** temas como arquivo `.atmosphere` (para mandar aos colegas). Com o app instalado, basta
  dar dois cliques no arquivo.
- **Tela de boas-vindas** no primeiro uso, com a escolha do primeiro ambiente.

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

## Opção A: instalar (recomendado)

1. Feche a versão antiga, se estiver aberta (menu do ícone na bandeja → *Sair*).
2. Execute `Atmosphere-Setup-0.6.0.exe`. Como o instalador não tem assinatura digital, o SmartScreen pode avisar
   "O Windows protegeu o computador": clique em **Mais informações → Executar assim mesmo**.
3. Avance, marque se quer atalho na área de trabalho e conclua. O app abre no final.

Seus temas, configurações, estatísticas e o backup do Windows ficam em `%LOCALAPPDATA%\Atmosphere` e continuam
valendo depois de instalar, atualizar ou trocar da versão .zip para a instalada.

**Desinstalar:** *Configurações do Windows → Aplicativos → Aplicativos instalados → Atmosphere → Desinstalar*.
O desinstalador fecha o app, restaura papel de parede, cores, modo, Office e VS Code a partir do backup, desliga o
início automático e só então remove os arquivos.

## Opção B: rodar o executável sem instalar (.zip)

1. Copie a pasta `Atmosphere-win-x64` para onde quiser (ex.: `C:\Users\<você>\Apps\Atmosphere`).
2. Execute `Atmosphere.exe`. Não precisa instalar .NET nem ser administrador.
3. Na primeira execução o Windows SmartScreen pode avisar "aplicativo não reconhecido", porque o
   executável não tem assinatura digital. Clique em **Mais informações → Executar assim mesmo**.

A pasta `Themes` precisa ficar ao lado do `Atmosphere.exe`.

Na versão .zip, para remover: em Configurações do app, desligue "Iniciar com o Windows" e clique em
"Restaurar Windows original". Depois feche pelo menu da bandeja e apague a pasta do app e
`%LOCALAPPDATA%\Atmosphere`. A atualização automática funciona também aqui (ela instala a versão com instalador).

## Opção C: compilar a partir do código

Requisitos: Windows 10/11 e o [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
Visual Studio 2022 (carga ".NET desktop") ou VS Code com C# Dev Kit são opcionais.

```powershell
cd Atmosphere
dotnet build                       # compila tudo
dotnet test                        # 71 testes automatizados
dotnet run --project src/Atmosphere.App
```

Gerar o executável único (≈70 MB, inclui o .NET):

```powershell
dotnet publish src/Atmosphere.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish
```

Gerar o instalador (precisa do [NSIS 3](https://nsis.sourceforge.io)):

```powershell
makensis -DVERSION=0.6.0 -DSRCDIR=..\publish -DOUTFILE=Atmosphere-Setup-0.6.0.exe installer\atmosphere.nsi
```

Para a atualização automática encontrar uma versão nova, publique um release no GitHub com a tag
`atmosphere-vX.Y.Z` e anexe `Atmosphere-Setup-X.Y.Z.exe` (o número da tag e o do instalador devem ser iguais).
Versões até a 0.3.x também exigem a linha `SHA256: <hash do instalador>` nas notas do release; a partir da 0.4 o
app usa o SHA-256 que o próprio GitHub calcula para o anexo.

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

### Testes da v0.3

22. **Instalar.** Feche a versão .zip e rode o `Atmosphere-Setup-0.3.1.exe`. Confira o atalho no menu Iniciar,
    o app em *Aplicativos instalados* e que seus temas/backup continuam lá.
23. **Boas-vindas.** Em *Configurações → Ver a tela de boas-vindas de novo*, escolha um ambiente pela tela.
24. **Atalhos.** Com a janela fechada (só na bandeja), use Ctrl+Alt+Page Down duas vezes, Ctrl+Alt+S e Ctrl+Alt+P.
25. **Agenda.** Em *Agenda e atalhos*, crie uma regra para daqui a 2 minutos com outro ambiente e ligue a agenda.
    Ao chegar o horário o ambiente troca sozinho.
26. **Criar tema.** *Ambientes → Criar tema → Escolher imagem* (uma foto sua). As cores são sugeridas pela imagem.
    Ajuste o nome, uma cor e dois sons, salve e aplique.
27. **Exportar/importar.** Selecione seu tema → *Exportar / compartilhar*. Exclua o tema e dê dois cliques no arquivo
    `.atmosphere`: ele volta para a biblioteca.
28. **Atualização.** *Configurações → Procurar agora* deve dizer que você está na versão mais recente.
29. **Desinstalar.** Aplique um ambiente e desinstale pelo Windows: papel de parede e cores voltam ao original.

Se algo falhar, o motivo aparece no status e no Histórico. Erros técnicos ficam em
`%LOCALAPPDATA%\Atmosphere\Logs\atmosphere.log`.

## Observações conhecidas

- A cor em Iniciar e na barra de tarefas às vezes só aparece por completo depois de sair e entrar de
  novo na conta. É comportamento do Windows; o app não reinicia o Explorer sozinho.
- "Mostrar cor de destaque em Iniciar e na barra de tarefas" só funciona com o sistema em modo escuro
  (por isso *Nature Zen*, que é claro, não a usa).
- Se você usava **apresentação de slides** ou **Windows Destaque**, a restauração volta à última imagem
  e avisa para reativar o recurso em Configurações.

### Testes da v0.6

36. **Animado.** Aplique *Tempestade na cabana*, minimize as janelas: chuva e relâmpagos atrás dos ícones. Abra um
    vídeo em tela cheia e volte: a animação pausa e continua. Desligue em *Configurações → Papel de parede animado*.
37. **Lo-fi.** Em *Sons*, ligue *Lo-fi para estudar*.
38. **Rádio.** Em *Sons → Rádio online*, cole o link MP3 de uma rádio e aperte Enter.
39. **Nova aba.** Em *Aplicativos → Instalar no Chrome*, faça o passo 5 com a pasta da Nova aba. Abra uma nova aba,
    troque de ambiente no Atmosphere e veja a aba mudar em 2 segundos.

### Testes da v0.5

33. **Tarefas.** Em *Foco*, crie 2 tarefas, escolha uma com *Trabalhar nesta tarefa* e conclua um Pomodoro (dá para
    usar 1 minuto de foco para testar): a tarefa passa a mostrar 1/1 🍅. Marque a caixa para concluí-la.
34. **Meta e conquistas.** Ajuste a meta para 1 minuto e conclua um foco: a barra enche e aparece "Nova conquista!".
35. **Inglês.** Em *Configurações → Idioma*, escolha *English*, saia pelo ícone da bandeja e abra de novo: menus,
    ambientes, sons e mensagens aparecem em inglês. Volte para *Português* da mesma forma.

### Testes da v0.4

30. **Ambientes novos.** Em *Ambientes*, aplique *Rosa encantado*, *Trem noturno* e *Café parisiense*: papel de parede,
    cores e sons mudam juntos.
31. **Sons novos.** Em *Sons*, ligue *Café movimentado*, *Trem nos trilhos*, *Cidade ao longe* e *Debaixo d'água*.
32. **Chrome.** Em *Aplicativos → Instalar no Chrome*, siga o guia com os botões de copiar.
