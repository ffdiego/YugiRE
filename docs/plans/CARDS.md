# CARDS — detalhes dos itens

Estado atual de cada item, com mais detalhe que o [PLANS.md](../../PLANS.md). Os relatos (PR, CI, evidência, limitações) ficam em [history/CARDS.md](history/CARDS.md), sob o mesmo ID; novos relatos vão para lá, e este arquivo só muda quando o estado do item muda. Compactado em 04/12/2026 sem apagar texto: tudo o que saiu daqui está no histórico.

> **Política vigente (26/11/2026):** Joey.Cards imediatamente, DAT primeiro, sem novos testes por carta, sem documentação/callback individual obrigatório. C12.1 não bloqueia expansão. Duelos diferenciais orientam correções; preservar histórico de testes como consulta. Exigências antigas abaixo são históricas, não gates atuais.

## Histórico concluído (sem ID)

- [x] Manifest por resource ID com status e famílias de efeito, separado do registry legado de RE.
- [x] `RE/scripts/card_playability.py` lê `data.dat` com Joey.Coverage, filtra as 771 cartas dos três packs ou 350 de Joey, separa Monster/Spell/Trap e produz CSV/JSON/Markdown com porcentagens.
- [x] Executado no DAT original local: 771 registros nos packs, 350 apenas Joey. Snapshot de grupos e badges sem texto/arte original versionados.
- [x] Classificação dos 499 monstros por nomes públicos e aliases: 264 Normal, 193 Effect, 34 Fusion, 8 Ritual; 87 nomes antes não classificados resolvidos. Fonte não substitui validação da categoria do DAT.
- [x] Badge da trilogia e do Joey no README e relatório de porcentagens atualizados pelo GitHub Actions após edições do manifest.
- [x] 264 resource IDs Normal cobertos pela regra genérica em C# (invocação, tributos, set, ataque), com cenários sintéticos por ID e teste opcional com registros reais do DAT.
- [x] Magias de dano direto `P045` e cinco de recuperação de LP (338–341, 1315) em fluxo único de ativação da mão/set. Escopo: sandbox C#, sem correntes/negação nativa.
- [x] Zona FIELD, Sogen (Warrior, depois Beast-Warrior), seis magias por atributo e Forest, Wasteland, Mountain, Umi, Yami e Chorus of Sanctuary em `P036` (tabela por tipos, bônus negativos, regra por posição).
- [x] Família `OnFlip`: Man-Eater Bug, Morphing Jar, Penguin Soldier (601), Hane-Hane (540) e Morphing Jar #2 (1163) no sandbox.
- [x] Seletor genérico de cartas pelo efeito (`CardSelectionRules`) com UI raylib: P018 (Magician of Faith 427, Mask of Darkness 101), P006 (Sangan 47, Witch of the Black Forest 573), P164 (Mystic Tomato 1123, Giant Rat 1108, Shining Angel 1117 etc.), P168/P169, P165, P082/P088. **Não rotular P006/P164 como FLIP.**
- [x] Armadilhas e magias de destruição: Trap Hole/Torrential Tribute (P196/P038), Magic Cylinder/Negate Attack (P200/P192), Mirror Force (P201), Dark Hole/Raigeki (P037/P039), destruição por tipo (P092); fusão por receita para 31 resultados dos packs.

- [x] Lotes 6–14 integrados pelo [PR #62](https://github.com/ffdiego/YugiRE/pull/62), commit `97ec005`: Dream Clown, Bubonic Vermin, Greenkappa, Tornado Bird, Lady Assailant of Flames, Fire Sorcerer, The Immortal of Thunder e Dimensional Warrior Done no sandbox; Royal Command e Dark Necrofear Partial; Prohibition Pending. Baseline histórica: 383/771 e 119/350 Done+Verified, 9 Partial e 0 Verified. Consultar [consolidação](../../RE/docs/research/card-rules-consolidation-lotes-6-14.md), manifesto atual e `RE/scripts/completed/README.md` (05–10 ainda não coletados).

## C01 — Taxonomia de efeitos por texto local

<a id="c01"></a>

Status: `Concluído`. Taxonomia local concluída: 264 sem efeito, 433 fila/resposta, 72 revisão, duas candidatas triviais.

[Histórico](history/CARDS.md#c01--taxonomia-de-efeitos-por-texto-local)

## C02 — Lotes triviais por família

<a id="c02"></a>

Status: `Pronto`. Selecionar famílias independentes de risco baixo/médio (C18) com produtor na fila.

[Histórico](history/CARDS.md#c02--lotes-triviais-por-família)

## C03 — Monstros de efeito restantes (193 Effect)

<a id="c03"></a>

Status: `Parcial`. Priorizar gatilhos independentes com comandos disponíveis. Dano de batalha depende de A06/A07.

[Histórico](history/CARDS.md#c03--monstros-de-efeito-restantes-193-effect)

## C04 — Equipamentos `P025`

<a id="c04"></a>

Status: `Parcial`. Equipamentos P025 completos (C04.7, C04.8); resta migrar fluxos legados de mão (C12).

[Histórico](history/CARDS.md#c04--equipamentos-p025)

## C05 — Curas/danos adicionais em tabelas de efeitos

<a id="c05"></a>

Status: `Parcial`. Ampliar efeitos independentes de LP pela triagem C18; dano por armadilha e FLIP depende do gatilho na fila.

[Histórico](history/CARDS.md#c05--curasdanos-adicionais-em-tabelas-de-efeitos)

## C06 — Demais armadilhas e janelas de resposta/correntes

<a id="c06"></a>

Status: `Em andamento`. Armadilhas normais por classe (A10.2) e respostas a ataque (A10.3) janela genérica de eventos (A10.4) e escolhas com pausa (A10.5) eventos de invocação/Set (A10.6), recrutadores (A10.7), Ceasefire/Kunai (A10.8) e armadilhas normais oferecidas no turno do oponente (A10.9). Janela nativa investigada: evento registrado → gate `00597A00` (há carta ativável?) → uma pergunta → rearme para corrente. Unificação, etapas 1 e 2: Trap Hole, Torrential Tribute, Mirror Force, Magic Cylinder e Negate Attack como classes, e as janelas legadas de invocação e de ataque foram removidas. Corrente: perguntas e ordem nativas (`005BAFD0`/`005BAAB0`) e resolução do último elo para o primeiro. Os elos ficam virados no campo até resolver e só então vão ao cemitério. Os números de elo (V23) aparecem. Magias rápidas entram como elos: velocidade e subtipo vêm do DAT; `EventResponseSpell` responde da mão (posta face-up como elo) ou Set; primeira carta, Sebek's Blessing. A ativação na Main Phase de cartas com classe é o primeiro elo: o oponente pode encadear, e a carta vai ao cemitério depois de resolver. O MST e Offerings viraram classes com alvo na ativação (`.OnActivation()`), antes da pergunta de corrente. Efeitos de ignição de monstro viram elos (Hysteric Fairy, Amazon Archer). Respostas à ativação de magia (contra-ataque e Maryokutai) anulam o elo. As magias de alvo e de destruição em massa saíram do caminho legado (Change of Heart, Stop Defense, Block Attack, wipes); novos passos genéricos: controle, destruição na End Phase, efeito uma vez por turno. Cartas contínuas ficam face-up; ganchos de Standby no campo e no Cemitério (curadores, Sinister Serpent, Minor Goblin Official, Unfriendly Amazon). Cartas face-up proíbem ataques (Gravity Bind, Insect Barrier, Messenger of Peace); magias de mão viraram classes (Card Destruction, Graceful Charity, Confiscation, Delinquent Duo, Fusion Sage, The Forceful Sentry); gancho `OnDuelEvent` e evento de ganho de LP (Fire Princess, Mysterious Puppeteer); Toon World, Burning Land, Deal of Phantom; passo de pular a Standby (Solomon's Lawbook); Graceful Dice com passo `RollDie`; turno de invocação por monstro (Vengeful Bog Spirit); bônus contínuo `StatBonus` (Aqua Chorus, Insect Queen parcial). Feitos em 30/11: regras de campo com fonte (Jinzo, Royal Decree, Royal Command), Field Spells como classes, evento de compra (Appropriate, Solemn Wishes), Card of Safe Return e Time Machine (cartas do replay de correntes). Também em 30/11: gatilhos simultâneos formam corrente (LIFO, replay do mantenedor conferido), Mirror Wall, custo de ataque (Panther Warrior, Dark Elf, Toll, tributo da Insect Queen), banir do campo (Noblemen, V40), fichas (DAT 1920-1923) e a ficha de fim de turno da Insect Queen. Trava de invocação genérica (turno e regra de campo `CannotSummon`) com Scapegoat, Dark Magic Curtain, Multiply e Jam Breeding Machine; Toons (invocação especial da mão com Toon World, regras de ataque e destruição quando a Toon World sai); Crimson Sentry, Forgiving Maiden e Lady Panther; Skull Dice, Blind Destruction e Mask of Restrict (regra `CannotTribute`); Bombardment Beetle; Lord of D. (regra `ShieldTypeFromTargeting`), Premature Burial e Call of the Haunted (passo `EquipSelf`), Aqua Spirit e Garuda (gancho `OnEndPhase`), The Flute of Summoning Dragon e Chimera (passo `SpecialSummonAskingPosition`, janela V42). Monster Reborn como classe, escolhendo nos dois cemitérios (`ChooseFromBothGraveyards`). Mask of Brutality (manutenção na Standby) e Sword of Dragon's Soul (destruição no fim da Battle Phase) e Mask of the Accursed (`LinkedMonster` no campo), Ekibyo Drakmord e Nightmare's Steelcage (contagem de turnos `TurnsOf`, `StaysFaceUpAfterResolving`), Gearfried (evento `EquipmentAttached`) Dragonic Attack (parcial: falta tratar como Dragon), Imperial Order, Emperor's Holiday e Infinite Dismissal. Time Wizard (passo `CallCoinToss`), Snatch Steal e Dust Tornado (passo `SetFromHand`). Em 04/12: Eatgaboon e House of Adhesive Tape (base `SummonTrapHole`, com Trap Hole), Seven Tools of the Bandit, Horn of Heaven, Call of the Grave, Anti Raigeki e White Hole (base `NamedSpellAnswer`). Próximo: Fairy Guardian (exige saber quem mandou a carta ao cemitério); Mystic Probe, Metal Detector e World Suppression (precisam de negação de cartas contínuas/de campo pelo turno); pendente de decisão: janela nativa do Fusion Deck (Cyber-Stein).

Estado em 11/12/2026: Jam Defender (Armadilha Contínua oferecida de novo a cada ataque), Tailor of the Fickle e
Collected Power (`MoveEquipment`, `BoardView.EquipFits`, só Equip Spells; a CPU só usa quando ganha), Painful Choice
(`ChooseFromZone.Among`, `SendFromDeckToGraveyard`), Penguin Knight (`FromDeck`, `ReturnGraveyardToDeck`) e a trava de
posição do Spellbinding Circle. Depois, no mesmo dia: Kunai with Chain (janela de 3 opções, passo `ChooseOption`),
7 Completed, Magic-Arm Shield, Dark Spirit of the Silent, Light of Intervention (`FieldRule.MonstersCannotBeFaceDown`),
Chain Energy (`FieldRule.HandPlaysCostLifePoints`), Dimensionhole (`BanishUntilNextStandby`, zona retida), Mask of Dispel
(`LinkSelfToSpellTrap`), Soul Exchange (`AllowTributeOf`, tributo emprestado), Major Riot (evento
`MonsterReturnedToHand`, dlg 0xC7), Chain Destruction completa (qualquer lado; a CPU pesa o evento com
`CpuWantsToRespond`), Big Shield Gardna completa (passo `SpellShield`), a pergunta do Drill Bug (dlg 0x47) e Thunder Dragon
(efeito de monstro ativado da mão, `ActivatesFromHand`, passo `AddFirstFromDeck`) e Destruction Punch (janela de
declaração; a nativa vem no cálculo de dano) e Fairy's Hand Mirror (`ChainLinkView.OtherTargets`, passo
`RedirectPreviousLink`); Dimensional Warrior pela fila de batalha (`BanishesBattlersAfterDamage`). 731/771. Pendentes: Ultimate Offering
(Normal Summon dentro do efeito), Armored Glass (janela após equipar), Spirit Elimination
(consumidores do sinal nativo desconhecidos); Gust, Driving Snow e Fake
Trap aguardam observação nativa; as cartas de menu/revelação ficam por último.

[Histórico](history/CARDS.md#c06--demais-armadilhas-e-janelas-de-respostacorrentes)

## C07 — Gatilhos de cemitério/batalha e refinamento de FLIP

<a id="c07"></a>

Status: `Parcial`. Integrar gatilhos já implementados à fila em C12; novos efeitos depois.

[Histórico](history/CARDS.md#c07--gatilhos-de-cemitériobatalha-e-refinamento-de-flip)

## C08 — Ampliar Morphing Jar #2

<a id="c08"></a>

Status: `Pronto`. Fusion/Extra Deck, tokens, controle e seleção >5; depois de C12.

[Histórico](history/CARDS.md#c08--ampliar-morphing-jar-2)

## C09 — Rituais (`P269`)

<a id="c09"></a>

Status: `Parcial`. Revisar restrições, interações e efeito próprio de Relinquished após o gate C12.1. Produtores UI/CPU de Ritual já feitos pertencem a C09, não ao C12.

[Histórico](history/CARDS.md#c09--rituais-p269)

## C10 — Fusões restantes

<a id="c10"></a>

Status: `Pronto`. Confirmar migração das fusões existentes em C12; novos efeitos depois.

[Histórico](history/CARDS.md#c10--fusões-restantes)

## C11 — Casos emblemáticos

<a id="c11"></a>

Status: `Pronto`. Exodia, Relinquished, Destiny Board, Scapegoat e condições especiais; ampliação após C12.

[Histórico](history/CARDS.md#c11--casos-emblemáticos)

## C12 — Migrar famílias Done para a fila de ações

<a id="c12"></a>

Status: `Concluído` (29/11/2026). Nenhuma entrada direta, mutação legada de FLIP nem segunda fila de regras: `queuedDeckSearches`/`queuedEffectDecisions` apagadas (A10.13–A10.15); Demo.cs 1163 linhas. Caminhos restantes: produtores por catálogo de ID executados pela fila (FLIP, buscas por magia, resposta à invocação, rituais/fusões), a migrar para classes em A10.

[Histórico](history/CARDS.md#c12--migrar-famílias-done-para-a-fila-de-ações)

## C13 — Conferir os 264 Normal com o DAT real

<a id="c13"></a>

Status: `Concluído`. 264 Normal validados com DAT real.

[Histórico](history/CARDS.md#c13--conferir-os-264-normal-com-o-dat-real)

## C14 — Confirmar Sea Serpent `classCode=5` e testar P036 em duelo real

<a id="c14"></a>

Status: `Adiado`. Sea Serpent confirmado no DAT; comparação P036 em duelo nativo preservada, sob demanda.

[Histórico](history/CARDS.md#c14--confirmar-sea-serpent-classcode5-e-testar-p036-em-duelo-real)

## C15 — Fatias `Verified`

<a id="c15"></a>

Status: `Adiado`. Comparações por família e interações em duelos dirigidos após massa crítica; antecipar divergências materiais.

[Histórico](history/CARDS.md#c15--fatias-verified)

## C16 — Seletor de custo de invocação especial por banimento

<a id="c16"></a>

Status: `Parcial`. Comparar o seletor do tabuleiro com o original; efeitos pós-invocação restantes depois. Produtores UI/CPU/console já feitos pertencem a C16, não ao C12.

[Histórico](history/CARDS.md#c16--seletor-de-custo-de-invocação-especial-por-banimento)

## C17 — Controle de Dark Necrofear e Prohibition

<a id="c17"></a>

Status: `Aguardando evidência`. Dark Necrofear/Prohibition dependem de evidência; não implementar por aproximação.

[Histórico](history/CARDS.md#c17--controle-de-dark-necrofear-e-prohibition)

## C18 — Triagem de risco por slots de callback e mecânica

<a id="c18"></a>

Status: `Parcial`. Aplicar o cruzamento C01 local na revisão semântica por família.

[Histórico](history/CARDS.md#c18--triagem-de-risco-por-slots-de-callback-e-mecânica)
