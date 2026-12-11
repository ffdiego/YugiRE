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

Status: `Parcial` (10/12/2026). O App joga online por argumentos (decisão do mantenedor em 10/12/2026: menu depois):
- `--online=ws://… --name= --room= --deck=`, com tela de espera até o pareamento;
- o duelo da tela é o espelho do `MatchClient`, com o gate do App em volta do `HoldingGate`, sem edição de laboratório;
- vista fixa no assento local (lado 0 ou 1); a compra de turno, as respostas automáticas e a CPU local só agem com `CanAct`;
- a compra do lado remoto segura o banner de Draw como a do replay;
- aviso de W.O., desconexão e divergência por cima do duelo;
- `--online-cpu`, `--online-exit` e `--online-trace=` para testes com script.

Validado em Xvfb: 16 partidas App × bot (14 `--instant`, 2 Classic) e 4 App × App com espectador, sem divergência e com o mesmo hash final; capturas do lobby e dos lados 0 e 1.

Falta:
- o mantenedor jogar com cliques humanos (os testes usam a CPU no assento);
- item de menu;
- console e Reset desligados online, sem alternativa.

[Relato](history/ONLINE.md#o04-cliente)

## O05

<a id="o05"></a>

**Resync, reconexão e desconexão.**

Conteúdo:
- Reidratar `Duel` a partir de `DuelSnapshot` (`FromSnapshot`).
- Pedido de `resync` em caso de divergência.
- Retomada por `matchId` com o último `seq`.
- Política de abandono por tempo.

As decisões de política (tempo, vitória por W.O.) ficam com o mantenedor.

Status: `Parcial`. Tempo de jogada feito (05/12/2026): 5 min por padrão no `appsettings.json` (o mantenedor trocou de 60 s para 5 min em 05/12/2026), quem estoura perde (`Timeout`). Falta resync, retomada e decidir se a desconexão vira W.O. imediato ou dá prazo de volta. [Relato](history/ONLINE.md#o05)

## O06

<a id="o06"></a>

**CPU com persona como participante de rede** (redefinido pelo mantenedor em 05/12/2026).

A CPU joga como qualquer jogador: um participante que entra com `join { name, deck, persona }` e joga por intents, de qualquer lado. Isso permite Joey × Yugi entre duas CPUs.
- `persona` opcional no `join` e em `matchStarted.seats` (Joey; depois Kaiba e Yugi). A IA é a mesma (`CpuDuelController`); muda só busto e voz.
- O servidor pode ocupar um assento com uma CPU embutida (`join` com `cpu: true` ou sala com CPU). O `online-bot` já cobre a CPU em processo separado.
- Os assets de Kaiba e Yugi vêm dos DATs dos outros jogos. Até lá, só o Joey tem banco de reações.

Status: `Parcial` (05/12/2026). A parte de rede está feita:
- `persona` (`joey`, `kaiba`, `yugi` ou nenhuma) vai no `join` e é ecoada em `matchStarted.seats`. Persona desconhecida é recusada.
- O `online-bot` tem `--persona` (padrão `joey`) e `--delay MS`, para dar para acompanhar.
- Joey × Yugi validado com o DAT real.

Fica de fora a CPU embutida no servidor: o `online-bot` já cobre esse caso. Os bustos dependem de O07 e dos assets dos outros jogos. [Relato](history/ONLINE.md#o06-e-o08)

## O07

<a id="o07"></a>

**Bustos decididos pelo servidor** (ideia do mantenedor, 05/12/2026).

Hoje o App sorteia as reações com o seu próprio `Random`: `reactionRandom` em `LiveActivationReaction`, `Random.Shared` em `LiveOpeningBust` e `LiveResultBust`. A escolha é feita pelos seletores nativos de `Joey.LookAndFeel/Joey` (`NativeReactionSelector`, `NativeJoeyCinematicRouting`). Online, cada cliente sortearia um busto diferente para o mesmo momento.

Proposta:
- O servidor sorteia com a própria RNG, pelos mesmos seletores (o `Joey.LookAndFeel` não depende de raylib), e envia `cue { seq, reação, som }` junto do `applied`/`settled` que provocou o busto.
- O cliente toca no mesmo ponto da apresentação de hoje, com a escolha recebida no lugar do sorteio local. Tempo e quadros continuam os nativos; só a decisão muda de lugar.
- Os gatilhos são os de hoje: ativação da mão ou de carta Setada, a reação de Set a cada 8 turnos, abertura e resultado.
- Em humano × humano, quem é o "Joey"? Recomendação: para cada jogador, o lado de lá (o adversário), como no original. Assim o servidor manda um fluxo de bustos por espectador.

Atualização (05/12/2026): os bustos passam a ser por **persona do lado que reage** (Joey, Kaiba, Yugi), não "o lado de lá". O servidor manda o mesmo `cue` a todos: os dois jogadores e os espectadores.

Status: `Bloqueado por O04`.

## O08

<a id="o08"></a>

**Assistir partidas.**
- `watch { matchId | room }`. O espectador recebe `matchStarted` com `yourSide = -1` e o log completo `applied`/`settled`. O `viewSide` ficou só no cliente: o servidor não precisa dele.
- Reconstrói o duelo reaplicando os intents. Assim entra no meio da partida sem reidratar um snapshot.
- O lado de baixo da tela é escolha do espectador, trocável durante a partida, e vale também para olhar pelo lado da CPU.
- No servidor: guardar o log de mensagens da partida e uma lista de partidas em andamento no status `/`.

Status: `Parcial` (05/12/2026). O servidor e o espectador headless estão feitos:
- histórico de mensagens por partida, com entrada no meio;
- lista `running` no status `/`;
- `MatchClient` em modo espectador;
- `OnlineBot.WatchAsync` e `Joey.Lab online-watch`.

Um espectador que sai não afeta a partida, e uma jogada enviada por espectador é recusada. Falta a tela, que depende de O04. [Relato](history/ONLINE.md#o06-e-o08)
