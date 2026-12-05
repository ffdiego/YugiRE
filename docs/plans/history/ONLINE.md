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
