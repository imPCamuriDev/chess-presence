# Chess Presence

Abra o Chess.com pelo navegador do computador, mostre a atividade no Discord e revise partidas concluídas com o Stockfish 19 Lite. Projeto independente, sem vínculo oficial com o Chess.com ou o Discord.

| Recurso | Windows x64 | Linux x64 |
| --- | --- | --- |
| Discord Rich Presence com tempo de sessão | Sim | Sim |
| Perfil do navegador padrão | Brave, Chrome ou Edge | Brave, Chrome, Chromium ou Edge, com alternativa via xdg-open |
| Revisão local por PGN ou histórico público | Sim | Sim |
| Identificação automática da conta e revisão ao terminar | Sim, na janela dedicada | Via AT-SPI, quando o navegador expõe os links |
| Encerramento do RPC ao fechar a janela | Sim | Em X11 com xdotool, se detectar a janela |

## 1. Obtenha o Application ID obrigatório

1. Acesse o [Discord Developer Portal](https://discord.com/developers/applications) e entre na sua conta.
2. Selecione um aplicativo ou clique em **New Application**, escolha o nome da atividade e confirme a criação.
3. Em **General Information**, copie **Application ID**. Você não precisa criar um bot.
4. Na raiz do projeto, faça uma cópia de `.env.example` chamada `.env` e preencha a linha abaixo. Substitua o texto pelo número copiado, sem aspas ou espaços entre os dígitos.

```dotenv
DISCORD_APPLICATION_ID=SEU_ID_NUMERICO
```

O build valida o formato de 17 a 20 dígitos e o limite de um inteiro de 64 bits sem sinal. Se o arquivo estiver ausente, vazio ou com ID inválido, a compilação para e o console mostra como corrigir. A validação é local. A aceitação do número pelo Discord só pode ser confirmada ao conectar.

**Use somente o ID público.** Nunca coloque um token, senha ou Client Secret nesse arquivo. O Git ignora o `.env`. O executável incorpora o ID e quem receber uma cópia poderá vê-lo. Para alterar o ID, edite o `.env` e compile novamente. Quem só executa o aplicativo não precisa do `.env`.

## 2. Compile para sua plataforma

Instale o [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) e o [Node.js](https://nodejs.org/) com npm. Os scripts instalam as dependências do arquivo de lock e geram a versão Release. Execute na raiz do projeto. Mantenha a pasta `Review` junto ao executável.

### Windows

No PowerShell, se ainda não criou o arquivo de configuração, execute `Copy-Item .env.example .env` e edite o arquivo conforme a etapa 1. Os comandos abaixo compilam e abrem o app.

```powershell
.\build.ps1
.\dist\windows\Chess.com.exe
```

Para executar em outra máquina, copie a pasta `dist/windows`. Ela requer o .NET Desktop Runtime 10 x64 e o WebView2 Runtime para a revisão. A janela usa o perfil escolhido pelo navegador. Faça login diretamente no Chess.com. O programa não transfere cookies.

No menu do cavalo, próximo ao relógio, você pode conferir o estado do RPC e abrir a análise. Ao minimizar a janela, a atividade continua. Ao fechar, o RPC termina.

### Linux

Se ainda não criou o arquivo de configuração, execute `cp .env.example .env` e edite a cópia conforme a etapa 1. Os comandos abaixo compilam e abrem o app.

```bash
./build.sh
./dist/linux/ChessPresence
```

Use uma sessão gráfica com Bash, xdg-utils e navegador instalado. Para executar em outro computador, copie a pasta `dist/linux` e instale o ASP.NET Core Runtime 10 x64. Use `chmod +x build.sh` se o download não preservar a permissão de execução.

Em X11, instale `xdotool` para detectar o fechamento da janela. No Wayland ou se a janela não for identificada, use **Ctrl+C** no terminal ao terminar para encerrar a presença. Se o navegador não oferecer o modo aplicativo compatível, o sistema abre uma aba comum.

Para revisar partidas, execute `./dist/linux/ChessPresence --review` em outro terminal. A revisão abre pelo navegador em um endereço local temporário (127.0.0.1). Mantenha o terminal aberto até terminar e encerre com **Ctrl+C**. Use **Buscar** ou importe o PGN. O comando `./dist/linux/ChessPresence --check` testa os arquivos da revisão sem abrir o navegador ou conectar ao Discord.

### Revisão automática no Linux

A identificação vem ativada. No Ubuntu ou Debian, instale as dependências no computador que vai executar o aplicativo.

```bash
sudo apt install python3-gi gir1.2-atspi-2.0 at-spi2-core libatk-adaptor xdg-utils
./dist/linux/ChessPresence
```

Mantenha o arquivo `watch.py` e a pasta `Review` junto ao executável. Use o navegador padrão em modo aplicativo (Chrome, Chromium, Brave ou Edge). Entre no Chess.com pelo navegador e jogue na janela aberta pelo lançador. Deixe a tela de resultado aberta por alguns segundos. A revisão abre em outra janela assim que o arquivo mensal público confirmar a partida. Mantenha o terminal aberto para usar a revisão.

O monitor usa o Python do sistema e a acessibilidade do desktop para localizar uma nova janela do Chess.com. Ele identifica o usuário pelo link do avatar. Se faltar o endereço da página, aceita apenas um número de partida inequívoco nos links de revisão. A análise requer uma partida recente e concluída da conta identificada. Não lê cookies nem campos de senha.

A leitura por AT-SPI independe do xdotool. O navegador precisa expor a árvore de acessibilidade na sessão gráfica. Se o perfil ou a partida não aparecerem, tente fechar o navegador e abrir o lançador novamente. Navegadores isolados ou abas em uma janela já existente podem impedir a detecção. Com `--no-auto`, só o jogo e o RPC são iniciados. A opção `--review` continua disponível para importação manual.

## Discord

Abra o Discord para desktop e habilite o [compartilhamento de atividades](https://support.discord.com/hc/pt-br/articles/7931156448919). No Linux, o cliente deve expor o socket IPC ao processo do aplicativo. Uma instalação isolada pode impedir a conexão.

## Modo integrado opcional no Windows

Execute `.\dist\windows\Chess.com.exe --embedded` para usar um perfil separado do WebView2 em `%LOCALAPPDATA%\ChessPresence\Browser`. Esse modo limita a navegação ao Chess.com e pode bloquear login por provedores externos. Use a revisão manual.


## Revisão automática no Windows

Abra o jogo por **dist/windows/Chess.com.exe** com Brave, Chrome ou Edge. O menu do cavalo tem a opção **Analisar automaticamente após jogar**, ativada por padrão. O modo integrado opcional continua com a revisão manual.

A cada 2,5 segundos, o monitor consulta pela acessibilidade do Windows o endereço da partida e os links da janela dedicada. Ele identifica o perfil pelo link do avatar e o fim do jogo pelo link de revisão correspondente. Se a partida mudar ou a janela fechar, o monitor também verifica a última partida observada. Não lê cookies, senhas ou dados de outras janelas.

A consulta ao arquivo mensal público do Chess.com usa o nome de usuário. A análise abre em outra janela quando o arquivo confirma o mesmo número da partida, a participação da conta, a modalidade padrão, o horário recente e o resultado final. O PGN é passado localmente ao Stockfish e o tabuleiro fica orientado para a cor do usuário. O último nome aparece salvo na revisão.

Se o arquivo demorar, o monitor tenta novamente por cerca de cinco minutos, inclusive após fechar o jogo. Se o navegador ocultar os links, o perfil for ambíguo ou o arquivo continuar indisponível, use a busca manual. Cada número de partida é processado apenas uma vez por sessão.

## Revisão de partidas

No Windows, escolha **Analisar partidas** no menu do cavalo ou execute `.\dist\windows\Chess.com.exe --review`. No Linux, use `./dist/linux/ChessPresence --review`. A revisão também funciona sem o Discord ou o jogo aberto.

1. Informe o usuário público, escolha o mês e clique em **Buscar**. A lista contém partidas de xadrez padrão concluídas que constam no arquivo mensal do Chess.com. O usuário pesquisado fica salvo localmente.
2. Também é possível abrir ou colar um PGN com uma única partida e resultado final 1-0, 0-1 ou 1/2-1/2. Nesse modo a análise funciona offline.
3. A lista começa com ambos os lados e mostra o selo de cada lance. Use as setas do teclado para navegar. A peça aparece no destino com a classificação. As casas amarelas mostram a origem e o destino.
4. Após uma imprecisão, erro ou erro grave, a seta vermelha mostra a melhor resposta encontrada pelo motor. Clique na resposta real abaixo da avaliação para ver a peça e o selo no tabuleiro. Se a resposta estiver oculta, o app amplia os filtros para exibi-la.
5. **Ver sugestão** volta à posição antes do lance e mostra em verde a alternativa do motor. Use **Seguir sugestão** para explorar até cinco meios-lances e **Ver lance jogado** para retornar. **Importar** reabre a busca e os controles de PGN.

O Stockfish 19 Lite usa uma thread e um limite de 45 mil nós por posição. A avaliação positiva favorece as brancas e a negativa favorece as pretas. M indica mate. A avaliação pode variar com mais tempo de cálculo.

O app classifica como Melhor a primeira opção do motor. Brilhante é uma estimativa restrita a certos sacrifícios de material compensados na linha principal. Para os demais lances convertemos centipeões da perspectiva de quem jogou em um índice de 0 a 100 pela função 100/(1+exp(-cp/300)). As quedas de até 1,5, 4, 7, 12 e 22 pontos correspondem a Excelente, Bom, OK, Imprecisão e Erro. Quedas maiores indicam Erro grave. O índice é heurístico e as categorias podem divergir da revisão do Chess.com.

O motor [Stockfish.js](https://github.com/nmrugg/stockfish.js) 19.0.2 (GPLv3, Copying.txt) e a biblioteca [chess.js](https://github.com/jhlywa/chess.js) 1.4.0 (BSD, LICENSE) são carregados localmente. As licenças acompanham a pasta Review.

## Desenvolvimento

Na raiz do projeto com o SDK .NET 10 e Node.js, execute em PowerShell

```powershell
npm.cmd ci --ignore-scripts
dotnet run --project tests
dotnet run --project src -- --review-test
dotnet run --project src -- --review-test --archive
dotnet run --project src -- --review
dotnet run --project src
.\build.ps1
```

Os testes usam um transporte RPC simulado. Para verificar o carregamento real sem publicar atividade, execute `dotnet run --project src -- --smoke`. Esse modo usa um perfil separado e imprime o título e o início do texto da página.
