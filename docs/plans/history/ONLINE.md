# ONLINE — histórico dos itens

Relatos de fatia da trilha [ONLINE](../ONLINE.md). O estado atual de cada item fica lá.

## Planejamento — 04/12/2026

O mantenedor pediu o modo online com estes requisitos:
- servidor autoritativo que recebe os comandos de cada jogador e devolve as mudanças de estado;
- sem esconder informação por ora;
- tecnologia de comunicação compatível com um cliente web futuro;
- entrada com nome e deck.

Decisões registradas em [online-mode.md](../../architecture/online-mode.md):
- WebSocket + JSON;
- intents tipados por produtor público (nunca `DuelCommand`);
- espelho determinístico verificado por hash na fase 1;
- snapshot com `ProjectFor(side)` para a futura informação oculta.

Nada foi implementado.

## O01 — `DuelSnapshot` + `StateHash` (05/12/2026)

<a id="o01"></a>

Entregue em `src/Joey.Core/Snapshot/`:
- `DuelSnapshot.Capture(duel)`: turno, fase, vencedor, LP; mão, deck em ordem, cemitério, banidas e Fusion Deck por ocorrência + ID de recurso; monstros com face, posição, ATK/DEF efetivos e turno de invocação; magias/armadilhas e campo; equipamentos; perguntas pendentes com dono (`PromptsOf`). JSON com enums por nome; `ProjectFor(side)` devolve tudo, por decisão do mantenedor.
- `DuelStateHash.Compute(duel)`: SHA-256 do JSON do snapshot seguido de um dump canônico de todos os campos privados do `Duel` (reflexão). `Canonical(duel)` devolve o texto para diff.
  - Carta = `#ocorrência:ID`; conjuntos e dicionários ordenados pelo texto; listas, filas e arrays em ordem.
  - Ficam de fora: fila de ações (gate, trace, continuações), delegates e tabelas fracas (`ConditionalWeakTable`).
- `Duel.OccurrenceOf(card)` (público) e `InspectActions` (interno; não sela a configuração da fila, ao contrário de `Actions`).

Validação:
- `OnlineSnapshotChecks` (11 checks, sem DAT): hash estável; round-trip JSON; seed diferente e mudança de LP alteram o hash; o hash muda na execução e não durante o gate retido; dois duelos CPU idênticos têm o mesmo texto canônico em todos os 120 passos. Suíte completa: 51408 checks.
- Entre processos, com o DAT local (não versionado): seeds 1–30 do deck inicial, CPU × CPU, hash a cada passo; GC de estação × GC de servidor com coletas forçadas → as 30 sequências de hashes idênticas.
- Achado: a primeira versão divergia entre processos no passo 59 da seed 1 por causa de `zoneCardOccurrences`, uma `ConditionalWeakTable` cujo conteúdo depende do GC. A jogada era idêntica; a tabela é cache de identidade e saiu do digest.

Limites: o snapshot não reidrata um `Duel` (O05). O texto canônico depende dos nomes de campo: cliente e servidor precisam do mesmo build, conferido no handshake (O03).

## O02 — protocolo e `MatchSession` em processo (05/12/2026)

<a id="o02"></a>

Entregue:
- `Joey.Core/Intents/`: `DuelIntent` com 36 tipos, um por sobrecarga de produtor público (os cinco produtores de magia por zona e índice viraram `ZoneSpellIntent` com família). Intents levam só valores (índices, slots, `CardTarget`, IDs de pergunta); fusão referencia materiais por zona e índice. `Duel.Submit(intent)` despacha ao produtor e dispara `IntentAdmitted` uma vez. `Duel.ExpectedActor` decide quem pode agir.
- `CpuDuelController` joga por `Duel.Submit` em todos os 25 pontos (antes chamava os produtores direto).
- Projeto `Joey.Online` (no `YugiRE.sln`): mensagens JSON (`OnlineProtocol`), `MatchSession` (servidor: valida remetente, admite, assenta a fila com gate imediato, envia `applied` + `settled` com hash, comandos executados e próximo ator, `matchEnded`), `MatchClient` (espelho com `HoldingGate`), `CpuParticipant` e `LocalMatch` (partida inteira em processo, toda mensagem por JSON).
- `Joey.Lab online-local --dat data.dat [--seeds 1-60]`: valida com o DAT local.

Validação:
- Linhas de base antes da troca da CPU, comparadas depois byte a byte: `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques, logs idênticos) e hashes por passo das seeds 1–30 (idênticos).
- Admissão sem mutação: hash antes e depois de cada `Step` da CPU e de cada `SubmitDecision`, 30 seeds DAT: só a abertura de fusão muda o estado (5 de 5822 ações); 0 de 794 decisões.
- `OnlineMatchChecks` (12 checks, sem DAT): cobertura por reflexão dos produtores; nenhum intent de laboratório; round-trip JSON; fora de vez, recusado pela regra e mensagem de servidor vinda do cliente são rejeitados só ao remetente sem mudar o hash; jogada aceita gera `applied` + `settled`; ninguém age com a fila ocupada; seeds 1, 2, 3 e 1979 em processo iguais ao duelo direto (comandos executados sem origem, hash final, espelhos, vencedor). Suíte: 51420 checks; testes Python verdes.
- `online-local` com o DAT, seeds 1–60: 60/60 partidas iguais ao duelo direto do `--duel-headless` (comandos, hash final, vencedor, os dois espelhos), 25 s no total.

Inventário dos passos automáticos do App: só a compra de turno (`DuelPhaseScreen.cs`, para qualquer lado). Os outros ~45 pontos de chamada de produtor no App são entradas do jogador; migram para `Duel.Submit` em O04.

Limites: sem rede (O03). A comparação de comandos ignora a origem (o servidor admite como `Player`, a CPU direta como `Cpu`). Recusa da jogada local já admitida no espelho leva à dessincronização até existir resync (O05).

## O03 — `Joey.Server` com WebSocket e lobby (05/12/2026)

<a id="o03"></a>

Entregue:
- `src/Joey.Server` (ASP.NET Core, no `YugiRE.sln`): `OnlineServer.Map(app)` expõe `/ws` e `/` (status JSON com protocolo, build, hash do catálogo, partidas). Handshake `hello` (protocolo, build = versão informacional do Core com o commit, hash do catálogo), `join` (nome limpo até 24 caracteres; deck validado), lobby por sala, `MatchHost` com laço serial (`Channel`) por partida e um escritor por conexão. Erro na regra encerra a partida para os dois com `error`.
- `Joey.Online`: mensagens `hello`, `join`, `waiting`, `error`; `OnlineIdentity` (build, hash do catálogo, validação de deck, nome); `OnlineSocket` (uma mensagem por texto WebSocket, limite 1 MiB); `OnlineBot` (cliente CPU headless).
- `Joey.Lab online-bot --dat … [--url] [--name] [--room] [--matches N]`.

Validação:
- `OnlineServerChecks` (9 checks, loopback, sem DAT): recusa de catálogo diferente, de deck fora de 40–80 e de primeira mensagem que não é `hello`; dois bots na mesma sala terminam a partida; o primeiro espera no lobby; assentos na ordem de entrada e nome limpo; o duelo pela rede é igual ao duelo direto do seed sorteado; conexões recusadas não criam partida; desconexão no meio dá a vitória ao adversário (`Disconnect`). Mais um check em `OnlineMatchChecks` para o ritmo do cliente. Suíte: 51431 checks; Python verde; `online-local` 60/60 de novo.
- Ponta a ponta com o DAT: `Joey.Server` real em `127.0.0.1:5199` e dois processos `online-bot` (Joey e Mai, sala `e2e`, deck inicial) jogaram 10 partidas seguidas. Todas terminaram por duelo, sem dessincronização (hash conferido em todo `settled`), com o mesmo hash final nos dois lados.
- Achado: a primeira versão travava pela rede. O cliente podia jogar depois do `applied` e antes do `settled`, e a jogada nova ficava atrás da conferência. `MatchClient.CanAct` agora espera o `settled` da última jogada. Em processo não aparecia, porque as duas mensagens chegavam juntas.

Limites: sem TLS nem autenticação; quem cai perde (política provisória até O05); sem tempo limite de jogada; o servidor confia que os dois lados usam o mesmo build e DAT, conferidos no handshake.

## O05 — tempo de jogada (05/12/2026)

<a id="o05"></a>

O mantenedor pediu um padrão generoso de 60 s no `appsettings`. Entregue:
- `src/Joey.Server/appsettings.json` com `Online:MoveTimeoutSeconds: 60`. A raiz de conteúdo é a pasta do binário, então o arquivo é lido de qualquer diretório de trabalho.
- O status `/` mostra `moveTimeoutSeconds`.
- `MatchHost` arma um relógio para o `ExpectedActor` a cada jogada aceita. Quando estoura na mesma posição, a partida termina com `MatchEndReason.Timeout` e vitória do outro lado.

Validação:
- Check `O05` com servidor de limite 1 s: o lado 0 não joga, e os dois clientes recebem `matchEnded { Timeout, winner 1 }`.
- Servidor real com o DAT: o status mostra 60 s e o log diz "move time limit 60 s".
- Suíte completa e testes Python verdes.

## Requisitos novos do mantenedor (05/12/2026)

- Kaiba e Yugi, as CPUs dos outros jogos, entram no futuro com a mesma IA do Joey; muda só busto e som.
- Toda CPU funciona como um jogador de rede, permitindo por exemplo Joey × Yugi.
- Nenhuma restrição de lado para a CPU.
- Assistir partidas é importante, inclusive pelo lado da CPU.

Registrados em [online-mode.md](../../architecture/online-mode.md#participantes-personagens-e-espectadores-mantenedor-05122026): O06 redefinido (CPU com persona como participante), O07 (bustos por persona, decididos pelo servidor), O08 novo (espectadores), item 8 da lista do O04.

## Tempo de 5 min e log da partida (05/12/2026)

- O mantenedor pediu tempo de jogada de 5 min: `Online:MoveTimeoutSeconds = 300` e `OnlineServer.DefaultMoveTimeout`.
- Também pediu um log por partida com as ações da fila e os nomes das cartas sem espaço. Feito com `MatchLog`: `Online:MatchLogDirectory` no servidor e `--logs` no `online-local`.
- Validação:
  - `online-local --seeds 1-60 --logs` com o DAT: 60/60 partidas iguais ao duelo direto e 15751 linhas de log.
  - Suíte C# com 51437 checks.
  - Testes Python: 302, OK.

## O06 e O08

<a id="o06-e-o08"></a>

05/12/2026. O mantenedor pediu: "pode seguir".

**O06, rede:**
- `JoinMessage.Persona` e `OnlineSeat.Persona`, normalizados por `OnlinePersonas` (`joey`, `kaiba`, `yugi`). Uma persona desconhecida é recusada no `join`.
- O cabeçalho do log mostra a persona.
- O `online-bot` ganhou `--persona` e `--delay MS`.
- A CPU embutida no servidor ficou de fora, porque o `online-bot` já cobre esse caso.

**O08, servidor e espectador headless:**
- `WatchMessage(matchId | room)` e `OnlineProtocol.SpectatorSide = -1`.
- `MatchClient.IsSpectator`: o espectador nunca age, todo `applied` vem de fora, e uma admissão local dessincroniza.
- No servidor:
  - um registro `running` por id e sala;
  - o histórico das mensagens enviadas aos dois lados;
  - a entrada e a saída de espectadores pelo laço da partida;
  - a conexão de espectador (`Watching`) separada da de jogador (`Match`), para que sair não dê W.O.
- `OnlineBot.WatchAsync` e `Joey.Lab online-watch`.

**Validação:**
- Suíte C#: 51445 checks, rodada 4 vezes seguidas. Checks novos:
  - persona nos assentos;
  - persona desconhecida recusada;
  - `watch` de sala vazia recusado;
  - status com a partida em andamento;
  - espectador recebe o início e não pode jogar;
  - espectador que entra e sai não encerra a partida;
  - espectador que entra no meio termina com o hash, o vencedor e a última jogada dos jogadores;
  - a partida sai da lista ao terminar.
- DAT real: servidor, Joey (lado 0) × Yugi (lado 1) com 40 ms por jogada, e `online-watch` entrando com cerca de 40 jogadas. Os três terminaram com o hash `d17d02321fe9` e o vencedor 1, em 94 jogadas. O log mostrou `P0 Joey (joey) vs P1 Yugi (yugi)`.

## O04 — cliente no App: parte headless (05/12/2026, branch `online-o04-submit`)

<a id="o04"></a>

Entregue no branch, sem merge:
- Todas as chamadas de produtor do App (39 pontos em 9 arquivos, fora o console de laboratório) passam por `duel.Submit(intent)`, com os mesmos argumentos e a mesma origem. Inclui o laço `--duel-headless` e as respostas de decisão.
- `tests/test_online_intent_guard.py`: falha se algum arquivo do App, ou a CPU, chamar um produtor público direto. Online, uma chamada direta mudaria o espelho sem avisar o servidor, e o cliente dessincronizaria no `settled` seguinte.

Validação feita: build; suíte C# (51431 checks); testes Python; `--check-console-startup`; `scripts/duel_smoke.sh 1 60` com logs idênticos byte a byte à base de antes da troca da CPU.

**Não validado:** nenhum desses testes passa pelos caminhos da UI humana (clique, diálogos, seleção de fusão/ritual/cartas). Esta máquina não tem tela nem Xvfb. Por isso o trabalho ficou em branch: falta o mantenedor jogar um duelo contra a CPU e um hotseat no branch e confirmar que nada visível mudou.

Falta para fechar O04 (precisa de tela para validar):
1. Lado local: `ViewHand`, `HumanChoice`, `CanPlayTurn` e `CanPlayMainOrBattle` (`CpuDuelScreen.cs`) supõem o lado 0 sempre que há oponente. `fixedViewPlayer` resolve só a orientação do desenho.
2. Compra de turno automática (`DuelPhaseScreen.cs`): online, só para o lado local. Se disparar para o lado remoto, o servidor recusa e o cliente dessincroniza.
3. Resposta automática de decisão do oponente CPU (`DuelActionPresentationScreen.cs`): não pode responder decisões do lado remoto.
4. Jogadas do oponente remoto precisam da mesma cola de `AdvanceCpuDuel`: capturar alvos ocultos antes de aplicar, sinal de ataque, ritmo e mensagem.
5. Fila do espelho: `HoldingGate` do `MatchClient` em volta do `AppActionPresentationGate`, sem `allowLabEdits`.
6. Rede: a recepção do socket só enfileira; o `Pump` roda no laço principal.
7. Entrada: argumentos (`--online= --name= --room= --deck=`) ou item de menu, a decidir pelo mantenedor.

## O04 — cliente online no App (10/12/2026)

<a id="o04-cliente"></a>

O mantenedor aprovou a entrada por argumentos ("pode fazer, não tem problema ser tudo por argumentos agora").

Entregue:
- `Joey.Online/OnlineConnection.cs`: socket com recepção em segundo plano para uma fila thread-safe, drenada pelo laço do App; envios serializados; trace opcional de cada mensagem.
- `Joey.App/Duel/OnlineDuelScreen.cs`: opções, tela de espera, início da partida a partir de `matchStarted`, laço por quadro (mensagens → `Pump(maxTicks: 1)` → envios) e aviso de fim.
- O espelho do `MatchClient` é o `duel` da tela. `StartDuelPresentation` recebe a fila já configurada pelo cliente, com o `AppActionPresentationGate` dentro do `HoldingGate` e sem `allowLabEdits`.
- Lados sem suposição de "humano = 0": `HotSeat`, `HumanSide` e `ViewPlayer`. A mão de cima, o hover, a distribuição inicial e o ataque já mirado usam `1 - ViewPlayer`. Os diálogos de descarte e de ritual e a escolha na mão do oponente seguem o lado humano.
- Toda jogada local espera `CanAct`: cliques, compra de turno, respostas automáticas (botão direito, avisos desligados) e a CPU local. Uma jogada fora disso enfileiraria atrás de um `settled` pendente e travaria o cliente.
- A compra do lado remoto segue o caminho da compra do replay (`TurnDrawFromOutside`): o banner de Draw espera a compra admitida.
- As jogadas remotas usam o gate normal, como as da CPU (Set, invocação, ativação, ataque). Inferido do código, sem medição: a cola de `AdvanceCpuDuel` (voo, golpe, ativação) só age quando a jogada deixa a fila ociosa, o caminho imediato antigo.
- Online ficam desligados o console de laboratório e o Reset do debug.
- A distribuição inicial continua começando pelo lado 0, também online no lado 1: não há evidência nativa de outra ordem.
- Efeito no modo replay-timing (`fixedViewPlayer = 1`, CPU no lado 1): antes, a mão de cima desenhava de novo o lado 1 e a do Joey (lado 0) não aparecia. Agora aparece em cima, como no Replay Mode. O JSON de tempos do `chainlink-replay.ydr` ficou idêntico byte a byte ao do commit anterior (09d5757).

Achado e corrigido no `DuelStateHash`. O .NET compartilha um enumerador único para todo array vazio do mesmo tipo (`SZGenericArrayEnumerator<T>`), e o hash entrava no `_index` dele (o `Rest` das `ActivationSteps` de uma carta à espera de escolha). Um servidor que já tinha rodado outras partidas calculava outro hash para o mesmo estado, e os dois clientes acusavam divergência, sempre numa ativação com escolha (Kunai with Chain, The Emperor's Holiday, Mystical Space Typhoon). O teste é o mesmo duelo reaplicado antes e depois de outros no mesmo processo. Agora um enumerador vazio do runtime entra no hash como vazio, com um check em `OnlineSnapshotChecks`. Pelo mesmo motivo, o hash ignora o `<>l__initialThreadId` dos iteradores gerados pelo compilador. Ele não apareceu nos 34 traces, mas guarda o id da thread, que difere entre o App e o servidor. O `online-local` não pegava o problema porque roda deck inicial, em sequência e sem essas cartas.

Validação:
- build;
- suíte C# (51772 checks);
- testes Python de `RE/tests` como no CI;
- `duel_smoke.sh 1 60` com logs idênticos aos do HEAD anterior, fora o caminho do DAT;
- `--check-console-startup`;
- no Xvfb local, com o servidor corrigido: 16 partidas App × `online-bot` (14 `--instant`, 2 Classic) com a CPU no assento do App, sem divergência e com o hash final igual ao do bot; 4 App × App com `online-watch` (o App também no lado 0), os três clientes com o mesmo hash;
- capturas do lobby, do lado 0 à espera do clique e do lado 1 com o turno remoto animado;
- W.O. ao derrubar o bot.

Não validado: cliques humanos online (diálogos, alvos, fusão), que ficam com o mantenedor. O aviso de fim é texto do App, sem equivalente nativo.

