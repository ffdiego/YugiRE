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
- Linhas de base antes da troca da CPU, comparadas depois byte a byte: `scripts/duel_smoke.sh 1 60` (60/60, 949 ataques, logs idênticos) e hashes por passo das seeds 1–30 (idênticos).
- Admissão sem mutação: hash antes e depois de cada `Step` da CPU e de cada `SubmitDecision`, 30 seeds DAT: só a abertura de fusão muda o estado (5 de 5822 ações); 0 de 794 decisões.
- `OnlineMatchChecks` (12 checks, sem DAT): cobertura por reflexão dos produtores; nenhum intent de laboratório; round-trip JSON; fora de vez, recusado pela regra e mensagem de servidor vinda do cliente são rejeitados só ao remetente sem mudar o hash; jogada aceita gera `applied` + `settled`; ninguém age com a fila ocupada; seeds 1, 2, 3 e 1979 em processo iguais ao duelo direto (comandos executados sem origem, hash final, espelhos, vencedor). Suíte: 51420 checks; testes Python verdes.
- `online-local` com o DAT, seeds 1–60: 60/60 partidas iguais ao duelo direto do `--duel-headless` (comandos, hash final, vencedor, os dois espelhos), 25 s no total.

Inventário dos passos automáticos do App: só a compra de turno (`DuelPhaseScreen.cs`, para qualquer lado). Os outros ~45 pontos de chamada de produtor no App são entradas do jogador; migram para `Duel.Submit` em O04.

Limites: sem rede (O03). A comparação de comandos ignora a origem (o servidor admite como `Player`, a CPU direta como `Cpu`). Recusa da jogada local já admitida no espelho leva à dessincronização até existir resync (O05).
