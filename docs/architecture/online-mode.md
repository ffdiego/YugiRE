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

Projetos novos, com `Joey.Core` continuando sem rede:

| Projeto | Conteúdo | Depende de |
| --- | --- | --- |
| `Joey.Protocol` | DTOs de mensagem, intents, snapshot, hash, versão do protocolo, opções de `System.Text.Json` | Core |
| `Joey.Online` (ou pasta em Core) | `MatchSession`: dono do `Duel`, valida remetente, despacha intents, produz o fluxo de saída. Sem sockets. | Core, Protocol |
| `Joey.Server` | Host ASP.NET Core: WebSocket, lobby, catálogo DAT local | Online |
| `Joey.App` | Cliente WebSocket (`ClientWebSocket`), tela de lobby, participante remoto | Protocol |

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

### Envelope

```json
{ "type": "intent", "seq": 12, "payload": { ... } }
```

- `type` discrimina a mensagem.
- `seq` é monotônico por direção. O servidor numera o fluxo da partida, e o cliente usa esse número para pedir retomada (O05).
- `protocol` (um inteiro) é trocado no handshake.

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

Intent fora de vez, malformado ou recusado pelo produtor recebe `rejected(seq, motivo)` só para o remetente, e o estado não muda.

### Fluxo do turno é do servidor

Hoje parte do fluxo de turno nasce no App: `DuelPhaseScreen` chama `TryQueueTurnDraw` e `TryQueueEndTurn`. No online:
- `TurnDraw` continua sendo um intent do jogador ativo, como é hoje no App.
- Um passo automático (compra obrigatória, fases sem escolha) que o App dispara sem o jogador decidir passa a ser disparado pelo `MatchSession`, que é o único dono do duelo.
- O02 deve inventariar esses disparos automáticos.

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
5. O cliente aplica o mesmo intent ao seu espelho, pelo mesmo produtor. A fila local gera **a mesma sequência de comandos** (contrato 6 da fila), e o App anima com o gate normal.
   - Quando a fila do espelho assenta, o cliente compara o hash com o do servidor e a lista de comandos com o trace local.
6. Divergência é dessincronização: o cliente pede `resync` e recebe o snapshot completo (O05). Até O05 existir, divergência encerra a partida com log.

Assim o servidor **tem a autoridade**:
- O cliente nunca aplica a própria jogada antes de receber `applied`.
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

1. `hello { protocol, build, catalogHash }`. O servidor recusa versão ou catálogo diferentes, porque o determinismo e os IDs de carta dependem do mesmo DAT local. Assets e o DAT nunca trafegam.
2. `join { name, deck: { main: [resourceId...], fusion: [resourceId...] } }`.
   - O servidor valida contra o catálogo: IDs existentes, 40–80 no deck principal (já exigido por `FromDecks`) e o limite de cópias vigente.
   - O nome é aparado e limitado em tamanho.
3. Lobby da fase 1: uma fila simples em que os dois primeiros formam uma partida. Opcionalmente, um código de sala (`join { room }`). Sem contas nem autenticação.
4. `matchStarted { matchId, you: side, players: [{name, side}], decks, seed, firstPlayer, snapshot }`.
5. Durante o duelo: `intent` ↑; `applied`, `settled`, `rejected` ↓.
6. `matchEnded { winner | draw, reason }`. As razões são LP, deck-out, Exodia, Destiny Board, desistência e desconexão.

## Concorrência

`Duel` é single-thread.
- Cada `MatchSession` roda num laço serial próprio, um `Channel<Inbound>` consumido por uma única tarefa.
- Threads de socket só escrevem no canal; nunca tocam no `Duel`.
- Envio por cliente também é serializado, um canal de saída por conexão.

## Validação

Segue a cultura diferencial do projeto ([política](duel-differential-policy.md)):
- **O02**: dois participantes CPU jogam pelo `MatchSession` em processo, com cada mensagem passando por um round-trip JSON. O `ActionTrace` e o hash final devem ser idênticos aos do duelo direto com o mesmo seed e os mesmos decks, nas seeds de `scripts/duel_smoke.sh`.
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
