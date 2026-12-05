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
