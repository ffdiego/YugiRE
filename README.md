# YugiRE

[![ACTIONS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Farchitecture%2Fbadges%2Factions.json)](PLANS.md#itens-da-trilha-actions)
[![CARDS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Fcards%2Fbadges%2Fall-packs.json)](docs/cards/PLAYABILITY.md)
[![VISUALS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Farchitecture%2Fbadges%2Fvisual.json)](docs/architecture/VISUAL_COVERAGE.md)

Reimplementação de **Yu-Gi-Oh! Power of Chaos: Joey the Passion** em C# / .NET 10 com raylib. O jogo roda
com os recursos originais lidos do `data.dat` da sua cópia; nenhum arquivo do jogo acompanha o repositório.

A engenharia reversa que dá base ao projeto fica em [RE/](RE/README.md).

## ✨ Recursos

- 🃏 **Duelo contra a CPU** com a IA do Joey portada do original (ranking, combate e busca de jogadas).
- 📚 **771 cartas dos três jogos**, 694 delas jogáveis. Cada carta com efeito é uma classe pequena em `Joey.Cards`.
- 🎨 **Visual do original** em 800×600: fundos, sprites, fontes, animações e tempos tirados do assembly.
- 🗣️ **Bustos, reações e voz do Joey**, com música e efeitos sonoros.
- 📖 **Card List** com busca, filtros "All cards"/"Joey" e descrição completa.
- 🧰 **Deck Construction** (inspetor) e ferramentas de linha de comando para montar e conferir decks `.ydc`.
- ⌨️ **Console de laboratório** sobre a partida (`'` ou F10): monta cenários, compra, invoca e inspeciona o estado.
- 🐞 **Overlay de debug** (F3), desligado por padrão; F6 pausa a apresentação e F7 avança um passo.
- ⏱️ **Perfis de apresentação** Classic (30 updates/s, a cadência do original), `--fast` e `--instant`. O perfil muda a duração, nunca o resultado.
- 🎞️ **Replays `.ydr`** do original reproduzidos e cronometrados contra o jogo original.
- 🤖 **Duelos headless** CPU × CPU para regressão, determinísticos por seed.
- 🌐 **Modo online** (pausado): servidor com autoridade, CPUs com persona, espectadores e log legível de cada partida.

## 🔧 Compilar

Requisitos: SDK .NET 10, um desktop gráfico com as bibliotecas usadas pelo raylib e uma cópia local do jogo
(`data.dat`; `Voice.dat` para o áudio).

```sh
dotnet restore YugiRE.sln
dotnet build YugiRE.sln --no-restore
dotnet run --project src/Joey.App -- ../passion/data.dat
```

No Visual Studio, abra `YugiRE.sln` e escolha **Joey.App** como projeto de inicialização. Sem caminho, o App
procura `passion/data.dat` nos diretórios acima da pasta atual. Controles, telas e limites estão em
[src/README.md](src/README.md).

## ⚙️ Parâmetros por assembly

### Joey.App — o jogo

`dotnet run --project src/Joey.App -- [data.dat] [opções]`

| Opção | Efeito |
| --- | --- |
| `--duel` | Abre direto o duelo contra a CPU (`YUGIRE_DUEL_SEED` fixa a seed). |
| `--fast`, `--instant` | Perfil de apresentação 2× ou sem animação; o padrão é Classic. |
| `--mute-joey` | Joey sem bustos e sem voz. |
| `--no-audio`, `--no-music`, `--voice-dat=PATH` | Sem áudio, sem música, ou outro `Voice.dat`. |
| `--include-unused` | Card List com os 1114 registros internos, inclusive os sem nome. |
| `--duel-console`, `--duel-script=ARQ` | Console de laboratório vazio, ou executando um roteiro. |
| `--duel-headless` | Duelo CPU × CPU sem janela, para regressão. |
| `--online=ws://HOST:5180/ws [--name=] [--room=] [--deck=]` | Duelo online contra outro jogador no `Joey.Server`, com o deck de `--deck=` ou um aleatório. |
| `--online-cpu`, `--persona=`, `--online-exit`, `--online-trace=ARQ` | Online: a CPU joga o assento local; persona do assento; sai ao fim (código 0 sem divergência); grava cada mensagem do protocolo. |
| `--replay-timing=X.ydr [--timing-out=out.json]` | Toca um replay do original e grava o tempo de cada comando. |
| `--duel-theme=DIR`, `--duel-board-dat=`, `--duel-back-dat=` | Tema, tabuleiro e verso de carta alternativos. |
| `--check-data`, `--check-deck`, `--check-graphics`, `--check-console-startup` | Verificações sem jogar (o CI usa a última). |
| `--inspect-visual-dat`, `--inspect-voice-dat` | Inventário dos recursos visuais e de voz. |
| `--review-*=…` | Telas isoladas de revisão visual (cadeias, fusões, dados, moeda, reações etc.). |
| `--native-cosine=ARQ`, `--legacy-selection`, `--raylib-verbose` | Diagnóstico. |

### Joey.Server — servidor online

`dotnet run --project src/Joey.Server -- --dat ../passion/data.dat [--urls http://0.0.0.0:5180]`

- `--dat` ou `YUGIRE_DAT`: o catálogo local. O DAT nunca trafega pela rede.
- `appsettings.json`:
  - `Online:MoveTimeoutSeconds`: tempo de jogada (padrão 300 s).
  - `Online:MatchLogDirectory`: pasta do log de cada partida (padrão `match-logs`; vazio desliga).
- `/` mostra o status e as partidas em andamento; `/ws` é o endpoint WebSocket.

### Joey.Lab — laboratório offline

`dotnet run --project src/Joey.Lab -- <comando>`

| Comando | Uso |
| --- | --- |
| `duel-console (--fixture \| --dat data.dat) [script.txt]` | Console de duelo sem janela (`--trace-output=`, `--checkpoint-output=`). |
| `duel-sim (--fixture \| --dat data.dat --manifest pool.json) --duels N --seed S --output out.jsonl` | Duelos automáticos no sandbox. |
| `ydr-replay replay.ydr --dat data.dat [--json out.json] [--max-records N]` | Reaplica um replay do original na engine. |
| `online-local --dat data.dat [--seeds 1-60] [--logs DIR]` | Partidas online em processo, comparadas ao duelo direto. |
| `online-bot --dat data.dat [--url] [--name] [--room] [--matches N] [--persona joey\|kaiba\|yugi\|none] [--delay MS]` | CPU que entra no servidor como jogador. |
| `online-watch --dat data.dat [--url] (--room ROOM \| --match ID)` | Espectador sem tela. |
| `summarize`, `compare`, `combat-contexts`, `effect-pilot`, `action-trace-pilot`, `pool-candidates`, `experiment` | Análise de capturas do original (ver [RE/](RE/README.md)). |

### Joey.Tools — utilitários

`dotnet run --project src/tools/Joey.Tools -- <comando>`

- `dat list <archive.dat> [--name] [--folder] [--ext] [--match]` e `dat extract <archive.dat> (--all | filtros) [--output DIR]`.
- `deck show <deck.ydc> <data.dat>` e `deck find <data.dat> <texto>`.
- `deck build <spec.txt> <data.dat> --output <out.ydc> [--header-from] [--pad "Carta"] [--limits banlist.json] [--strict] [--force]`.

Mais exemplos em [src/tools/Joey.Tools/README.md](src/tools/Joey.Tools/README.md).

### Ferramentas menores e testes

- `src/tools/Joey.Combat -- data.dat atacante defensor attack|defense --declared-neutral`: cálculo de combate isolado.
- `src/tools/Joey.DeckTrace -- capture.jsonl data.dat`: decks de uma captura do original.
- `src/Joey.Coverage -- data.dat [--taxonomy-input]`: catálogo usado pelos relatórios de cobertura.
- `src/tests/Joey.Tests [data.dat [deck.ydc]]`: a suíte de checks.
  - Sem argumentos roda só os checks sintéticos, que é o que o CI roda.
  - Com o DAT, também confere os dados reais.
  - `YUGIRE_HISTORICAL_CARD_TESTS=1` inclui os testes históricos de cartas.

## 🌐 Arquitetura online

O modo online está pausado, mas a base está pronta e testada
([detalhes](docs/architecture/online-mode.md)).

- **Servidor com autoridade.** Cada partida roda num laço serial no `Joey.Server`, e só o servidor decide o que é aceito.
- **WebSocket + JSON.** Escolhido para que um cliente web seja possível depois. As mensagens são `hello`, `join`/`watch`, `intent`, `applied`, `settled`, `rejected` e `matchEnded`.
- **Intents tipadas.** Jogador, CPU e cliente remoto jogam pela mesma API (`Duel.Submit`); nenhum comando cru trafega.
- **Espelho verificado.** Cada cliente monta o mesmo duelo (decks + seed) e reaplica as jogadas confirmadas. Um hash do estado a cada `settled` detecta qualquer divergência.
- **Participantes iguais.** Humano, CPU com persona (Joey, Kaiba, Yugi) e espectador entram do mesmo jeito, em qualquer lado.

## 📊 Progresso

As badges acompanham as três frentes do [PLANS.md](PLANS.md):

- **ACTIONS:** marcos concluídos da trilha de ações (fila de comandos e scheduler). Não mede porcentagem de regras.
- **CARDS:** cartas jogáveis (Done+Verified) entre as 771 dos três jogos, com Partial contado à parte ([painel](docs/cards/PLAYABILITY.md)).
- **VISUALS:** funções Draw nativas com implementação em C#. Mede cobertura de implementação, não fidelidade comprovada ([relatório](docs/architecture/VISUAL_COVERAGE.md)).

Os denominadores de ACTIONS e VISUALS crescem quando novos marcos ou rotinas são identificados; as três
porcentagens não são comparáveis entre si.

## 🗂️ Organização

| Pasta | Conteúdo |
| --- | --- |
| `src/Joey.Core` | Regras, estado do duelo, fila de comandos e scheduler. |
| `src/Joey.Cards` | Definições e efeitos das cartas. |
| `src/Joey.App`, `src/Joey.LookAndFeel` | Apresentação (raylib), tempos e recursos visuais. |
| `src/Joey.Online`, `src/Joey.Server` | Protocolo, cliente espelho e servidor online. |
| `src/Joey.Lab`, `src/tools`, `src/tests` | Laboratório, utilitários e suíte de checks. |
| `docs/` | Arquitetura, cartas, planos e processo dos agentes. |
| `RE/` | Engenharia reversa: hooks, YugiLab, scripts, evidências e pesquisa ([README](RE/README.md)). |
