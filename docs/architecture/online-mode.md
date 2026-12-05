# Modo online — arquitetura (proposta, 04/12/2026)

Pedido do mantenedor em 04/12/2026: duelo online entre dois jogadores, com servidor autoritativo. **Nada disto está implementado.** A trilha de execução é [ONLINE](../plans/ONLINE.md). Este documento detalha o item 3 do [horizonte de extensão](extension-horizon.md#3-modo-online-por-herança).

## Requisitos do mantenedor

- O servidor tem autoridade sobre tudo o que acontece. Ele recebe os comandos de cada jogador e devolve as mudanças de estado.
- Por ora não é preciso esconder informação: o jogador A pode receber a mão do jogador B.
- A arquitetura deve permitir um cliente web no futuro. Agora basta escolher uma tecnologia de comunicação adequada, sem avançar nessa direção.
- Cada duelista entra na partida com um **nome** e um **deck**.

## Visão geral

```
 Joey.App (raylib)              Joey.Server (ASP.NET Core)
 ┌──────────────────┐   WS    ┌───────────────────────────────┐
 │ UI → Intent  ────┼────────►│ Lobby → MatchSession (1/partida)│
 │                  │  JSON   │   loop serial (Channel)        │
 │ espelho Duel ◄───┼─────────┤   Duel + ActionQueue           │
 │ + gate visual    │         │   gate imediato                │
 └──────────────────┘         └───────────────────────────────┘
          ▲  Joey.Protocol (DTOs, sem rede) compartilhado  ▲
```

Onde fica cada parte, com `Joey.Core` continuando sem rede (a divisão em `Joey.Protocol` + `Joey.Online` da proposta virou um projeto só em O02):

| Local | Conteúdo | Estado |
| --- | --- | --- |
| `Joey.Core/Snapshot/` | `DuelSnapshot`, `DuelStateHash` | O01 |
| `Joey.Core/Intents/` | `DuelIntent` (um por produtor), `Duel.Submit`, `Duel.IntentAdmitted`, `Duel.ExpectedActor`. No Core porque a CPU monta intents. | O02 |
| `Joey.Online` | Mensagens e JSON (`OnlineProtocol`), `MatchSession` (servidor, sem sockets), `MatchClient` (espelho), `HoldingGate`, `CpuParticipant`, `LocalMatch` | O02 |
| `Joey.Server` | Host ASP.NET Core: `/ws` (WebSocket) e `/` (status JSON), handshake, lobby por sala, laço serial por partida, catálogo do DAT local | O03 |
| `Joey.App` | Cliente WebSocket (`ClientWebSocket`), tela de lobby, participante local | O04 |

## Tecnologia de comunicação: WebSocket + JSON

**Escolha:** WebSocket puro (ASP.NET Core no servidor; `System.Net.WebSockets.ClientWebSocket` no App) com mensagens JSON (`System.Text.Json`, polimorfismo por `[JsonDerivedType]` e source generator).

- O navegador fala WebSocket nativamente. O futuro cliente web não precisa de biblioteca nem de proxy.
- É bidirecional e orientado a mensagens: o servidor empurra eventos sem polling.
- JSON é legível nos logs e nas ferramentas do navegador, e combina com os traces que o projeto já produz. O volume de um duelo por turnos é pequeno.
- O envelope é independente do transporte. Trocar o transporte depois não muda o protocolo.

**Alternativa aceitável: SignalR.** Traz reconexão, grupos e clientes .NET/JS prontos, mas acrescenta o protocolo próprio do hub e uma dependência no cliente web. Só vale a pena se a reconexão manual (O05) ficar cara.

**Descartados:**
- gRPC: o navegador não tem streaming bidirecional sem grpc-web e proxy.
- TCP/UDP cru: o navegador não alcança.
- HTTP com polling: latência e complexidade sem ganho.

### Mensagens

Uma mensagem JSON por quadro, com propriedades em camelCase, enums por nome e o discriminador `type` (implementado em O02, `Joey.Online/OnlineMessages.cs`):

```json
{ "type": "intent", "clientSeq": 4, "intent": { "kind": "normalPlacement", "handIndex": 2, "zone": 1, "faceDown": false } }
{ "type": "applied", "seq": 12, "side": 0, "intent": { ... } }
{ "type": "settled", "seq": 12, "stateHash": "…", "expectedActor": 1, "executed": [ { "sequence": 57, "command": "SummonCommand", "side": 0, "outcome": "Applied" } ] }
```

- `seq` numera a partida (um por intent aceito); `clientSeq` numera os envios de um cliente e volta no `rejected`.
- `OnlineProtocol.Version` (hoje 1) é trocado no handshake (O03).

## Entrada: intents tipados, nunca `DuelCommand`

O cliente **não** envia `DuelCommand`:
- A maior parte dos records é `internal`: são continuações da fila, como `FinishBattleRemovalCommand` e `AdvanceTurnCommand`.
- `LabSpawn` e `LabMove` são edição de laboratório e **não podem ser alcançáveis pela rede**.

O cliente envia **intents**, um para cada produtor público que o jogador, a CPU e o console já usam. O servidor admite cada intent com `ActionOrigin.Player`, pelo mesmo produtor, que já revalida a regra.

| Grupo | Intents (produtor em `Duel`) |
| --- | --- |
| Turno/fase | `TurnDraw`, `BattlePhase(enter)`, `EndTurn`, `EndTurnDiscard(hand)` |
| Colocação | `NormalPlacement(hand, zone, faceDown, tributes)`, `SpellTrapSet(hand)`, `ChangePosition(zone)`, `GraveyardBanishSummon`, `FusionSummon`, `RitualSummon` |
| Ativação | `Activation(index, fromSet)`, `FieldSpellActivation`, `MonsterEffect(zone)`, `TargetedMonsterSpell`, `TargetedSpellTrap`, `Equipment`, `DeckSearch`, `DeckSearchSpell`, `DrawSpell`, `LifePointSpell`, `MonsterWipe`, `SpellTrapWipe`, `RaigekiFromHand`, `TemporaryStatModifier`, `FinalDestiny` |
| Batalha | `Attack(source, target?)` (encaminha `TryQueueAttack`, direto ou com alvo) |
| Respostas | `Decision(id, accept/decline, choice?)` → `ActionQueue.SubmitDecision`; `CardChoice` / `DeclineCardChoice`; `HandSelection`; `SpellTrapChoice`; `ZoneChoice`; `FusionSelection` |

- A lista final sai do `grep "public bool TryQueue"` no momento de O02.
- A regra é: **um intent por produtor público, sem lógica nova**.
- `DuelConsoleSession.Execute` já faz esse mapeamento a partir de texto e serve de modelo ou de código compartilhado.
- Alvos viajam como `CardTarget` (ocorrência, lado, zona), que o servidor revalida. Índices de mão e slots também viajam, porque são o que o produtor aceita hoje.

### Validação de remetente (regra central do servidor)

Muitos produtores agem sobre o `ActivePlayer` implícito. Antes de despachar, `MatchSession` decide **quem pode agir agora**:

1. Se há escolha pendente, só o dono dela pode agir, e só com o intent de resposta correspondente. As escolhas pendentes são `ActionQueue.PendingDecision`, `PendingCardChoice`, `PendingCardSelection`, `PendingFusionSummon` e o descarte de fim de turno.
   - `CpuDuelController.PendingOwner` hoje não cobre todas: a função `ExpectedActor(duel)` precisa cobrir todas as formas.
2. Senão, se a fila está ociosa, só o `ActivePlayer` pode agir.
3. Com a fila ocupada, ninguém age. O servidor drena a fila antes de reabrir a entrada.

Intent fora de vez, malformado ou recusado pelo produtor recebe `rejected(clientSeq, motivo)` só para o remetente, e o estado não muda.

Implementado como `Duel.ExpectedActor`: dono da primeira pergunta de `DuelSnapshot.PromptsOf` (decisão da fila, escolha de carta, seleção, fusão, descarte de fim de turno), senão o jogador ativo com a fila ociosa, senão ninguém. Um teste de reflexão garante um intent para cada produtor público (`bool` com `out string`) e nenhum para edição de laboratório.

### Fluxo do turno é do servidor

Hoje parte do fluxo de turno nasce no App: `DuelPhaseScreen` chama `TryQueueTurnDraw` e `TryQueueEndTurn`. No online:
- `TurnDraw` continua sendo um intent do jogador ativo, como é hoje no App.
- Inventário de O02: o único passo que o App dispara sem o jogador decidir é a compra de turno (`DuelPhaseScreen`, para qualquer lado, inclusive o da CPU). No online, o cliente do jogador ativo a envia como `TurnDraw`; a do adversário chega como `applied`. Os demais pontos de chamada do App são entradas do jogador e passam a usar `Duel.Submit` em O04.

## Saída: fluxo autoritativo + espelho no cliente

### A tensão com "enviar mudanças de estado"

A apresentação do App lê um `Duel` vivo:
- `DuelScreen` lê `Monsters`, `Hand`, `Life` etc.
- O gate captura o estado **antes** de cada comando (`ICommandPresentationGate.OnStarting`) e anima comando a comando.

Um fluxo de deltas ou snapshots puros não alimenta essa apresentação sem reescrever o App inteiro.

### Recomendação (fase 1): espelho determinístico verificado

1. O servidor sorteia o `seed` e cria o `Duel` com `Duel.FromDecks(deckA, deckB, seed, fusionA, fusionB)`.
   - `System.Random` com semente é estável entre processos da mesma versão do .NET.
2. `matchStarted` leva aos dois clientes: nomes, decks (IDs de recurso), seed, quem começa e o snapshot inicial.
3. A cada intent **aceito**, o servidor difunde `applied(seq, side, intent)` e roda a fila com `ImmediatePresentationGate` até `Idle` ou `WaitingForDecision`.
4. Ao assentar, o servidor envia `settled(seq, stateHash, expectedActor, executedCommands)`. `executedCommands` é a projeção do `ActionTrace` (`ActionTraceProjection`): tipo, lado e resultado de cada comando executado.
5. O cliente aplica o intent do adversário ao seu espelho pelo mesmo produtor, quando o espelho assentou. A fila local gera **a mesma sequência de comandos** (contrato 6 da fila), e o App anima com o gate normal.
   - Quando a fila do espelho assenta, o cliente compara o hash com o do servidor e a lista de comandos com o trace local.
6. Divergência é dessincronização: o cliente pede `resync` e recebe o snapshot completo (O05). Até O05 existir, divergência encerra a partida com log.

**A jogada local (como ficou em O02).** O participante local (UI ou CPU) joga no espelho por `Duel.Submit`, como joga hoje. A admissão só enfileira: medido em 5822 ações de CPU e 794 decisões (30 seeds, DAT real), nenhum produtor muda o estado na admissão, exceto abrir ou cancelar a seleção de fusão (`TryBeginQueuedFusionSelection`, `BeginFusionGate`, `CancelFusionSummon`), que só abre ou fecha a pergunta. O `MatchClient` captura o intent admitido (`IntentAdmitted`), envia-o e **segura a fila** (`HoldingGate`) até o `applied` correspondente. Se o servidor recusar, o espelho já não acompanha e o cliente entra em dessincronização (resync em O05); como só o `ExpectedActor` pode agir e o espelho tem o mesmo estado, isso não deve ocorrer fora de bug.

Assim o servidor **tem a autoridade**:
- Nenhum comando da jogada local executa antes de o servidor aceitá-la.
- O cliente nunca decide aleatoriedade nem regra.
- O hash e os comandos executados fazem o servidor declarar, a cada passo, as mudanças de estado que aconteceram.

### Caminho para cliente web e informação oculta

- O protocolo carrega desde o início, além de `applied`, o **snapshot** e a **lista de comandos executados**. Um cliente web pode desenhar a partir deles sem rodar o motor C#. Outra opção é rodar o motor em WebAssembly e reaproveitar o espelho.
- O espelho deixa de servir quando houver informação oculta: o cliente não pode ter o deck nem o seed do adversário. A saída é o servidor enviar, por jogador, os comandos executados com o estado observável projetado.
  - O snapshot já nasce com `ProjectFor(side)`, que hoje é a identidade. A troca futura fica localizada.
  - O App, por sua vez, precisará animar a partir de comandos recebidos, e não de comandos gerados localmente. É a direção `Next(estado, comando) → (estado', eventos)` do horizonte de extensão.

## Snapshot e hash (O01)

Não existe hoje um snapshot serializável completo:
- `FromPartialObservation` declara não ser save/load.
- `DuelCheckpoint` só guarda turno e fase.

O01 cria `DuelSnapshot`, um record imutável com:
- turno, fase, LP;
- mão, deck (em ordem), cemitério e banidas por lado, como ocorrência e ID de recurso;
- monstros, magias/armadilhas e campo, com posição, face e flags de turno;
- equipamentos e vínculos;
- modificadores, decisões pendentes e estado da RNG;
- vencedor.

`StateHash` = SHA-256 do JSON canônico do snapshot.
- Na fase 1, o snapshot serve para verificação e diagnóstico.
- Reidratar um `Duel` a partir dele (resync/late join) é outra fatia (O05), mais cara.
- Risco a vigiar: iteração de `HashSet`/`Dictionary` com chave `string` muda de ordem entre processos. O snapshot ordena explicitamente.

## Handshake, lobby e partida

1. `hello { protocol, build, catalogHash }`. `build` é a versão informacional do `Joey.Core` (inclui o commit git); `catalogHash` é o SHA-256 de ID, índice, propriedades e nome de todas as cartas (`OnlineIdentity`). O servidor recusa versão ou catálogo diferentes, porque o determinismo e os IDs de carta dependem do mesmo DAT local. Assets e o DAT nunca trafegam.
2. `join { name, deck: { main: [resourceId...], fusion: [resourceId...] } }`.
   - O servidor valida contra o catálogo: IDs existentes, 40–80 no deck principal, no máximo 3 cópias de cada carta (principal + fusão), até 15 Monstros de Fusão no Fusion Deck.
   - O nome é aparado e limitado em tamanho.
3. Lobby da fase 1: o servidor responde `waiting` e forma a partida com o próximo `join` da mesma sala (`room`; sem sala, a fila pública). Quem entrou primeiro é o lado 0 e começa. Sem contas nem autenticação. Erros de handshake ou deck recebem `error { reason }` e a conexão é fechada.
4. `matchStarted { matchId, you: side, players: [{name, side}], decks, seed, firstPlayer, snapshot }`.
5. Durante o duelo: `intent` ↑; `applied`, `settled`, `rejected` ↓.
6. `matchEnded { winner | draw, reason }`. As razões são LP, deck-out, Exodia, Destiny Board, desistência e desconexão.

Para rodar (O03):

```sh
dotnet run --project src/Joey.Server -- --dat ../passion/data.dat [--urls http://0.0.0.0:5180]
dotnet run --project src/Joey.Lab -- online-bot --dat ../passion/data.dat --url ws://127.0.0.1:5180/ws --name Joey --room teste
dotnet run --project src/Joey.Lab -- online-bot --dat ../passion/data.dat --name Yugi --persona yugi --room teste --delay 500
dotnet run --project src/Joey.Lab -- online-watch --dat ../passion/data.dat --room teste
```

O `Joey.Server.csproj` define `RunWorkingDirectory` como a pasta de onde `dotnet run` foi chamado (um projeto Web roda, por padrão, na pasta do projeto, e aí `../passion/data.dat` não era encontrado). Rodando da raiz do repositório, os caminhos relativos funcionam como nas outras ferramentas, e os logs das partidas vão para `match-logs/`, ignorado pelo Git.

**Política provisória de desconexão** (até O05): quem cai durante a partida perde; o adversário recebe `matchEnded { winner, reason: Disconnect }`.

**Tempo de jogada** (mantenedor, 05/12/2026): o lado que deve agir (`ExpectedActor`) tem `Online:MoveTimeoutSeconds` (padrão de 5 min, em `src/Joey.Server/appsettings.json`; era 60 s até o mantenedor pedir 5 min em 05/12/2026) a partir do momento em que o servidor assenta; senão perde com `reason: Timeout`. O relógio recomeça a cada jogada aceita; uma jogada recusada não o reinicia. O tempo conta no servidor, então inclui a animação das jogadas do adversário no cliente; por isso o padrão é folgado.

**Ritmo do cliente:** o cliente só joga de novo depois de conferir o `settled` da última jogada. Pela rede, o `applied` pode chegar antes do `settled`; jogar nesse intervalo enfileirava a jogada nova atrás da conferência e travava o cliente (achado de O03).

## Log legível da partida (mantenedor, 05/12/2026)

Cada partida grava um log em texto para pessoas: `Online:MatchLogDirectory` (padrão `match-logs/`, relativo ao diretório de trabalho; vazio desliga), um arquivo `<matchId>.log`. O diretório está no `.gitignore`. O `MatchLog` (Joey.Online) escreve:
- o cabeçalho com os jogadores e a seed, e as mãos iniciais;
- as respostas de cada lado a prompts (`chose "Yes" for RevivalJam (OptionalEffect)`, `chose MysticHorseman for Michizure`, seleções);
- os comandos de duelo que a fila executou, com o nome da carta sem espaços. Por exemplo: `drew`, `summoned`, `set`, `activated`, `X attacks Y`, `destroyed in battle`, `took 600 damage (LP 7400)`, `ended the turn`;
- o resultado.

Os passos internos da fila (continuações, janelas de resposta) ficam de fora. Exemplo real (seed 2 do `online-local`, decks iniciais):

```
T2 [P1 B] BattleOx attacks Skelengel
T2 [P0 A] chose "Yes" for MaskOfWeakness (ActivateCard)
T2 [P0 A] activated MaskOfWeakness
T2 [P0 A] Skelengel revealed
T2 [P0 A] chose "Yes" for Skelengel (OptionalEffect)
T2 [P0 A] drew Michizure
T2 [P0 A] Skelengel destroyed in battle
```

O `Joey.Lab online-local --logs DIR` grava o mesmo log para as partidas locais. O log só lê o estado: as partidas com e sem log têm o mesmo hash.

## Participantes, personagens e espectadores (mantenedor, 05/12/2026)

- **Todo duelista é um participante de rede.** Humano, CPU ou bot ocupam um assento da mesma forma: `hello` + `join` e intents. A CPU não tem lado fixo; `CpuDuelController(side)` já joga qualquer lado, e `online-bot` já joga como lado 0 ou 1. Assim, CPU × CPU (Joey × Yugi) é uma partida comum entre dois participantes CPU.
- **Personagem (persona) é apresentação, não regra.** Joey, Kaiba e Yugi, as CPUs dos outros jogos da série, usam a mesma IA (a do Joey). Mudam só o busto, as reações e a voz. Cada assento declara uma persona opcional em `join` (`persona: "joey"`). Ela vai em `matchStarted.seats` e escolhe o banco de reações daquele lado.
- **O servidor decide os bustos** (O07): sorteia as reações com a sua RNG pelos seletores nativos, conforme a persona do lado que reage, e envia `cue`. Os clientes e espectadores mostram o mesmo busto, no tempo nativo.
- **Espectadores** (O08, feito no servidor):
  - O espectador manda `watch { matchId | room }` no lugar de `join`.
  - O servidor responde com `matchStarted` (`yourSide = -1`) e com todas as mensagens enviadas aos dois lados desde o início. Depois segue com as mensagens ao vivo. Rejeições não entram, porque são só de quem jogou.
  - O espectador reconstrói o duelo reaplicando os intents num `MatchClient` em modo espectador. Assim entra no meio sem reidratar um snapshot.
  - A entrada passa pelo mesmo laço serial da partida, para que nenhuma mensagem se perca nem se repita entre o histórico e o fluxo ao vivo.
  - A conexão de espectador não é um lado da partida: sair não dá W.O., e qualquer jogada que ela mande é recusada.
  - O status `/` lista as partidas em andamento (`running`), com sala, assentos, personas, número de jogadas e de espectadores.
  - O lado de baixo da tela é escolha de quem assiste, fica só no cliente e pode trocar durante a partida.
- **Consequência para o App** (O04): nenhuma suposição de "humano = lado 0" nem de "CPU = lado 1". O App tem um lado de vista (`ViewPlayer`) e zero, um ou dois lados controlados localmente.

## Concorrência

`Duel` é single-thread.
- Cada `MatchSession` roda num laço serial próprio, um `Channel<Inbound>` consumido por uma única tarefa.
- Threads de socket só escrevem no canal; nunca tocam no `Duel`.
- Envio por cliente também é serializado, um canal de saída por conexão.

## Validação

Segue a cultura diferencial do projeto ([política](duel-differential-policy.md)):
- **O02**: dois participantes CPU jogam pelo `MatchSession` em processo, com cada mensagem passando por um round-trip JSON. O `ActionTrace` e o hash final devem ser idênticos aos do duelo direto com o mesmo seed e os mesmos decks, nas seeds de `RE/scripts/duel_smoke.sh`.
- **O03**: o mesmo, com dois bots headless em WebSocket loopback contra o `Joey.Server`.
- **O04**: o App contra um bot. O hash é verificado a cada `settled` durante o duelo inteiro.
- Testes de remetente: intent fora de vez, resposta de quem não é o dono, intent com fila ocupada, `LabSpawn`/`LabMove` inalcançáveis.

## Fora de escopo agora

- Esconder informação.
- Contas e autenticação.
- Matchmaking por nível.
- Espectadores.
- Cliente web.
- TLS: fica a cargo do proxy reverso quando houver deploy.
- Anti-cheat além da autoridade do servidor.
- Relógio de turno.
