# ONLINE — duelo online com servidor autoritativo

**Objetivo:** dois jogadores, cada um com nome e deck, duelam pela rede. O servidor tem a autoridade:
- recebe os intents de cada jogador;
- executa a regra na fila única;
- difunde o que mudou.

Por ora sem informação oculta, com o transporte pronto para um cliente web futuro. A arquitetura e as decisões estão em [online-mode.md](../architecture/online-mode.md). O histórico das fatias fica em [history/ONLINE.md](history/ONLINE.md).

Ordem das fatias: O01 → O02 → O03 → O04 → O05. O06 é independente, depois de O02.

## O01

<a id="o01"></a>

**`DuelSnapshot` + `StateHash`.**

Record imutável e completo do estado, com os campos listados na arquitetura. Ordenação explícita, JSON canônico e SHA-256. Inclui `ProjectFor(side)`, que por ora é a identidade.

Aceitação:
- O hash é igual em dois processos para o mesmo seed, decks e intents.
- Trocar um campo observável altera o hash.
- O hash não muda durante o gate visual: o estado muda na execução, não na apresentação.

Sem reidratação ainda.

Status: `Concluído` (05/12/2026). `src/Joey.Core/Snapshot/`: `DuelSnapshot` (estado observável, JSON) e `DuelStateHash` (snapshot + digest canônico dos campos privados do `Duel`, inclusive a RNG). [Relato](history/ONLINE.md#o01)

## O02

<a id="o02"></a>

**Protocolo + `MatchSession` em processo, sem rede** (projeto `Joey.Online`; intents em `Joey.Core/Intents/`).

Conteúdo:
- Intents tipados, um por produtor público (`TryQueue*`) e por resposta de decisão, com despacho no modelo de `DuelConsoleSession.Execute`.
- `ExpectedActor(duel)`, cobrindo todas as escolhas pendentes.
- Mensagens `matchStarted`, `applied`, `settled` e `rejected`.
- Inventário dos passos de turno que o App dispara sozinho, que passam ao `MatchSession`.

Aceitação: dois `CpuDuelController` jogam pelo `MatchSession`, com round-trip JSON de cada mensagem. O trace e o hash são idênticos aos do duelo direto nas seeds do `duel_smoke.sh`.

Inclui testes de remetente: fora de vez, dono errado, fila ocupada, e intents de laboratório inexistentes no protocolo.

Status: `Concluído` (05/12/2026). [Relato](history/ONLINE.md#o02)

## O03

<a id="o03"></a>

**`Joey.Server` com WebSocket + lobby.**

Conteúdo:
- ASP.NET Core com endpoint `/ws`.
- Handshake `hello`, com versão do protocolo, build e hash do catálogo.
- `join { name, deck }` validado contra o DAT local do servidor.
- Fila de pareamento com dois por partida, e código de sala opcional.
- Laço serial por partida (`Channel`).
- `matchEnded`.

Aceitação: o bot headless (`Joey.Lab online-bot`) joga contra outro bot por loopback, com o mesmo critério de trace/hash de O02.

Status: `Concluído` (05/12/2026). [Relato](history/ONLINE.md#o03)

## O04

<a id="o04"></a>

**Cliente no App.**

Conteúdo:
- Menu "Duelo online", com servidor, nome e deck salvo.
- Participante remoto: a UI emite intents e não chama produtores diretamente.
- Espelho `Duel` com o seed recebido, aplicando `applied` pelos mesmos produtores.
- Gate visual normal.
- Comparação de hash e comandos a cada `settled`.
- Entrada bloqueada quando `expectedActor` não é o jogador local.

Aceitação: o App contra o bot do O03 termina o duelo sem divergência de hash. Captura de tela no lobby e no duelo.

Status: `Parcial` (05/12/2026). Branch `online-o04-submit`: o App joga por `Duel.Submit`, com guarda estático; falta a integração online, que precisa de validação com tela. [Relato](history/ONLINE.md#o04)

## O05

<a id="o05"></a>

**Resync, reconexão e desconexão.**

Conteúdo:
- Reidratar `Duel` a partir de `DuelSnapshot` (`FromSnapshot`).
- Pedido de `resync` em caso de divergência.
- Retomada por `matchId` com o último `seq`.
- Política de abandono por tempo.

As decisões de política (tempo, vitória por W.O.) ficam com o mantenedor.

Depende de O04.

## O06

<a id="o06"></a>

**Bot CPU como oponente online (opcional).**

O servidor ocupa um lado com `CpuDuelController`, para jogar online sem segundo humano e para testes.

Depende de O02.
