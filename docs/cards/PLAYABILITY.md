# Cobertura jogável — YugiRE

Métrica de cartas jogáveis no sandbox C#, não paridade com o executável original.

- **Trilogia:** 697/771 = 90.40%
- **Partial:** 22; **Verified:** 0 (trilogia).
A badge mostra Done+Verified e, separadamente, o número de Partial. C12 pode reduzir temporariamente a cobertura; o manifesto deve refletir suporte real.

## Por categoria

| Conjunto | Tipo | Total | Done | Partial | Pending | Verified | % Done+Verified |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Trilogia | Monster | 499 | 474 | 10 | 15 | 0 | 94.99% |
| Trilogia | Spell | 172 | 153 | 6 | 13 | 0 | 88.95% |
| Trilogia | Trap | 100 | 70 | 6 | 24 | 0 | 70.00% |

## Subtipos de monstros (classificação, não implementação)

| Subtipo | Trilogia |
| --- | ---: |
| Normal | 264 |
| Effect | 193 |
| Fusion | 34 |
| Ritual | 8 |
| ToReview | 0 |

## Como interpretar

- Os 771 recursos da união dos packs (todos presentes no Joey, o último jogo da trilogia) vêm do DAT original; a cobertura é medida só sobre eles, mas o índice versionado tem somente IDs, flags e categorias, nunca textos ou arquivos de jogo.
- Monster Normal/Effect/Fusion/Ritual são referências externas por nome exato ou normalizado; ToReview permanece explicitamente desconhecido.
- O status Done vem do manifesto de implementação jogável; classificação ou testes históricos não comprovam paridade.
- A infraestrutura genérica de invocação não significa que cada monstro esteja completo.
- Verified exige comparação do mesmo efeito com o jogo original, não só um teste C#.

### Fontes externas para subtipos

- https://github.com/omar39/yugioh-dataanalysis/blob/main/card_data.csv
- https://github.com/mahinb/yugioh-card-data-analysis/blob/main/card_data_small.csv
- https://github.com/maxDepa/YGOllama/tree/main/DataSet/Cards
- https://www.db.yugioh-card.com/yugiohdb/
- https://www.yugioh.com/cards
- https://ftp.yugipedia.com/wiki/
