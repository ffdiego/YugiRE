# CARDS — histórico dos itens

Relatos movidos sem alteração de [CARDS.md](../CARDS.md) em 04/12/2026. O estado atual de cada item fica lá.

## C01 — Taxonomia de efeitos por texto local

<a id="c01"></a>

Roteiro 14 executado com o DAT local em Fedora/.NET 10. O fingerprint e as 771 entradas conferem com `docs/cards/pack-index.json`. Rotas: 264 sem efeito aplicável, 433 com fila/resposta, 72 para revisão e duas candidatas triviais (uma de compra já Done e uma de cura Pending). A classificação serve para triagem, preserva os status do manifesto e mantém as descrições apenas no pipe privado. [Reprodução e limites](../../../RE/scripts/completed/README.md#14--c01-taxonomia-de-efeitos-pelo-dat-local).

## C02 — Lotes triviais por família

<a id="c02"></a>

Change of Heart (1027) usa a operação tipada de controle, preserva a ocorrência
e resolve o retorno na End Phase. O DAT local inclui monstros em qualquer posição.
Correntes e sobreposição de fontes de controle continuam fora deste escopo.

Após C12.1, usar a triagem de C01/C18 e confirmar a mecânica antes de implementar. Começar por famílias independentes de baixo/médio risco com primitivas já disponíveis; não criar nova DSL. Priorizar a candidata de cura Pending com C05 e revisar manualmente os casos sem rota conclusiva antes de ampliar o lote. Usar primitivos reutilizáveis na fila, cenários por família/ID e atualizar `CARDS.md` e o manifesto a cada entrega.
  C02.1: Eternal Rest (655/P092, Kaiba) usa o mesmo executor de wipe, filtro por vínculos vivos dos dois lados e destruição individual; testes mão/Set, identidade e equipamento múltiplo. [Contrato](../../../docs/cards/c02-eternal-rest.md). Done condicionado ao CI; nenhuma promoção Verified.
  C02.2: Fusion Sage (1040/P134, Joey), gasto por comando seguido de abertura de seleção Deck → Hand e reutilização do resolvedor de busca; dois IDs de Polymerization. [Contrato](../../../docs/cards/c02-fusion-sage.md). Done condicionado ao CI; sem Verified.
  C02.3: Giant Trunade (1080/P152, Joey) reaproveita lote S/T e ReturnToHandCommand, com gasto separado e preservação dos vínculos/identidade. [Contrato](../../../docs/cards/c02-giant-trunade.md). Done condicionado ao CI; sem Verified. Outras buscas (Last Will, Painful Choice, Thunder Dragon) não equivalem ao filtro simples de Fusion Sage; requerem gatilho, custo ou seleção múltipla.
  C02.4: Spiritualism (1539/P262, Joey) combina seleção adversária de S/T e retorno por ocorrência, preservando limpeza seletiva de Destiny Board. [Contrato](../../../docs/cards/c02-spiritualism.md). Done no sandbox sem correntes condicionado ao CI; imunidade à negação pendente de integração, não Verified.
  C02.5: Tribute to The Doomed (1023/P074, Joey/Kaiba) introduz seleção independente de custo e alvo, descarte por DiscardCommand, gasto e resolução condicionada aos dois resultados. [Contrato](../../../docs/cards/c02-tribute-to-the-doomed.md). Done no sandbox condicionado ao CI; console/UI/CPU, correntes e proteção nativa de alvo pendentes.
  C02.6: Thousand Knives (1211/P077, Joey/Kaiba) reutiliza resolução seletiva de Tribute, adicionando fonte condicional sem descarte, identidade Dark Magician 34/1210/2034 e alvo adversário. [Contrato](../../../docs/cards/c02-thousand-knives.md). Done condicionado ao CI; sem Verified.
  C02.7: Fissure (1001/P114, Yugi) reutiliza destruição unitária e seleciona pelo menor ATK calculado entre adversários face-up; único mínimo automático, empate exige escolha explícita. [Contrato](../../../docs/cards/c02-fissure.md). Done condicionado ao CI; empate/timing nativo pendentes no script 30, sem Verified.
  C02.8: Offerings to the Doomed (1451/P105, Joey) adiciona skip de Draw Phase por dono/turno, coalescido, independente da destruição e das compras por efeito; preserva Standby. [Contrato](../../../docs/cards/c02-offerings-to-the-doomed.md). Done condicionado ao CI; janela Quick-Play fora da Main própria e correntes pendentes de ACTIONS. Script 30 ampliado com 2 callbacks ausentes.
  C02.9: Final Destiny (1067/P144, Kaiba) exige cinco ocorrências distintas da mão; custo completo e gasto precedem snapshot não seletivo de monstros, S/T e FIELD, com limpeza vinculada única. [Contrato](../../../docs/cards/c02-final-destiny.md). Done condicionado ao CI; script 30 ampliado com dois callbacks ausentes no v3.
  C02.9: P123 (1015/1016/1075/1076/1082, Yugi/Kaiba) usa gasto e ATK/DEF temporário por ocorrência, Main/Battle ociosa, expiração na troca de turno. [Contrato](../../../docs/cards/c02-p123-temporary-stats.md). Done headless condicionado ao CI, sem Damage Step, correntes ou Verified.
  `python RE/scripts/card_effect_backlog.py scratch/card-taxonomy.json` resume Pending e Partial por rota e família usando o manifesto atual. Use `--pack joey` para filtrar o pack Joey. Exportações iniciais v1 que também rotulavam compra simples como busca são aceitas como compra.

### C02.10 — Card Destruction

Card Destruction (1221/P215) reutiliza o produtor comum de compra.
A resolução espera o gasto por ocorrência, depois enfileira cada
descarte. Só após os gates dos descartes conhece a quantidade de
compras de cada lado. O sandbox trata a reposição como um lote
para Exodia e decide deck-out antes de verificar as mãos completas.

DAT e catálogo confirmam o recurso no pack Yugi. SQLite v7 identifica
`005820A0` e `0058E1F0`, sem corpo indexado para esses dois endereços.
O estudo estático aponta descarte via `00575970` e compra via `00578B60`.
A guarda de Deck do ativador segue a regra pública. Ordem de compra,
deck-out e prioridades precisam de comparação nativa. A CPU usa
a ativação para encerrar o duelo por falta de Deck adversário.
[Regras e recorte](../../../CARDS.md#magias-lp-e-compra-na-fila-c12).
[PR #211](https://github.com/ffdiego/YugiRE/pull/211) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45830575650).

### C02.11 — Insect Barrier

Insect Barrier (1352, P007) usa o mesmo comando de ativação
contínua que Infinite Cards. Permanece na zona de magia
revelada e impede declarações diretas ou com alvo dos Insetos do
lado adversário. A fila revalida o impedimento na execução. O
efeito termina quando a fonte sai do campo ou deixa de estar
revelada. A CPU ativa a carta ao identificar um Inseto visível
do outro lado. O DAT confirma o recorte e `0056B7D0` no SQLite
v7 consulta 1352 no lado adversário e bloqueia o tipo dinâmico 10.
Mudanças de tipo, supressão e comparação dinâmica com Joey
seguem pendentes.
[Pesquisa de restrições de ataque](../../../RE/docs/research/card-static-sweep/04-regras-globais-e-continuacoes.jsonl).
[PR #221](https://github.com/ffdiego/YugiRE/pull/221) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45877885467).

### C02.12 — The Dark Door

The Dark Door (1538, P007) usa a ativação contínua da fila.
A primeira declaração da Battle Phase registra a ocorrência,
que pode continuar atacando se tiver usos restantes. Essa
marca persiste se o primeiro atacante deixar o campo e é
limpa para a próxima fase. O impedimento vale nos dois lados
enquanto ao menos uma cópia permanecer revelada.
`0056B7D0` e `005709F0` no SQLite v7 confirmam a verificação
da chave e o estudo estático localiza registro e limpeza em
`005A1FE7` e `005A3F97`. Testes C# cobrem duas cópias do
mesmo monstro, segundo ataque de Hayabusa, remoção de fontes
e a decisão da CPU. A saída do primeiro atacante, múltiplas
cópias e alterações da fonte durante a Battle Phase aguardam
comparação dinâmica com Joey.
[Pesquisa de restrições de ataque](../../../RE/docs/research/card-static-sweep/04-regras-globais-e-continuacoes.jsonl).
[PR #223](https://github.com/ffdiego/YugiRE/pull/223) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45879047129).

### C02.13 — Lote misto pela API de cartas (04/12/2026)

Onze cartas Done com a API existente mais um gancho novo:
Cannon Soldier (511), Catapult Turtle (88) e The Little Swordsman of Aile
(261) usam a base `TributeEffectMonster` (Tributo de 1 monstro próprio como
custo, sem limite por turno; a CPU só usa os dois primeiros para dano letal).
Cockroach Knight (478) volta ao topo do Deck ao chegar ao cemitério de
qualquer origem pelo novo gancho `CardBehavior.OnArrivedInGraveyard`, ligado
ao evento `CardSentToGraveyard` (que agora carrega a carta). Dragon Seeker
(499), Tainted Wisdom (161), Gravedigger Ghoul (1011, exige 2 monstros no
cemitério do oponente), The Cheerful Coffin (1025, 1 a 3 descartes),
Paralyzing Potion (1047, `EquipmentEffect.ExcludedType` e `Hinders`: a CPU
equipa o monstro mais forte do oponente), Ring of Destruction (939) e
Two-Pronged Attack (1005). O Revival Jam (1405) já tinha classe e ganhou
entrada no manifesto. Validado no console do Lab. Achado lateral: aceitar
uma armadilha com escolha de alvo na janela após a compra do oponente faz o
console rejeitar o `BeginStandbyPhaseCommand` (também com Deal of Phantom,
pré-existente; não investigado). Cobertura 635/771.

### C02.14 — Makiu, Acid Trap Hole e equipamentos que decaem (04/12/2026)

Seis cartas Done pela API de cartas, com dois passos novos. Makiu (1248)
escolhe na ativação um Summoned Skull ou Trovão próprio virado para cima e
destrói os monstros virados para cima do oponente com DEF ≤ ATK dele (leitura
estática de 0057B860/0058E850/00582210: só Main Phase 1); o passo
`SkipBattlePhase` faz o resto do turno valer como Main Phase 2. Acid Trap Hole
(684) vira 1 monstro em defesa face para baixo de qualquer lado sem ativar o
FLIP e o destrói com DEF ≤ 2000 ou o devolve face para baixo (0057AD50/005868A0;
DEF impressa; o caso especial dos IDs 461/1116 fica de fora). Dark-Piercing
Light (349) revela os monstros face para baixo do oponente com o FLIP, como
Swords of Revealing Light. Mushroom Man #2 (552) cobra 300 LP no Standby de
quem o controla e, no End Phase do controlador, oferece passá-lo ao oponente
por 500 LP. Germ Infection (1046) e Stim-Pack (1060) ganham
`EquipmentEffect.AttackPerStandby`: o passo `AdvanceEquipStandby` conta os
Standby do controlador do monstro na própria ligação do equipamento, então o
efeito some quando o equipamento sai. O `state` do console passou a mostrar
ATK/DEF dos monstros. Validado no console do Lab; testes C# e
`RE/scripts/duel_smoke.sh` 60/60. Cobertura 641/771.

### C02.15 — Waboku, Share the Pain, Goddess of Whim, Minar e Electric Snake (04/12/2026)

Cinco cartas Done. Waboku (1055) responde à declaração de ataque e liga o
passo novo `PreventBattleDamageThisTurn` (flag 0x16 nativa de 005897B0): o
lado não recebe dano de batalha no turno, e os monstros ainda são destruídos.
Share the Pain (1059) tributa um monstro próprio na ativação e o oponente
escolhe e tributa o dele na resolução (00581330/0057C660/005897E0). Goddess of
Whim (428) é ignição uma vez por turno com moeda: dobra ou reduz pela metade o
ATK até o fim do turno. Minar (533) e Electric Snake (462) usam a base
`DiscardedByOpponentTrigger` sobre `OnArrivedInGraveyard`, que agora recebe o
evento (`ctx.Arrival`). Correção de engine: gatilhos de chegada ao cemitério
levantados no meio de um efeito pausado ou de uma corrente aberta (o descarte
aleatório do Delinquent Duo) esperam o fim dela, como os gatilhos de cartas
face-up; antes o Electric Snake tentava comprar com a escolha do Duo pendente.
Validado no console do Lab; testes C# e `RE/scripts/duel_smoke.sh` 60/60. A partir
daqui a cobertura é medida só sobre as 771 cartas. Cobertura 646/771.

### C02.16 — Barrel Dragon, Crass Clown, Yado Karu e Robbin' Goblin (04/12/2026)

Quatro cartas Done. Barrel Dragon (742) escolhe o alvo na ativação e lança
três moedas pelo passo novo `TossCoins` (banco E1 de 005871A0; duas caras
destroem). Crass Clown (94) usa o gancho novo `OnChangedToAttack`, ligado ao
evento `MonsterChangedToAttack` (mudança manual de defesa virada para cima
para ataque), e devolve um monstro do oponente à mão. Yado Karu (496) pergunta
e põe cartas da mão no fundo do Deck na ordem escolhida; a CPU nunca usa, como
no nativo (00585B10). Robbin' Goblin (1045) descarta uma carta aleatória do
oponente a cada dano de batalha (005842E0). Validado no console do Lab; testes
C# e `RE/scripts/duel_smoke.sh` 60/60. Cobertura 650/771.

### C02.17 — Blast Juggler, Invader of the Throne, Darkness Approaches e Monster Recovery (04/12/2026)

Quatro cartas Done. Blast Juggler (416) pergunta no Standby do dono e, aceito,
escolhe 2 monstros virados para cima com ATK ≤ 1000, tributa a si mesmo e os
destrói (0057F810/005853B0/0057CB50). Invader of the Throne (640) troca o
controle com um monstro do oponente fora da Battle Phase (`BoardView.IsBattlePhase`
novo; 0057FAC0/00586330). Darkness Approaches (1072) descarta 2 como custo e
vira um monstro face para baixo na posição atual. Monster Recovery (1316) usa o
passo novo `ReturnHandToDeck` (conta a mão) para devolver monstro e mão ao Deck,
embaralhar e comprar o mesmo número. Validado no console do Lab; testes C# e
`RE/scripts/duel_smoke.sh` 60/60. Cobertura 654/771.

### C02.18 — Ameba e Griggle (04/12/2026)

Duas cartas Done com o evento novo `MonsterControlChanged`, levantado por toda
troca de controle (lado novo, lado anterior e dono), e o gancho
`OnControlChanged`. Base `ControlShiftTrigger`: dispara quando o dono perde o
monstro virado para cima para o oponente; Ameba (483) causa 2000 ao novo
controlador e Griggle (546) dá 3000 LP ao dono. Não há callback nativo
catalogado; "uma vez enquanto virado para cima" é aproximado. Validado no
console do Lab com Change of Heart; testes C# e `RE/scripts/duel_smoke.sh` 60/60.
Cobertura 656/771.

### C02.19 — Kazejin, Suijin, Sanga, Mesmeric Control e The Unhappy Maiden (04/12/2026)

Cinco cartas Done. A janela de ataque agora oferece também efeitos de monstros
virados para cima do defensor (interface `IAttackResponse`, base
`AttackedMonsterEffect`, com `OnceWhileOnField`). Kazejin (371), Suijin (372) e
Sanga of the Thunder (370) zeram o ATK do atacante até o fim do turno, uma vez
enquanto estão no campo (nativo 00585310/0057F6F0, opcode 0x3A). Mesmeric
Control (970) usa o passo novo `LockPositionsThroughNextTurn` (nativo 00588380 →
00579790); o bloqueio também impede Flip Summon, o que é inferido. The Unhappy
Maiden (1044) usa o passo novo `EndBattlePhase` quando vai ao Cemitério por
batalha (nativo 0058CFA0, opcode 0x37). Validado no console do Lab; testes C# e
`RE/scripts/duel_smoke.sh` 60/60. Cobertura 661/771.

### C02.20 — Elegant Egotist, Harpie Lady Sisters, Electric Lizard, Steel Scorpion, Dreamsprite e Maha Vailo (04/12/2026)

Seis cartas Done. Elegant Egotist (317) invoca Harpie Lady, Cyber Harpie ou
Harpie Lady Sisters (62) da mão ou do Deck com uma Harpie Lady no campo (nativo
005846B0/0057F640); o menu nativo mão/Deck não é desenhado. Electric Lizard
(609) usa o passo novo `BarAttackNextTurn` e Steel Scorpion (393) usa
`DestroyAtEndOfTurn.TurnsLater`, ambos pelo gancho `OnAttacked`. Dreamsprite
(1522) é um `AttackedMonsterEffect` que redireciona o ataque (nativo 0058D970).
Maha Vailo (492) soma 500 por equipamento via `StatTarget.EquipCount`. Validado
no console do Lab; testes C# e `RE/scripts/duel_smoke.sh` 60/60. Cobertura 667/771.

### C02.21 — Jirai Gumo, Castle of Dark Illusions e Pumpking (04/12/2026)

Três cartas Done. Jirai Gumo (366) usa o gancho novo
`MonsterCard.OnDeclaringAttack`, executado junto dos custos de ataque: chamada
de moeda; se errar, o controlador perde metade dos LP e o ataque segue.
`Overrides` agora reconhece ganchos declarados em subclasses de `CardBehavior`.
Castle of Dark Illusions (82, nativo 00584040) e Pumpking (98) usam contadores
por carta (`AddCounter`, `CounterModifier`, `FieldMonster`/`StatTarget.Counters`):
bônus contínuo de 200 (Zumbis) e 100 (Pumpking) por contador, até quatro Standby
Phases. Validado no console do Lab; testes C# e `RE/scripts/duel_smoke.sh` 60/60.
Cobertura 670/771.

### C02.22 — Total Defense Shogun (04/12/2026)

Total Defense Shogun (796) Done com duas propriedades novas de `MonsterCard`:
`SummonedInDefense` (Normal ou Flip Summon em Defesa virado para cima) e
`AttacksFromDefense` (`Duel.BlockedByDefense` substitui o teste de posição nas
verificações de ataque, inclusive na recusa da interface). A batalha usa o ATK.
Sem callback nativo catalogado. Validado no console do Lab; testes C# e
`RE/scripts/duel_smoke.sh` 60/60. Cobertura 671/771.

### C02.23 — Red-Moon Baby (04/12/2026)

Red-Moon Baby (1340) Done com o gancho novo
`MonsterCard.OnBattleVictimAtBattlePhaseEnd`: o motor guarda as vítimas de
batalha do turno e, ao sair da Battle Phase, oferece a Special Summon da vítima
no Cemitério para o lado do Baby, se ele ainda estiver virado para cima no campo
(nativo 0058F9F0/00582890). Validado no console do Lab; testes C# e
`RE/scripts/duel_smoke.sh` 60/60. Cobertura 672/771.

### C02.24 — Kuriboh, Rocket Warrior e Exodia (04/12/2026)

Três parciais/pendentes fechados. Kuriboh (57 e a reimpressão 1901) agora também
é oferecido contra ataque direto, no mesmo ponto (antes do 043); recusado, o dano
e os efeitos de dano seguem. Rocket Warrior (1231): o corte de 500 de ATK vira
modificador até o fim do turno, aplicado no cálculo da batalha
(`AttackCutModifier` evita contar duas vezes na prévia da CPU). Exodia the
Forbidden One (20) entra no manifesto: a vitória já era regra do motor
(`ExodiaRules`) e o replay exodia fecha em Match. Os 8 replays: 7 Match e
relinquished Inconclusive em 987, como antes. Testes C# e
`RE/scripts/duel_smoke.sh` 60/60. Cobertura 676/771.

### C02.25 — Gate Guardian e Valkyrion (04/12/2026)

Invocação especial por tributos nomeados: `MonsterCard.SpecialSummonTributes`
lista os monstros exigidos; a invocação usa o caminho dos Toons (escolha de
tributos sem gastar a Normal Summon, depois a janela de posição).
`PrepareNormalPlacementCommand.MoreTributes` admite o terceiro tributo; App e CPU
perguntam ao `Duel.SummonTributesFor` (antes usavam só o nível, o que também
ignorava The Fiend Megacyber); a CPU usa `NamedTributeZones`. Gate Guardian
(373) Done. Valkyrion (845) Partial: o segundo efeito (tributar-se e trazer
Alpha, Beta e Gamma do Cemitério, nativo 005877E0) está feito, mas tributos da
mão ainda não. Console aceita três tributos. Replays sem mudança (7 Match,
relinquished 987); testes C# e `RE/scripts/duel_smoke.sh` 60/60. Cobertura 677/771.

### C02.26 — Magical Labyrinth e Wall Shadow (04/12/2026)

`EquipmentEffect.RequiredCard` restringe a Magical Labyrinth (651) ao Labyrinth
Wall (365). `SpellCard.ActivatesAgainWhileFaceUp` deixa uma magia de
equipamento virada para cima ser ativada de novo na Main Phase (nativo 00586500,
disponibilidade 0057FB70): o custo tributa o Labyrinth Wall equipado (00594780,
que leva o equipamento junto) e o efeito invoca Wall Shadow (368) do Deck com a
janela de posição. O link reativado é marcado para não cair na regra de
"equipamento destruído na corrente não faz nada". No App, clicar na magia
virada tenta essa ativação antes da escolha de equipamento. Ambos Done, validados
no console do Lab; testes C# e `RE/scripts/duel_smoke.sh` 60/60.

### C02.27 — Metalmorph, Metalzoa e Red-Eyes Black Metal Dragon (04/12/2026)

Metalmorph (657) é uma armadilha de equipamento: ativada do campo, escolhe um
monstro virado para cima (nativo 00584500/0057A470) e fica ligada a ele com
+300/+300. Um vínculo `EquipSelfTo` de carta com definição em `EquipmentEffects`
agora soma atributos e conta como equipamento (Maha Vailo). Novo gancho
`CardBehavior.EquippedAttackerBonus`: ao atacar um monstro, o equipado ganha
metade do ATK atual do alvo. `TrapCard.ActivatesAgainWhileFaceUp` vale também
para armadilhas não contínuas: equipada em Zoa ou Red-Eyes B. Dragon, a
Metalmorph é ativada de novo (0057F360), tributa o monstro e invoca Metalzoa
(391) ou Red-Eyes Black Metal Dragon (741) do Deck, embaralhando-o. Todos Done,
validados no console do Lab; testes C#, `RE/scripts/duel_smoke.sh` 60/60 e
replays sem mudança (7 Match, relinquished 987).

### C02.28 — Cocoon of Evolution e as mariposas (04/12/2026)

`EquipmentEffect.MonsterAsEquip` deixa um monstro da mão ser ativado como
magia de equipamento (`Duel.IsQueuedEquipCard`); no App ele entra no ciclo de
ações da mão com o cursor Activate. Cocoon of Evolution (71) só vai na Petit
Moth (277) e troca o ATK/DEF dela pelos seus (`SetsOwnStats`). Os vínculos de
equipamento guardam o turno (`Equipment.Turn`, `FieldSpellTrap.EquippedTo` /
`EquippedTurn`), e `MonsterCard.AcceptsNamedTribute` filtra tributos nomeados:
Larvae Moth, Great Moth e Perfectly Ultimate Great Moth (55, 56, 66) exigem a
Petit Moth com o casulo há 2, 4 ou 6 turnos do controlador (nativo 00579A00).
Done, validados no console do Lab; testes C#, `RE/scripts/duel_smoke.sh` 60/60 e
replays sem mudança.

### C02.29 — Curse of Fiend (04/12/2026)

Curse of Fiend (1064): todos os monstros trocam de posição, primeiro os do
jogador que ativou (nativo 00589860). Monstros virados para baixo em Defesa
ficam virados para cima em Ataque com o efeito FLIP ativado, e as posições
ficam travadas no turno (`FlipFaceUpAttack.LocksForTurn`, como o já existente
`ChangePosition.LocksForTurn`). Done, validado no console do Lab; testes C#,
`RE/scripts/duel_smoke.sh` 60/60 e replays sem mudança.

### C02.30 — Família do Umi (04/12/2026)

Novos ganchos genéricos: `MonsterCard.UnaffectedBySpells` (Magias não escolhem
o monstro e seus passos sobre ele não fazem nada; `FieldMonster.UnaffectedBySpells`),
`MonsterCard.CannotBeAttacked` e `CardBehavior.PreventsBattleDamageToController`
(somado ao `BattleDamagePrevented` do Waboku). `BoardView.FieldIsActive` lê o
campo ativo. The Legendary Fisherman (1326) e Deepsea Warrior (1329) ficam
imunes a Magias com Umi (nativo 0056C460); o Fisherman também não pode ser
atacado (0056BD80). Tornado Wall (1423) exige Umi, zera o dano de batalha do
controlador (o nativo 005B8210 só zera dano de batalha) e é destruída quando o
Umi vai ao Cemitério. Done, validados no console do Lab; testes C#,
`RE/scripts/duel_smoke.sh` 60/60 e replays sem mudança.

### C02.31 — Anti-Spell Fragrance e Gamble (04/12/2026)

Nova regra de campo `FieldRule.SpellsMustBeSetFirst`: com Anti-Spell Fragrance
(1180) virada para cima, Magias não são ativadas da mão (`HandSpellZone`) e uma
Magia Setada só ativa a partir do turno seguinte (`SetSpellReady`), em todas as
portas de ativação. Novo passo `SkipNextTurn`: Gamble (1303) exige mão do
oponente ≥ 6 e a própria ≤ 2; acerto na moeda compra até 5, erro pula o próximo
turno do controlador (nativo 00582370 / 0058ED20). Done, validados no console
do Lab; testes C#, `RE/scripts/duel_smoke.sh` 60/60 e replays sem mudança.

### C02.32 — Ancient Lamp, Kycoo the Ghost Destroyer e Gilasaurus (04/12/2026)

Novo gancho `MonsterCard.LetsSpecialSummonFromHand`: com Ancient Lamp (1243)
virada para cima em qualquer lado, La Jinn é Invocado por Invocação-Especial da
mão pela rota dos Toons (nativo 005AAE00/005699C0). O redirecionamento do ataque
contra a Lamp virada para baixo leva o ataque a um monstro do próprio atacante,
batalha que o motor ainda não suporta: Partial. Novo gancho
`EffectMonster.OnBattleDamageInflicted` (o `DamageCommand` de batalha carrega o
monstro que causou o dano, nativo 00578540): Kycoo (1511) remove até 2 monstros
do Cemitério do oponente; a nova regra `CannotBanishFromGraveyards` (00570BB0)
bloqueia Gravedigger Ghoul, Soul Release, Skull Lair, Bazoo e as invocações por
banimento do Cemitério do oponente. Gilasaurus (1520): após a Invocação-Normal o
controlador pode tratá-la como Especial e o oponente revive 1 monstro do próprio
Cemitério (00590870); a CPU não usa. Validados no console do Lab; testes C#,
`RE/scripts/duel_smoke.sh` 60/60 e replays sem mudança.

## C03 — Monstros de efeito restantes (193 Effect)

<a id="c03"></a>

Além dos já feitos (FLIP, P006, P164 etc.), cobrir gatilhos de campo/cemitério/batalha, efeitos contínuos e de invocação. Agrupar por mecânica, não por ID. Para Joey, priorizar os 109 Effect do pack. Fatia de intenções de dano de batalha P019/P023/P078/P239/P120 em [contrato C03](../../../docs/cards/c03-battle-damage-effects.md), sem mutação nem promoção de cobertura. Integrar após evento de dano de batalha na fila A02/A06; P239/P120 exigem seleção e comandos adicionais.

### C03.1 — Atributos por contagem

Dez monstros recebem modificadores consultados no estado corrente do
duelo enfileirado. Os produtores de invocação, ataque, revelação e
remoção continuam donos dos movimentos. O piloto admite os dez
como combatentes ou espectadores passivos e usa os atributos
calculados ao resolver dano. O App consome as mesmas consultas
para os valores do campo e a CPU as usa para escolher ataques.

DAT e SQLite v7 conferidos. `0056DD30` consulta `00569AE0` para
pares no mesmo lado, `00569B00` para os IDs de Harpie Lady nos dois
lados, `00569BF0` para tipos face-up e as zonas de mão/cemitério para
os demais contadores. O sandbox interpreta tipo como classe do DAT
porque alteração dinâmica de tipo segue pendente. C# testa ambos
lados, filtro face-up, grupo correto e valor no dano pela fila.
A cobertura aumenta em 10 Done. A comparação dinâmica segue pendente.
[Cartas e fórmulas](../../../CARDS.md#atributos-por-contagem-c03).
[PR #210](https://github.com/ffdiego/YugiRE/pull/210) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45829629992).

### C03.2 — White Magical Hat

P019 aumenta a cobertura em 1 Done. O produtor comum de combate
emite o dano, aguarda o gate e agenda a escolha aleatória por
ocorrência. A fila usa o RNG do duelo e o comando de descarte
existente. O App e a CPU usam a declaração de ataque compartilhada.
[Contrato e limites](../../cards/c03-battle-damage-effects.md#c032--white-magical-hat).
[PR #213](https://github.com/ffdiego/YugiRE/pull/213) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45832234060).

### C03.3 — Princess of Tsurugi

Princess of Tsurugi (265/P044) entra na fila em Flip Summon e
revelação em batalha. `00584E60` chama `0056A320` com contagem
adversária que percorre slots 5–10, incluindo FIELD e cartas Set.
No sandbox, a resolução usa a contagem corrente, emite um
comando de dano quando há cartas elegíveis e espera seu gate
antes da remoção de batalha. A CPU considera o dano ao decidir
virar a carta. A regra de supressão de Royal Command é compartilhada.

O DAT confirma 500 por carta. Os testes C# cobrem ambos os lados,
S/T baixada e FIELD adversários, exclusão das próprias S/T, campo
vazio, dano de batalha antes do FLIP, dano letal e supressão. Compatibilidade
com configurações de batalha ainda legadas e comparação dinâmica
seguem pendentes.
[Estudo de P044](../../../RE/docs/research/card-static-sweep/01-lp-destruicao-respostas.jsonl).
[PR #214](https://github.com/ffdiego/YugiRE/pull/214) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45833101536).

### C03.4 — Ganhos de LP na Standby

Spirit of the Breeze (1437), Dancing Fairy (1438), Cure Mermaid
(1441) e Marie the Fallen One (1446) entram como 4 Done do pack
Joey. O DAT confirma zona, pose e valor. A fila emite uma cura por
ocorrência elegível do jogador ativo após o gate da compra normal
e os retornos atrasados de Standby. A fase ocorre também quando
Offerings to the Doomed pula a compra.

O estudo estático localiza os ramos de campo em `005A627D`,
`005A637D` e `005A647E`. `005A6530` no SQLite v7 confirma a
varredura do cemitério e o ganho de 200 por Marie elegível. O
sandbox resolve campo por família e slot crescente e depois
cemitério. A ordem entre cópias e supressão por Prohibition
permanecem pendentes. Os testes não promovem nenhuma carta a Verified.
[Pesquisa de Standby](../../../RE/docs/research/card-static-sweep/09-efeitos-fora-da-tabela.jsonl).
[PR #215](https://github.com/ffdiego/YugiRE/pull/215) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45833952772).

### C03.5 — Posição de Dark Zebra na Standby

Dark Zebra (1113) reutiliza a continuação da Standby. O comando
revalida turno, ocorrência, pose e a contagem de monstros do lado
ativo. Força defesa se necessário e trava a posição até o próximo
turno do controlador, inclusive quando já estava em defesa.
`005A6120` no SQLite v7 confirma o filtro por `00569790`, a
contagem `00569D50` e o registro `0x11`. Os testes C# cobrem
ambos os lados, gate, Set, companhia e expiração. Supressão
nativa e comparação dinâmica seguem pendentes.
[Pesquisa de posição e fase](../../../RE/docs/research/card-static-sweep/11-ataque-invocacao-e-fases.jsonl).
[PR #216](https://github.com/ffdiego/YugiRE/pull/216) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45874384265).

### C03.6 — Retorno de The Wicked Worm Beast no fim do turno

The Wicked Worm Beast (22) retorna à mão por ocorrência, em ordem
de slots, no fim do turno de seu controlador. Cada retorno usa a
limpeza de equipamentos da fila. O descarte por excesso de mão
é oferecido depois de concluir os retornos e os gates. O DAT
confirma a fase e o destino e `005A4480` no SQLite v7 chama
`00569790` para exigir a carta revelada e `005779D0` para
encaminhar o retorno. A posição em relação ao descarte e à
resolução de outras cartas de fim de turno ainda é política do
sandbox. Supressão nativa e controle trocado aguardam validação.
[Pesquisa de retorno e fase](../../../RE/docs/research/card-static-sweep/11-ataque-invocacao-e-fases.jsonl).

### C03.7 — Modificadores do cálculo de dano

Kinetic Soldier (1253) acrescenta 2.000 aos atributos durante o
cálculo de dano contra Warrior, nos dois papéis do combate.
O bônus usa o acumulador de atributos só para esse cálculo.
Mad Sword Beast (1341) causa a diferença positiva como dano de
batalha ao atacar defesa. O comando de dano precede o FLIP quando
o defensor é revelado no combate. A CPU usa o cálculo do Kinetic
contra alvos visíveis e preserva sua estimativa para alvos ocultos.
O DAT local e as VAs `005B7C50` e `005B8210` do SQLite v7
sustentam as regras. Composição com Reverse Trap e efeitos fora
da batalha admitida pela fila seguem pendentes. Comparação
dinâmica com Joey pendente.
[Pesquisa do cálculo de dano](../../../RE/docs/research/card-static-sweep/09-efeitos-fora-da-tabela.jsonl).
[PR #220](https://github.com/ffdiego/YugiRE/pull/220) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45877151923).

### C03.8 — Segundo ataque de Hayabusa Knight

Hayabusa Knight (1336) pode declarar dois ataques em cada Battle
Phase. Os produtores direto e com alvo usam a mesma contagem.
O DAT confirma o limite e `0056C180` no SQLite v7 consome
`0x200` antes de gravar o uso geral de ataque. O sandbox conta
na declaração, inclusive quando Magic Cylinder responde.
A segunda declaração usa a fila nas configurações admitidas.
A CPU segue para outro ataque ou encerra a fase caso o segundo
ataque exija uma configuração ainda fora da fila.
Reset após mudança de controle e instante nativo em ataques
interrompidos aguardam comparação dinâmica.
[Pesquisa de uso por batalha](../../../RE/docs/research/card-static-sweep/09-efeitos-fora-da-tabela.jsonl).
[PR #222](https://github.com/ffdiego/YugiRE/pull/222) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45878520337).

### C03.9 — Insect Soldiers of the Sky

Insect Soldiers of the Sky (477) ganha 1.000 de ATK apenas no
cálculo de dano ao atacar WIND. Reutiliza os atributos de
batalha de Kinetic Soldier, com bônus só no ATK do atacante.
O DAT confirma o recorte e `005B7C50` no SQLite v7 lê o
atributo 6 do defensor e soma 1.000 ao ATK. A CPU pode usar o
bônus contra alvos visíveis. Testes C# cobrem adversário
revelado, defesa oculta, outro atributo e a carta sendo atacada.
Inversão de modificadores e mudança de atributo seguem fora
do recorte. Comparação dinâmica com Joey pendente.
[Pesquisa de atributos de batalha](../../../RE/docs/research/card-static-sweep/11-ataque-invocacao-e-fases.jsonl).
[PR #224](https://github.com/ffdiego/YugiRE/pull/224) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45879438477).

### C03.10 — Perda de ATK de Zombyra the Dark

Zombyra the Dark (1523) tem a proibição de ataque direto na
admissão. Se destruir por batalha e permanecer em campo, um
comando separado reduz o ATK em 200 depois de a ocorrência
derrotada chegar ao cemitério. A redução acumula entre turnos
e termina quando Zombyra deixa o campo. O DAT confirma as
regras e o SQLite v7 contém a guarda em `0056B7D0` e a
contribuição de −200 em `0056DD30`. A cardinalidade, o reset
ao deixar o campo e a ordem exata com outros modificadores
seguem pendentes de comparação dinâmica com Joey.
[Pesquisa de atributos de batalha](../../../RE/docs/research/card-static-sweep/11-ataque-invocacao-e-fases.jsonl).
[PR #226](https://github.com/ffdiego/YugiRE/pull/226) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45880591858).

### C03.11 — Modificadores de Slate Warrior

Slate Warrior (1254/P166) ganha 500 de ATK e DEF no Flip
Summon ou na revelação em batalha admitida. A fila resolve
o FLIP depois de calcular o dano. Quando Slate é destruído
em batalha, o sobrevivente perde 500 de ATK e DEF, inclusive
quando não ocorreu FLIP. Os modificadores acumulam por
ocorrência no campo e terminam quando o monstro sai.
O DAT e os ramos de `0056DD30` no SQLite v7 indicam os deltas.
O catálogo aponta `0058AFE0` para P166, sem corpo nas tabelas
consultadas. A janela nativa, revelação por efeito externo e
os casos de reinversão de atributos seguem pendentes.
[Pesquisa de efeitos compostos](../../../RE/docs/research/card-static-sweep/08-efeitos-compostos-e-eventos.jsonl).
[PR #227](https://github.com/ffdiego/YugiRE/pull/227) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45881159153).

### C03.12 — Autodestruição após Normal Summon

Boar Soldier (1118) e Nuvia the Wicked (1413) compartilham a
autodestruição por comando após a colocação revelada. Se houver
uma resposta de invocação, a autodestruição segue depois dela
caso a ocorrência ainda esteja no campo. Essa ordem é a política
do sandbox. Set e Flip Summon preservam a carta e a CPU prefere
Set. Boar perde 1.000 ATK se qualquer zona adversária estiver
ocupada e a fila exige Flip Summon para ele permanecer no campo.
Nuvia perde 200 ATK por zona adversária ocupada e pode ser
invocada por efeito. A regra considera cartas viradas para baixo
porque `00569D50` conta zonas preenchidas em `0056DD30`.
`005ABD00` encaminha os dois IDs para a mesma rotina de
destruição. A exigência de Flip Summon segue o DAT local.
A ordem nativa da resposta e as restrições em todos os
procedimentos do Joey aguardam comparação dinâmica.
[Pesquisa de invocação e atributos](../../../RE/docs/research/card-static-sweep/11-ataque-invocacao-e-fases.jsonl).
[Pesquisa de Nuvia](../../../RE/docs/research/card-static-sweep/10-efeitos-sem-registro.jsonl).
[PR #228](https://github.com/ffdiego/YugiRE/pull/228) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45911333190).

### C03.13 — Posição de Goblin Attack Force no fim da Battle Phase

Goblin Attack Force (1344) entra em defesa no encerramento da
Battle Phase se tiver declarado um ataque. Cada ocorrência se
move por comando e aguarda o gate antes da Main Phase 2. O
atalho End Turn também conclui essa etapa antes dos efeitos
da End Phase. A trava manual dura até o fim do próximo turno
do controlador e é removida quando o monstro deixa o campo.
`0056AF90` e `0056B5A0` no SQLite v7 dão evidência do histórico
e da trava. O DAT fixa as fases. A declaração negada contar
como ataque é política do sandbox. A sequência exata, o
tratamento de supressão e a troca de controle aguardam
comparação dinâmica.
[Pesquisa de uso por batalha](../../../RE/docs/research/card-static-sweep/09-efeitos-fora-da-tabela.jsonl).
[PR #229](https://github.com/ffdiego/YugiRE/pull/229) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45911763813).

### C03.14 — Posição por FLIP de Bite Shoes

Bite Shoes (1330/P240) reutiliza o seletor por ocorrência no
Flip Summon e na revelação em batalha admitida. A escolha exige
um monstro revelado e permite os dois lados. O comando alterna
a posição mantendo a carta visível. A mudança por efeito
preserva o uso manual de mudança de posição. Em batalha, ela
ocorre depois do cálculo e preserva a remoção já marcada.
O DAT fixa os alvos e o estudo de `0058F7E0` descreve a
revalidação e chamada de `005751E0`. O wrapper `005751E0`
consta no SQLite v7. Alvo marcado, revelações por efeitos
externos e gatilhos de posição forçada aguardam validação ou
integração. Nenhuma comparação dinâmica foi realizada.
[Pesquisa de FLIPs de campo](../../../RE/docs/research/card-static-sweep/05-janelas-invocacao-batalha.jsonl).
[PR #230](https://github.com/ffdiego/YugiRE/pull/230) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45912243443).

### C03.15 — Restrições de ataque ligadas de P098

Dark-Eyes Illusionist (729) escolhe um monstro de qualquer lado
no FLIP. Invitation to a Dark Sleep (1332) escolhe um adversário
no Normal ou Flip Summon, inclusive sob Royal Command. O vínculo
usa duas ocorrências e é eliminado se uma delas sair do campo.
Invitation também depende da fonte revelada. A fila revalida antes
da declaração. O App reaproveita o seletor e o texto de alvo
adversário. Special Summon não abre escolha para Invitation.

O DAT distingue gatilhos e duração. `0056B7D0` consulta ambos os
IDs e `0056D790` conta as associações aplicáveis no SQLite v7.
O catálogo lista `00586EF0` como primário de P098, sem corpo nas
tabelas consultadas. A ordem com a resposta de invocação, a
escolha de alvo oculto e a duração quando a fonte é ocultada
seguem as políticas do sandbox e aguardam comparação dinâmica.
[Pesquisa de vínculos](../../../RE/docs/research/card-static-sweep/02-zonas-e-modificadores.jsonl).
[PR #231](https://github.com/ffdiego/YugiRE/pull/231) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45912879637).

## C04 — Equipamentos `P025`

<a id="c04"></a>

Expandir `EquipmentRules`/`Duel` por famílias de filtros e bônus, além dos três recursos modelados (Legendary Sword, Beast Fangs, Sword of Dark Destruction). O perfil `P025` tem 41 callbacks catalogados; **não assumir** que os 41 tenham a mesma regra. Fatia de 18 IDs dos packs com bônus fixos implementada no fluxo de mão existente; ver [contrato C04](../../../docs/cards/c04-fixed-equipment.md). Testes C# aprovados. Set e fila: fatia C04.2 com EquipCommand, 21 IDs fixos e 3 dinâmicos no sandbox opt-in, sem novo caminho legado. C04.4: 21 fixos Done no escopo sandbox após CI de ciclo completo mão/Set, ambos lados e quatro saídas; seleção por ocorrência. C04.5: três dinâmicos Done no escopo sandbox após CI, composição e ciclo de vida; [contrato](../../../docs/cards/c04-dynamic-equipment-lifecycle.md). [Ciclo fixo](../../../docs/cards/c04-fixed-equipment-lifecycle.md). UI/CPU, supressões e demais efeitos continuam pendentes. Ver [contrato](../../../docs/cards/c04-queued-dynamic-equipment.md). Stim-Pack/Germ Infection: aritmética estática fechada, produtor de avanço temporal não localizado; depende de A07. [Evidência e limites](../../../docs/cards/c04-timed-equipment.md).

### C04.6 — Equipamentos de dano perfurante

Fairy Meteor Crush (1313) equipa monstros revelados. Cyclon
Laser (1540) exige Gradius (1339) e acrescenta 300 ATK pelo
modelo de atributos já existente. Ambos usam o produtor
mão/Set e a limpeza por ocorrência da fila.

`00579CE0` contém os filtros. `005B8210` e `0056D8D0`
distinguem vínculos por lado do equipamento. Contra defesa,
o sandbox aplica a diferença positiva uma vez por lado
adversário ao dono da fonte. Quando ambos os lados sofrem
dano, a fila resolve os dois comandos antes de adjudicar.
Empate em dano letal duplo, supressão e ordem exata dos LP
aguardam comparação dinâmica com Joey.
[Inventário P025](../../../docs/cards/p025-preliminary.md).

### C04.7 — Riders de equipamento ao ir do campo ao cemitério (04/12/2026)

Seis equipamentos Partial viraram Done com classes em
`Joey.Cards/Cards/Spells/EquipmentRiders.cs` (base `EquipGraveyardRider`
sobre `OnLeftField`, que só age se a carta chegou ao cemitério do dono):
Black Pendant (310) causa 500 ao oponente; Horn of the Unicorn (313) e
Sword of Deep-Seated (1042) voltam ao topo do Deck; Horn of Light (312) e
Malevolent Nuzzler (320) perguntam se pagam 500 LP para voltar ao topo
(só com LP > 500); Axe of Despair (303) pergunta se oferece 1 monstro
próprio como Tributo para voltar ao topo (CPU recusa). `HasPendingRider`
removido, então a CPU volta a equipá-los. Validado no console do Lab
(destruir o monstro equipado: dano, PutInDeck, decisão aceita com custo e
Tributo). Tributo só entre monstros do controlador (regra, exceto Soul Exchange;
confirmado pelo mantenedor). Sword não reage a descarte da mão: pedido de
evidência `RE/docs/evidence-requests/sword-of-deep-seated-discard.md` para a
passada com replays. Sem comparação nativa. Cobertura 621/771.

### C04.8 — Ring of Magnetism e Dragonic Attack (04/12/2026)

Os dois últimos equipamentos Partial do P025 viraram Done. Ring of Magnetism
(1058): novo gancho `CardBehavior.ForcedAttackTarget`; enquanto o Ring está
face para cima, um ataque do oponente só é aceito contra o monstro equipado
(`ForcedAttackTargetsAllow` em `MayAttackTarget`). A restrição "só no seu
lado" saiu da comparação `card.Id == 1058` do motor para
`EquipmentEffect.OwnMonsterOnly`; a CPU põe penalidades no seu monstro mais
fraco. Dragonic Attack (1550): novo escopo `RuleScope.EquippedMonster` para
`FieldRule.TreatMonstersAsType`. `StatTargets`, a relação de afetados pelo
campo e a elegibilidade de equipamentos passaram a ler o tipo efetivo (antes
liam o tipo do DAT, o que também valia para DNA Surgery e Parasite Paracide).
Validado no console do Lab: ataque a outro monstro recusado e ao equipado
aceito; com Dragonic Attack o Mountain dá +200 e o Sogen deixa de dar.
Sem comparação nativa. Cobertura 623/771.

## C05 — Curas/danos adicionais em tabelas de efeitos

<a id="c05"></a>

C05.1: Blue Medicine (1006/P041), cura 400 LP por fila, texto confirmado e testes mão/Set. Mooyan Curry (337) fora do índice de 771. [Contrato](../../../docs/cards/c05-queued-blue-medicine.md).
  Sem prometer tamanho de lote antes de confirmar o catálogo original.

### C05.2 — Dano aos dois lados

Tremendous Fire (346/P053) usa o produtor de LP por mão/Set do
App e CPU. A magia aplica duas
perdas por comandos, em ordem adversário → ativador. O resultado só
é declarado após os dois gates, incluindo empate quando ambos chegam
a zero no mesmo efeito. O sandbox infere essa adjudicação a partir da
regra de empate e do efeito único da carta.

Incremento de 1 Done sobre a baseline de 440 cartas de C12.1.
Restructer Revolution (1039/P049) está fora dos 771 IDs. A
comparação do empate com o Joey segue pendente.
[PR #209](https://github.com/ffdiego/YugiRE/pull/209) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45828505782).
[Evidência](../../../CARDS.md#magias-lp-e-compra-na-fila-c12).

## C06 — Demais armadilhas e janelas de resposta/correntes

<a id="c06"></a>

Evidência nativa (28/11/2026): lista dos 35 eventos que abrem o prompt de ativação, em [native-activation-prompt-events](../../../RE/docs/research/native-activation-prompt-events-2026-11-28.md). Base para a janela de resposta genérica.

As cinco já feitas reaproveitam janelas de Summon/ataque. Faltam as outras, Special Summon como gatilho e correntes/respostas, **sem fingir que uma fila simples cobre todos os casos**.

*Investigação nativa da janela de resposta (29/11/2026):* pedida pelo
mantenedor. O original registra eventos (`00598590`) durante as ações e,
ao fim do lote, só abre a pergunta se o gate `00597A00` achar ao menos uma
carta ativável (zonas dos dois lados e mão do lado indicado, com
`0057E160` + `005976F0` pelo tipo de tempo). Depois de uma ativação, a janela
é rearmada, e é daí que vem o "Chain another card?". O texto desse caminho é
o dlg 0x10D, *"Activate the effect of a card?"*. Detalhes e pendências em
[native-response-window](../../../RE/docs/research/native-response-window-2026-11-29.md).
Próximo: unificar a janela do Core como "evento registrado → gate → uma
pergunta → escolha → rearmar para corrente", no lugar das janelas por tipo
de ação.

*Unificação, etapa 1 (29/11/2026):*
- Trap Hole (1002) e Torrential Tribute (1425) viraram `EventResponseTrap`, e
  a janela de invocação legada foi apagada: `PendingSummonResponse`,
  `DemoQueuedSummonResponse`, `respond-summon` e o painel do App.
- O evento de invocação marca o Flip Summon (`DuelEventView.FlipSummon`), e a
  pergunta usa 0xFE/0xFF.
- No Flip Summon, a resposta vem antes do efeito FLIP, que é pulado se o
  monstro saiu do campo. Nuvia e Boar Soldier esperam a resposta para se
  destruir.
- A ativação escolhida passa por `RevealResponseActivationCommand`: a carta
  vira e recebe a marca de ativação, como no comando antigo, e só então vai
  ao cemitério. Isso vale para todas as armadilhas da janela genérica,
  incluindo o Gift of the Mystical Elf.
- Console: `decision ID accept [SIDE SLOT]`.
- A CPU aceita a pergunta genérica com a primeira opção, inclusive o
  Torrential, que antes só ativava se o campo do oponente fosse mais forte.
  Isso é uma regressão de IA, a tratar em AI.
- A smoke subiu de 1039 para 1090 ataques, 60/60 duelos.

*Unificação, etapa 2 (29/11/2026):*
- Mirror Force (1056), Magic Cylinder (1214) e Negate Attack (960) viraram
  `AttackResponseTrap`. O passo novo `NegateCurrentAttack` (opcionalmente com
  o fim da Battle Phase) vale para qualquer carta.
- A janela antiga de ataque foi apagada: `PendingAttackResponse`,
  `TryQueueAttackResponse`, `respond-attack`, `AttackTrapRules`,
  `SummonTrapRules` e os resultados `LastAttackTrap`/`LastSummonTrap`.
- A declaração abre `OfferAttackResponsesCommand`: uma pergunta por jogador.
  Primeiro vêm as armadilhas normais do atacante, depois as do defensor
  (classes de resposta a ataque e armadilhas normais ativáveis). O texto é
  0xB6 + 0x10D, conferido no App com o Mirror Force.
- O ataque resolve por `ContinueAttackCommand`, a não ser que uma carta o
  tenha negado ou que o atacante tenha saído do campo. Quando o defensor
  podia responder, a animação do ataque só aparece nesse momento, como antes.
- O efeito lê o ataque no instante da ativação, antes do pagamento. Assim o
  Magic Cylinder usa o ATK com o Mage Power contando a própria armadilha
  ainda no campo (2400, não 1900).
- O teste por carta `AttackNegationTrapChecks` saiu da compilação. Os testes
  de ataque direto e com alvo agora respondem pela decisão da fila
  (`AttackWindowFixture`).
- Pendente (etapa 4): ao ativar uma carta, a janela não reabre para corrente
  ("Chain another card?"). Hoje a mesma pergunta pode voltar para as cartas
  que ainda não foram perguntadas.
- Smoke: 60/60 duelos, 1077 ataques.

*Corrente (29/11/2026):*
- O assembly foi lido em `005BAFD0`/`005BAAB0`/`0057EF90`; ver a [pesquisa](../../../RE/docs/research/native-response-window-2026-11-29.md).
- Ativar uma carta numa janela abre uma corrente. Depois de cada elo, o
  oponente do controlador é perguntado primeiro, com "X is activated. Chain
  another card?" (dlg 8, ou dlg 7 para efeito de monstro). Em seguida vem o
  próprio controlador.
- Quando os dois recusam, ou com 15 elos, os elos resolvem do último para o
  primeiro, e a janela fecha sem perguntar de novo.
- Pode encadear quem responde aos eventos pendentes da janela. Assim, o
  Torrential Tribute encadeia sobre o Trap Hole, e ao resolver primeiro deixa
  o Trap Hole sem alvo.
- Cada elo lê o ataque no momento da sua ativação.
- A CPU não encadeia sobre a própria ativação, só sobre a do oponente.
- Teste de infraestrutura em `CardActivationChecks`; o App mostra a pergunta.
- Depois, no mesmo dia: o elo vira no campo (`RevealChainLink`) e só vai ao
  cemitério depois de resolver, mesmo que tenha saído do campo antes.
  - `EffectContext.SelfInGraveyard` corrige o `AdditionalCopiesInGraveyard`.
    Com dois Numinous Healer encadeados, o último cura 1000 e o primeiro 1500.
  - O Mage Power ligado a um atacante destruído pelo Mirror Force chega ao
    cemitério antes da armadilha.
- Divergências: os números de elo (V23) ainda não aparecem. Magias rápidas na
  mão e efeitos de monstro não entram como elos. A ativação na Main Phase
  (`ActivateCardCommand`) ainda paga antes de resolver.
- Smoke: 60/60 duelos, 1023 ataques.

*Magias rápidas como elos (30/11/2026):*
- Velocidade e subtipo vêm do DAT, sem ID na engine:
  - `0057E0C0`: armadilha de contra-ataque 3, outras armadilhas e magias
    rápidas 2, outras magias 1;
  - o subtipo é `(Properties >> 17) & 7` (`00402700`): 1 contra-ataque,
    2 campo, 3 equipamento, 4 contínua, 5 rápida, 6 ritual;
  - expostos em `Card.SpellSubtype`, `IsQuickPlay` e `ChainSpeed`.
- Elos: `0057E880` exige velocidade 2 ou mais e pelo menos a do último elo.
  Hoje isso só pesa para as armadilhas de contra-ataque, que ainda não têm
  classe.
- Magias rápidas do Joey: MST, Offerings to the Doomed, Sebek's Blessing,
  Multiply, Graceful Dice, De-Fusion, Limiter Removal e Scapegoat. Monstros de
  velocidade 2 no original: 0x39, 0x172–0x174, 0x5F5 e 0x76D; só o
  Maryokutai (0x5F5) está no conjunto do Joey, e ainda está pendente.
- `EventResponseSpell` (API de cartas): magia rápida que responde a um evento,
  com a mesma interface `IEventResponse` das armadilhas de evento.
  - A janela oferece a carta Set num turno anterior, ou da mão para o jogador
    da vez com zona livre (`0057E220`).
  - Da mão, `RevealResponseActivationCommand` a põe face-up na primeira zona
    livre como elo; ela vai ao cemitério depois de resolver.
  - O outro jogador pode encadear.
- Primeira carta: Sebek's Blessing (1179). O evento de dano agora diz se foi
  de batalha e de ataque direto (`ByBattle`, `DirectAttack`); a pergunta usa o
  texto de dano de batalha.
- Captura do App: ataque direto de 1400 → pergunta → a carta sai da mão para a
  zona com "Spell activated" e o brilho → +1400 → cemitério.
- Ativação na Main Phase como elo (mesmo dia):
  - `ActivateCardCommand` põe a carta face-up no campo como o primeiro elo
    (da mão, na primeira zona livre). O oponente e depois o controlador podem
    encadear armadilhas normais Set ("X is activated. Chain another card?").
  - Os elos resolvem do último para o primeiro; a carta ativada vai ao
    cemitério depois de resolver, não antes.
  - Captura do App: Jar of Greed Set ativado, o oponente encadeia Windstorm
    of Etaqua; números de elo, Windstorm resolve, Jar compra, cemitério.
  - Vale só para cartas com classe; as magias legadas seguem pagando antes.
- CPU: `CpuDuelController.DecideActivation` aceita a oferta só por uma carta
  cujo `CpuWantsToActivate` diga sim, e escolhe essa carta (antes: sempre a
  primeira opção).
- Alvo na ativação (mesmo dia, aprovado pelo mantenedor): o passo marcado
  com `.OnActivation()` roda quando a carta vira elo, antes da pergunta de
  corrente; os demais passos rodam na resolução.
  - Só os passos marcados no início contam. Um marcador no meio da lista não
    serve: a engine teria de avançar o código da carta antes da hora, lendo
    alvos ainda não escolhidos ou o campo errado.
  - Cartas sem passo marcado são lidas só na resolução, como antes.
  - Regra de uso em [API de cartas](../../architecture/card-api.md#regras).
- Mystical Space Typhoon (1079) virou classe com alvo na ativação e saiu do
  caminho legado (`SpellTrapTargetRules`).
  - Magias rápidas com classe entram onde as armadilhas normais são
    oferecidas: correntes, troca de fase e ataque. Set de turno anterior, ou da
    mão no turno do dono.
  - Uma magia rápida Set não ativa no mesmo turno.
  - O MST mira, o oponente encadeia a própria armadilha e o MST não destrói
    nada: conferido em teste de infraestrutura e no App.
  - `DuelConsoleTargetedChecks` (MST pelo caminho legado) saiu da
    compilação; `CpuDuelChecks` segue com Remove Trap e Spiritualism.
  - Smoke: 60/60 duelos, 1050 ataques.
- Offerings to the Doomed (1451) virou classe: monstro escolhido na ativação,
  compra pulada mesmo se o alvo sair. Saiu de `TargetedMonsterSpellRules`.
- Manifesto: oito FLIPs já em classe (Ladybug, Greenkappa, Tornado Bird, Lady
  Assailant, Fire Sorcerer, Immortal of Thunder, Bubonic Vermin, Morphing Jar
  #2) passaram a Done. As limitações antigas diziam que não ativavam ao serem
  atacados; hoje ativam (`IsBattleFlipPilot` aceita qualquer `FlipMonster`),
  conferido no App com Greenkappa e Immortal.
- Novas classes: Berfomet (1240, base `SummonSearcher`, antes `RitualSearcher`)
  e Riryoku (1181, dois alvos na ativação). Conferidas no App.
- Efeitos de ignição de monstro: um monstro virado para cima ativa o próprio
  efeito na Main Phase do dono (`005A0530` devolve a ação "ativar", bit 8).
  - Usa os mesmos ganchos `CanActivate`/`OnActivate` das magias; vira elo de
    corrente e fica no campo depois de resolver.
  - Novo passo `Tribute` (custo, pago na ativação com `.OnActivation()`),
    executado pelo `TributeCommand` com a animação de tributo.
  - App: cursor "act" sobre o monstro; o botão direito alterna com a troca de
    posição (adaptador; a prioridade nativa não foi rastreada). Console
    `activate monster SLOT`; a CPU tenta os efeitos de seus monstros.
  - Cartas: Hysteric Fairy (1442) e Amazon Archer (1432), base
    `TwoTributeIgnition`. Conferido no App e em teste de infraestrutura.
  - Abre caminho para Cyber-Stein, Jowgen, Karate Man, Bazoo e os monstros
    que voltam cartas destruídas em batalha (precisam de passos novos).
- Respostas à ativação de magia: o contexto ganha `PreviousLink` (o elo que a
  carta responde: card, lado, monstros escolhidos na ativação) e o passo
  `NegateActivation` (o elo não resolve e a carta é destruída).
  - Armadilhas de contra-ataque Set e monstros com `QuickEffect` são oferecidos
    em toda pergunta de corrente; velocidade nativa (`0057E0C0`): contra 3,
    Maryokutai 2.
  - Escolha na mão para efeitos (`ChooseFromHand`) e passo `Discard`.
  - Elos de monstro mostram o número de corrente na zona de monstro.
  - Console: `decision ID accept SIDE monster SLOT|SIDE hand INDEX`.
  - Cartas: Magic Jammer (1029), Riryoku Field (1531), Magic Drain (1321),
    Maryokutai (1525). Conferido no App (Jammer x MST, Maryokutai x Offerings)
    e em teste de infraestrutura.
  - Limite: só magias com classe abrem corrente; as rotas legadas não podem ser
    respondidas.
- Tribute to the Doomed (1023), Thousand Knives (1211) e Fissure (1001)
  viraram classes e saíram de `TargetedMonsterSpellRules`; o teste de CPU do
  Fissure pela rota antiga foi retirado.
- Magias de destruição em massa viraram classes (`WipeSpells.cs`): Dark Hole,
  Raigeki, as sete eliminações por Tipo (`CardInfo.MonsterType` = código de
  classe do DAT), Harpie's Feather Duster, Heavy Storm e Giant Trunade.
  - Saíram das rotas legadas; o piloto A02 do Raigeki
    (`TryQueueRaigekiFromHand`) continua para o teste de fila.
  - A CPU avalia a carta sabendo de onde ela vem (`CpuWantsToActivate` com
    origem), para o Heavy Storm Set não se contar como alvo.
  - Smoke: 60/60, 1057 ataques.
- Stop Defense e Block Attack viraram classes (`PositionSpells.cs`). Stop Defense
  aceita alvo face-down: vira face-up em Ataque e ativa o FLIP na hora
  (`FlipFaceUpAttack(activateFlip: true)`, texto do DAT). Saem da rota legada e
  da escolha da CPU por ID. Captura `scratch/c06/pos` (Man-Eater Bug).
- Change of Heart virou classe com o passo genérico `TakeControlUntilEndOfTurn`
  (mesmo `TransferMonsterControlCommand` e devolução no fim do turno). Com isso a
  rota legada de magias com alvo em monstro não admite mais nenhuma carta.
- Mystic Box (passo `GiveControl`, permanente) e The Shallow Grave (cada jogador
  revive face-down do próprio Cemitério) entraram como classes novas.
- Soul Release, Insect Imitation e Shield & Sword entraram como classes novas,
  só com passos existentes (captura `scratch/c06/misc`).
- Passo genérico `DestroyAtEndOfTurn`: marca o monstro e a End Phase o destrói
  depois da devolução de controle. Primeiro uso: Limiter Removal (captura
  `scratch/c06/limiter`). `EffectMonster.OncePerTurn` limita a ignição a uma por turno (modificador na
  instância); Karate Man usa os dois. Teste de infraestrutura "C06 once per turn".
- Cartas contínuas: Magia/Armadilha Contínua (subtipo 4 do DAT) fica face-up depois
  de resolver. Gancho `OnStandbyPhase` para cartas face-up no campo, em qualquer
  Standby Phase (lado ativo primeiro). `BoardView.Banished`. `TrapCard.ActivatesAgainWhileFaceUp`
  permite reusar o efeito (Skull Lair). Novas: Minor Goblin Official e Graverobber's
  Retribution. Smoke: 60/60, 961 ataques (Skull Lair reutilizável na Alpha).
- Gancho `OnStandbyPhaseInGraveyard` (Cemitério do jogador ativo). Sinister Serpent
  (pergunta opcional) e os curadores de Standby (Spirit of the Breeze, Dancing Fairy,
  Cure Mermaid, Marie the Fallen One) viraram classes; o Core deixou de listá-los por
  ID. Teste de infraestrutura "C06 Standby".
- Gancho `PreventsAttack` para cartas face-up (Armadilha só sem negação de
  Armadilhas). Gravity Bind e Insect Barrier saíram do caminho legado; Messenger of
  Peace entrou (custo de Standby obrigatório). The Dark Door segue legado (conta o
  primeiro atacante). Teste "C06 attack restriction"; capturas `scratch/c06/peaceA|B`.
- Magias de mão viraram classes (`HandSpells.cs`): Card Destruction, Graceful Charity,
  Confiscation, Delinquent Duo (passo novo `DiscardRandomFromHand`) e Fusion Sage.
  The Forceful Sentry também (passo `ReturnHandCardToDeck`); a família legada de
  manipulação de mão não tem mais cartas ativas.
- Gancho `OnDuelEvent` para cartas face-up (gatilho contínuo obrigatório) e evento
  `LifePointsGained` (sem janela de resposta de Armadilha, por falta de evidência
  nativa). Primeira carta: Fire Princess. Solemn Wishes fica pendente: o evento de
  compra precisaria agrupar compras de várias cartas.
- Mais classes simples: Mysterious Puppeteer (`OnDuelEvent`), Toon World, Burning Land,
  Deal of Phantom e Solomon's Lawbook (passo genérico `SkipNextStandbyPhase`).
- Turno de invocação guardado por monstro (`FieldMonster.SummonedTurn` /
  `SummonedThisTurn`, `BoardView.Turn`): Vengeful Bog Spirit.
- Bônus contínuo de ATK/DEF vindo da carta (`StatBonus`, sobre uma visão leve sem ATK
  calculado), somado no cálculo nativo antes do limite; os números do campo animam
  qualquer mudança do valor calculado. Aqua Chorus; Insect Queen parcial (falta o custo
  de tributo para atacar e o token).
- Graceful Dice virou classe com o passo genérico `RollDie` (dado antes do cemitério,
  como observado no Joey).
- Regras de campo (`FieldRules`, enum `FieldRule` com escopo de jogadores): cada carta
  face-up declara as regras que impõe, e o Core as deriva do tabuleiro, cada uma com sua
  fonte (`ActiveFieldRules()`), terminando junto com a carta. Uma Armadilha fonte é
  desligada por outra carta que nega Armadilhas (00598D70). Jinzo, Royal Decree e Royal
  Command saíram das comparações de ID.
- Magias de Campo viraram classes (`Cards/Fields`, base `FieldSpell` com `BonusFor`):
  a de campo ativa é mais uma fonte de `StatBonus`; `FieldSpellRules` virou adaptador.
  A ativação segue no caminho da zona de campo.
- Caso de validação guardado pelo mantenedor (30/11/2026), replay `.ydr` de um duelo com
  corrente longa: dois Card of Safe Return, Revival Jam e Time Machine de um lado,
  Appropriate do outro. Bom para conferir velocidade de magia e ordem de resolução
  quando essas cartas virarem classes e o importador A11 existir. O arquivo ainda não
  está nesta máquina (o `passion/saves/replay.ydr` local é de 31/10); copiar para
  `scratch/replays/` sem versionar.
- Replay de correntes do mantenedor lido em
  [chain-replay-2026-11-30](../../../RE/docs/research/chain-replay-2026-11-30.md): resultado e ordem
  iguais no YugiRE. Gatilhos de cartas face-up que disparam juntos formam uma corrente
  (LIFO) quando a corrente aberta termina; uma carta que ouviu dois eventos vira dois elos.
- Vínculo de ATK pela metade (`HalveAttack`, `HalvedAttackModifier`): metade nativa por
  vínculo vivo no fim do cálculo (0056DD30); cartas com `HalvesOpponentAttackers` vinculam
  cada atacante do oponente na declaração (0058D860). Mirror Wall.
- Custo de ataque genérico (`AttackLifePointCost`, `TributesToAttack`, gate nativo 0056B7D0):
  Panther Warrior, Dark Elf, Toll e o custo da Insect Queen. Toons (500 PV) aguardam o resto
  das regras de Toon.
- Fichas (DAT 1920-1923, `TokenMonster.IsToken`): instância nova do catálogo (`Catalog.Find`),
  com ocorrência própria; ao sair do campo não vão a lugar nenhum. `EndPhaseTokenAfterBattleWin`:
  a vitória em batalha marca o monstro (5A3812/5A39B6) e o handler de End Phase 005A4AB0
  (tabela 005DD010) invoca a ficha em Ataque, sem pergunta. Insect Queen concluída.
- Scapegoat (1902), evidência para a próxima fatia: disponibilidade 005821A0 exige o bit 0x10 de
  A56430[lado] limpo (posto ao fim de uma invocação, 5AD8C0/5AD905: o lado já invocou no turno),
  4 zonas livres (0056A000) e invocação especial permitida (00570B40). O primário 0058E670 é uma
  máquina de estados: 0x80 reconfere; 0x80..0x7D invocam uma Sheep Token (0x782) em Defesa cada
  (5ADA20 posição 1); 0x7C põe os bits 0x14 (Normal) e 0x15 (Especial, lido por 00570AF0) pelo
  resto do turno (00579930). Falta: trava de invocação em todos os caminhos, Quick-Play setada e
  "não pode ser tributada para Tribute Summon".
- Trava de invocação (DemoSummonLock, 30/11/2026): o passo `LockSummonsThisTurn` e a regra de campo
  `CannotSummon` bloqueiam Normal Summon/Set, Flip Summon e Special Summon (passos de efeito, fusão,
  ritual, invocação por banimento e o comando de execução); a regra de uma carta não bloqueia as fichas
  dela mesma. `BoardView` expõe `SummonedThisTurn` (o bit 0x10, posto por todo evento de invocação) e
  `SummonsLocked`. Fichas genéricas pelo passo `SummonTokens` (um comando por ficha; contagem nula =
  todas as zonas livres, contadas depois dos comandos anteriores). Sheep e Kuriboh Token não servem de
  tributo para Tribute Summon (UI, console e CPU). Ajuda 17 ("bloqueado por efeito") ligada.
  Concluídas: Scapegoat, Dark Magic Curtain (inferida como Scapegoat; PV pagos só se houver Dark
  Magician), Multiply e Jam Breeding Machine. Roteiros scratch/lock/a-d e captura scratch/lock/app.
  Inferido: se o Set nativo lê o bit 0x14.
- Toons (30/11/2026): 005675F0 identifica 0x2D6-0x2D8 e 0x2FE; 005AAE00/00570B70 permitem a invocação
  especial da mão com a Toon World do controlador face-up e tributos pelo nível (0/1/2), sem gastar a
  Normal Summon; 00577280/00579330 destroem as Toons face-up dos dois lados quando a Toon World sai do
  campo. No C#: `MonsterCard.SummonedFromHandOnlyWith` (carta exigida, por nome), o fluxo de tributos da
  Normal Summon com `PrepareNormalPlacementCommand.Special` terminando em `SpecialSummonCommand`,
  `CannotAttackTurnSummoned`, `MayAttack` (alvo Toon obrigatório), custo de 500 por ataque e o gancho
  genérico `OnLeftField` de Magia/Armadilha face-up. Posição: Ataque (a escolha nativa não foi lida).
  Roteiro scratch/lock/toon.txt e captura scratch/lock/toonapp.
- Recuperação de destruídos em batalha (30/11/2026): `DemoGraveyardHistory` guarda o turno em que cada
  ocorrência foi destruída em batalha e enviada ao cemitério; `ChooseFromZone.OnlyDestroyedInBattleThisTurn`,
  `BoardView.DestroyedInBattleThisTurn` e o passo `PutInDeck` (topo ou fundo, sem embaralhar). Crimson
  Sentry, Forgiving Maiden e Lady Panther pela base `BattleCasualtyRecovery`. Roteiros
  scratch/lock/maiden.txt e panther.txt. Fairy Guardian fica pendente (origem "pelo oponente").
- Skull Dice e Blind Destruction (dado e passos existentes) e Mask of Restrict (30/11/2026): regra de
  campo `CannotTribute`, consultada por tributos de invocação, passo `Tribute`, rituais, custo de ataque
  por tributo e pelas cartas via `ctx.CanTribute`. Roteiros scratch/lock/mask*.txt e blind.txt.
- Revisão pelo mantenedor (30/11/2026): Dark Magic Curtain conferida no original (00581FC0 exige um
  Dark Magician no Deck via `BoardView.DeckHas`; 0057C5C0 paga metade dos PV na ativação, antes da
  invocação; 0058DEC0 escolhe, embaralha e trava). Toons: Ataque ou Defesa, sempre face-up
  (`PrepareNormalPlacementCommand.Defense`); a janela nativa é a V42.
- Bombardment Beetle como no original (0058F830): vira o alvo para cima sem FLIP, mostra-o
  (`ShowMonster`, opcodes 0x75 + espera 0xF) e destrói se for Monstro de Efeito, ou o vira de volta
  para baixo (`TurnFaceDown`, novo passo genérico). Roteiros scratch/lock/beetle.txt e beetle2.txt;
  giro/virada no App pela V43.
- Posição da invocação especial (30/11/2026): passo genérico `SpecialSummonAskingPosition` (decisão
  `SummonPosition`, janela V42) para os primários que chamam `005ADB10`. Dark Magic Curtain pergunta
  Ataque/Defesa face-up; Insect Imitation pergunta Ataque face-up/Defesa face-down (substitui o botão
  provisório). Monster Reborn, rituais e Polymerization perguntam pela mesma janela no App (o Core
  já recebia a posição; a revival ganhou Defesa face-up). Roteiros scratch/lock/d2.txt e reborn.txt.
- The Flute of Summoning Dragon (30/11/2026): `BoardView.HandHas` (condição de ativação, como
  `DeckHas`), invocação especial da mão autorizada pelo próprio efeito (`SpecialSummonCommand.ByCardEffect`)
  e correção geral: cada escolha guarda sua ocorrência (`CaptureZoneCard`), pois a primeira invocação
  deslocava o índice da segunda (invocava a carta errada). Roteiro scratch/lock/flute.txt.
- Chimera the Flying Mythical Beast (30/11/2026): `DuelEventView.Destroyed`/`EffectContext.Destroyed`
  (destruição em batalha ou por efeito, não Tributo/material); revive Gazelle ou Berfomet pela janela
  V42. Roteiro scratch/lock/chimera.txt.
- Lord of D. (30/11/2026): regra de campo genérica `ShieldTypeFromTargeting` (com `MonsterType`).
  Correção no mesmo dia: a tabela `refs` do SQLite listava só 4 chamadas a 0056C510; a varredura rel32 do
  executável acha 39 (filtros de candidatos das Equip Spells e da maioria das cartas com alvo,
  disponibilidade de Trap Hole/Negate Attack/Magic Cylinder etc., primário de ritual). O sandbox agora
  marca `FieldMonster.Shielded`, exclui monstros blindados de `ChooseMonster` (exceto custos de Tributo,
  `IgnoresShield`) e recusa a ativação quando o primeiro alvo obrigatório não tem candidato. Pendentes:
  armadilhas de resposta a evento sobre monstro blindado e caminhos legados do Core. Lição: conferir
  chamadas com varredura do binário, não só com `refs`. Roteiros scratch/lock/lordofd.txt e coh.txt.
- Aqua Spirit e Garuda the Wind Spirit (30/11/2026): gancho `OnEndPhase` (cartas face-up agem no
  início da End Phase, depois `ContinueEndPhaseCommand` segue o fim de turno) e `ChangePosition.LocksForTurn`.
  Primário nativo 005907D0. Roteiros scratch/lock/aqua.txt e garuda.txt.
- Premature Burial e Call of the Haunted (30/11/2026): passo `EquipSelf` (comando
  `LinkEquipmentCommand`, entrada de equipamento `LinkOnly` sem bônus), saída `SpecialSummon.Summoned`
  e contexto de `OnLeftField` com `LinkedMonster`/`Destroyed`. O vínculo existente destrói a carta quando
  o monstro sai; a classe destrói o monstro quando a carta sai (Burial só se destruída). Roteiros
  scratch/lock/burial.txt e haunted.txt.
- Monster Reborn como classe (30/11/2026): `ChooseFromBothGraveyards` (`ChooseFromZone.BothSides`,
  uma lista com o próprio cemitério primeiro e depois o do oponente, como 00599E30 caso 0x3F0) e
  `SpecialSummonAskingPosition(toSide:)`; o alvo é escolhido na ativação (preparação 00593530) e o
  primário 005886C0 invoca no campo de quem ativou pela janela V42. O monstro guarda o dono e volta ao
  cemitério dele. Removido o produtor legado (seletor Graveyard→Field, `select-revive` do console e
  comandos de revival). Evidência RE/docs/evidence/c06-monster-reborn*.txt; roteiro scratch/c06-reborn/script.txt.
- Mask of Brutality e Sword of Dragon's Soul (30/11/2026): classes ao lado da entrada de
  `EquipmentEffects` (o bônus segue na tabela). Mask paga 1000 PV na Standby do dono (`OnStandbyPhase`,
  como Mirror Wall) ou é destruída. Sword usa a propriedade genérica
  `CardBehavior.DestroysBattleOpponentAtBattlePhaseEnd`: no cálculo de dano o oponente do monstro equipado
  recebe `BattlePhaseEndDestructionModifier`, destruído ao sair da Battle Phase (antes do Goblin Attack
  Force; também quando o turno termina na Battle Phase). A CPU passa a usar as duas. Roteiro
  scratch/c06-reborn/sword.txt.
- Time Wizard (30/11/2026): passo genérico `CallCoinToss` (decisão `CoinCall`, Aceitar = Cara; comando
  `TossCoinCommand` lança a moeda nativa E0 sobre a zona da fonte: count 1, bits = resultado 0,
  highlight = chamada 0, como 005835F0 estado 0x7F). Acerto destrói os monstros do oponente; erro
  destrói os próprios e causa metade da soma do ATK. A chamada humana usa o sim/não provisório até a V44.
  Roteiro scratch/c06-reborn/wizard.txt.
- Snatch Steal (30/11/2026): classe como Premature Burial: alvo na ativação, `EquipSelf` e `GiveControl`
  (a transferência atualiza o vínculo); `OnStandbyPhase` dá 1000 PV ao oponente na Standby dele e
  `OnLeftField` devolve o monstro. Primário nativo 005899A0 (vínculo 00574990). Roteiro
  scratch/c06-reborn/snatch.txt.
- Dust Tornado (30/11/2026): passo `SetFromHand` (`SetCommand.ByCardEffect`, Set fora da própria Main
  Phase) e `Confirm` com pergunta nativa (`Question`, dlg 0x2D) e resposta fixa da CPU (`CpuAccepts`,
  `PendingEffectDecision.CpuAnswer`): a CPU nativa nunca seta. Primário 0058A2C0. Roteiro
  scratch/c06-reborn/tornado.txt.
- Mask of the Accursed (01/12/2026): equipamento sem bônus (`EquipmentEffects` 0/0); `PreventsAttack` pelo
  monstro ligado (`EffectContext.LinkedMonster`, agora preenchido também para cartas no campo) e 500 de dano
  na Standby do dono ao controlador do equipado. Roteiro scratch/c06-reborn/accursed.txt.
- Ekibyo Drakmord e Nightmare's Steelcage (01/12/2026): contagem de turnos genérica. O Core grava
  `FaceUpSinceModifier` na primeira vez que o contexto de uma Spell/Trap face-up é montado e
  `EffectContext.TurnsOf(side)` conta os turnos do lado desde então. Ekibyo devolve a carta à mão e destrói
  o equipado no fim do 2º turno do controlador; Steelcage (subtipo Normal no DAT) fica no campo por
  `StaysFaceUpAfterResolving` e se destrói no fim do 2º turno do oponente. Roteiro scratch/c06-reborn/steelcage.txt.
- Gearfried e Dragonic Attack (01/12/2026): evento `DuelEventKind.EquipmentAttached` (só o monstro equipado
  ouve; `EffectMonster.OnEquipped`) levantado pela rota de equipamento da fila; Gearfried destrói o
  equipamento. Dragonic Attack entra como Parcial (+500/+500 só Warrior): falta o tipo "tratado como Dragon".
  Imperial Order, The Emperor's Holiday (regras de campo `NegateSpellEffects`/`NegateEquipEffects`, `CardEffectsNegated`) Infinite Dismissal, Copycat e Last Will e Return of the Doomed (Magias Normais que ficam no campo no turno), Skull Invitation e Banisher of the Light (evento `CardSentToGraveyard`, `SendToOwnerGraveyard`, regra `BanishInsteadOfGraveyard`); Type Zero Magic Crusher, Magic Thorn e Forced Requisition (flags `Discarded`/`ByHandLimit` no evento).
- Causa nos eventos de cemitério (02/12/2026): `DuelCommand.EffectOfSide` é carimbado por `RunSteps` com o lado
  que controla a carta do efeito; `Duel.currentEffectSide` vale durante a execução do comando e vai para
  `DuelEventView.EffectOfSide`. Fairy Guardian (`OnlySentByOpponentEffectThisTurn`, `SpellsSentByOpponentEffectThisTurn`)
  e Magic Thorn (descarte por efeito) usam. Caminhos fora de `RunSteps` não carimbam.
- Shift (02/12/2026): passo `RedirectAttack` (comando `RedirectAttackCommand` na janela de resposta de ataque;
  `Duel.attackRedirect` troca o defensor antes do `ContinueAttackCommand`) e `AttackResponseTrap.RespondsToAttack`
  como condição. Magic-Arm Shield (o atacante ataca um monstro do próprio lado) fica pendente: o planejamento
  de batalha supõe defensor no lado oposto (`TargetedBattleStats`, `TryPlanTargetedAttack`, dano e remoção).
- Chosen One (02/12/2026): passo `PickAtRandom` (sorteio do motor, `effectRandom`) no lugar da escolha aleatória
  do oponente; sem menu para o oponente (hipótese).
- Kotodama (02/12/2026): gatilho de invocação de monstro (`OnDuelEvent`) que destrói o novo e os gêmeos do mesmo turno.
- Cyber Jar, Lightforce Sword e Spellbinding Circle (02/12/2026, pedidos pelos replays): passos `PickUpTopCard` (pegar sem comprar), `ShuffleHand` e `SetAsideRandomFromHand` (carta fora do campo até o 4º turno do oponente); DNA Surgery (1145) segue pendente: exige trocar o tipo de todos os monstros (regra transversal) e menu de tipo.
- Giant Germ e Nimble Momonga (02/12/2026, relato do mantenedor): em vez da janela de seleção, o jogo pergunta "Do you wish to Special Summon ...?" antes de cada cópia (cada sim invoca uma e pergunta de novo enquanto houver cópia e zona livre); sem cópia no deck o jogo mostra o aviso "There are no card to be added from your deck" só com OK. Feito: o laço de perguntas (`SummonSameNameFromDeck`); falta o aviso com OK (o App não tem esse diálogo; o caso só termina).
- Swords of Revealing Light (02/12/2026): `RevealFaceUp(ActivateFlip)`, 3 turnos do oponente como o Steelcage.
- Wall of Illusion e Gravekeeper's Servant (02/12/2026, achados pelo `ydr-replay`): gancho `OnAttacked` (efeito do defensor depois do dano) e `AttackDeckCost` (custo de ataque em cartas do deck). Cyber Jar (1106) e Torrential Tribute em resposta à invocação são as próximas cartas nomeadas pelos replays.
- Custo de ataque: a execução da declaração não reconfere o custo já pago (antes, pagar o último
  outro monstro ou deixar PV abaixo do custo rejeitava o ataque).
- Banir do campo: `Destroy`/`DestroySpellTrap` com `Banish` (sem evento de cemitério) e
  `BanishFromDecks`; `CardInfo.HasFlipEffect`. Nobleman of Crossout/Extermination; banir do
  campo toca a animação e o som de exclusão e alimenta a pilha de banidas (V40).
- Evento `CardsDrawn` (dlg 0xC5/0xC6), um por compra (não por carta), com
  `DuringDrawPhase`; marcado por `CardsDrawnCommand` no fim de cada compra de efeito. A
  janela de resposta da compra só oferece cartas que respondem a ela (não toda Armadilha
  Setada). Appropriate e Solemn Wishes.
- Pendente:
  - as outras magias rápidas, que seguem no caminho legado;
  - efeitos de monstro como elos (Maryokutai);
  - nas correntes de janela de evento, só os candidatos do evento encadeiam;
    no original, armadilhas normais também podem.
- Smoke: 60/60 duelos, 1028 ataques (a CPU agora encadeia na Main Phase do
  oponente).

### C06 — Respostas a invocação e a magias nomeadas (04/12/2026)

Sete armadilhas pelo texto do DAT, sem passo novo:
- Eatgaboon (681) e House of Adhesive Tape (680) compartilham com o Trap Hole a base `SummonTrapHole(filtro)`.
- Seven Tools of the Bandit (1030): paga 1000 LP na ativação e anula um elo de Armadilha. Horn of Heaven (1031): tributa um monstro próprio e destrói o monstro invocado pelo oponente, como o ramo de invocação do Solemn Judgment.
- `NamedSpellAnswer(nome)`: Call of the Grave (Monster Reborn), Anti Raigeki (Raigeki) e White Hole (Dark Hole). As duas últimas destroem os monstros de quem jogou a magia e anulam a magia. No White Hole o campo final é o do texto, mas a destruição sai pela armadilha.

Validação: roteiros do console no Lab com o DAT local (Raigeki/Dark Hole/Monster Reborn respondidos; Kuriboh destruído por Eatgaboon e Adhesive Tape; Axe Raider sobrevive ao Trap Hole anulado pelo Seven Tools; Horn of Heaven com tributo). Build, 51398 checks e `RE/scripts/duel_smoke.sh 1 20` (20/20). Manifesto: 615/771.

### C06 — Dragon Capture Jar, Dragon Piper e Jigen Bakudan (05/12/2026)

Três cartas pelo DAT e pelo nativo (`RE/docs/evidence/batch-dcj.txt`):
- Dragon Capture Jar (328): na ativação, cada Dragão face-up em Ataque, dos dois lados, vai para Defesa (005849D0). Novo gancho `CardBehavior.HoldsPosition`: enquanto o Jar está face-up, a mudança manual de posição de um Dragão face-up é recusada (checagem nativa 0056B5A0, mensagem 0x12), no Core por `PositionHeldByCards`, usado pelos dois portões de posição. Um Dragão que aparece depois em Ataque é trocado de novo via `OnDuelEvent` (elo de gatilho).
- Dragon Piper (39): FLIP destrói os Jars face-up; só se destruiu algum, os Dragões face-up em Defesa vão para Ataque (00583BE0 encerra no estágio 0x80 sem Jar).
- Jigen Bakudan (731): na Standby do dono, face-up, já virado (`FieldMonster.WasFlipped`, novo) e tributável, pergunta (sim/não); tributa a si mesmo, destrói os demais monstros próprios (face-down inclusive) e causa metade do ATK somado ao oponente (005870C0/0057FFD0/0057CC80). O bit 0x200 da disponibilidade nativa ficou sem significado.

Validação: roteiros do console no Lab (Jar ativado no turno do oponente troca os dois Red-Eyes; posição manual recusada; Winged Dragon invocado é trocado de novo; Piper destrói o Jar e volta os Dragões a Ataque; Jigen com Red-Eyes e um face-down causa 2100). Build, 51445 checks, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados (7 Match, relinquished 987), testes Python de `RE/tests`. Cobertura 697/771.

### C06 — Fairy Box e o evento de declaração de ataque (05/12/2026)

Novo `DuelEventKind.AttackDeclared`: na declaração de um ataque, as cartas face-up cujo `OnDuelEvent` reage a ele disparam como gatilhos antes da janela de resposta (`AttackTriggers` em `AttackWindow.cs`); a janela abre também quando só há gatilho. Fairy Box (1424) usa o evento: o dono chama a moeda e, acertando, o ATK do atacante vai a 0 até o fim do turno (nativo 0058DA80: até o fim da Battle Phase); upkeep de 500 LP como o Mirror Wall.

Validação: console no Lab (chamada errada: dano normal; chamada certa: Red-Eyes com ATK 0 destruído por 1800). Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 698/771.

### C06 — Goblin Fan (05/12/2026)

Novo gancho `CardBehavior.DestroysFlipSummoned`, consultado em `ResolvePosition` logo após o Flip Summon: como no procedimento nativo 005AC990 (estágio 2), o Goblin Fan (686) face-up é mostrado, o monstro de nível ≤2 é destruído e a invocação termina, sem FLIP, sem evento de invocação e sem janela de resposta (`RE/docs/evidence/c06-goblin-fan.txt`).

Validação: console no Lab (Hane-Hane e Jigen Bakudan virados sob o Fan vão ao cemitério; o monstro do oponente fica). Build, 51445 checks, startup do App, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 699/771.

### C06 — Reverse Trap (05/12/2026)

Novo passo `ReverseStatChangesThisTurn` (comando `ReverseStatChangesCommand`): como a flag nativa 0x100000 (00586B10) lida pelo cálculo 0056DD30, no turno da ativação a soma das mudanças de ATK/DEF é subtraída da base em vez de somada, com o piso em 0 e antes das metades (`RE/docs/evidence/c06-reverse-trap.txt`). Reverse Trap (688).

Validação: console no Lab (Summoned Skull sob Yami 2700/1400 → 2300/1000 no turno, 2700/1400 no seguinte). Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 700/771.

### C06 — Anulação por um turno (P171): Mystic Probe e Metal Detector (05/12/2026)

As quatro cartas P171 compartilham o nativo 0058B5E0/005818C0 (`RE/docs/evidence/c06-p171-turn-negation.txt`): respondem à ativação de um tipo de carta e ligam uma flag de turno (0x15–0x18) que anula todas as cartas daquele tipo. Novo passo `NegateCardsThisTurn(NegatedCardKind)`: `Duel.NegatedThisTurn` entra em `CardEffectsNegated`, na resolução de elos (Field/Continuous anulados resolvem sem efeito; Equip Spell ainda equipa, sem bônus), em `ActiveFieldSpell` e em `FieldSpellTrap.Negated` (lido por `BoardView.FieldIsActive`). `CardInfo.SpellSubtype` exposto às cartas. Base `TurnNegationTrap` com Mystic Probe (1138) e Metal Detector (1139).

Armored Glass (1136) e World Suppression (1137) ficam sem classe: Field Spells e Equip Spells do console/App são ativados fora da corrente, e não há janela de resposta depois de equipar (evento nativo 0x680). Os tipos `EquipCards` e `FieldSpells` já existem na engine.

Nota: em C# 14, `field` dentro de um acessor de propriedade é a palavra-chave do campo de apoio; uma variável de padrão chamada `field` em `ActiveFieldSpell` virou null e quebrou 7 duelos do smoke antes de ser renomeada.

Validação: console no Lab (Metal Detector encadeado ao Gravity Bind: Summoned Skull ataca direto no turno; Mystic Probe encadeado ao Insect Barrier). Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 702/771.

### C06 — Corrente após Field Spell e World Suppression (05/12/2026)

A ativação de Field Spell agora abre corrente (`Duel.BeginFieldSpellChain`): a Field Spell é o elo 1, sem passos próprios, e não vai ao cemitério ao resolver; o oponente e depois o controlador podem encadear, como em qualquer ativação (005BAFD0). Com isso World Suppression (1137) volta como classe de `TurnNegationTrap`. Armored Glass continua fora: equipar pelo console/App ainda não passa pela corrente, e abrir corrente só depois de equipar mudaria o sentido das respostas que anulam a ativação.

Validação: console no Lab (Yami ativado, World Suppression encadeado: Summoned Skull 2500/1200 no turno, 2700/1400 dois turnos depois, Yami continua no campo). Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 703/771.

### C03 — Jowgen the Spiritualist (05/12/2026)

Monstros invocados por Special Summon ganham a marca `SpecialSummonedModifier` em `Duel.PlaceSelectedMonster` (ponto único de Special Summon, tokens incluídos), exposta como `FieldMonster.SpecialSummoned`. Ela some quando o monstro deixa o campo e segue o monstro na troca de controle. Essa marca equivale ao bit 3 da palavra de zona em A55E00, lido por 0057C2B0. Nova regra `FieldRule.CannotSpecialSummon` com `Duel.SpecialSummonsLocked`, que substitui `SummonsLocked` em todas as portas de Special Summon (efeitos, tokens, Fusão, Ritual, Toon, banir do cemitério e `BoardView.SummonsLocked`). Isso segue 00570AF0, que recusa qualquer Special Summon com o 0x5E6 face-up. Jowgen (1510): o efeito de ignição descarta 1 carta aleatória como custo (0057DE10) e destrói todos os monstros marcados (00590410). Sem limite por turno. Ele não pode ser ativado com a mão vazia nem com Banisher of the Light face-up (`BoardView.GraveyardBanishes`, 00582ED0). Evidência: `RE/docs/evidence/c03-jowgen.txt`.

Validação: console no Lab. O Monster Reborn ativado antes do Jowgen invoca o monstro; o segundo Monster Reborn é recusado com o Jowgen face-up; o efeito descarta 1 carta e destrói só o monstro revivido. Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 704/771.

### C04 — Beast of Gilfer (05/12/2026)

Novo passo `EquipFromGraveyard` (comando `EquipFromGraveyardCommand`): uma carta do cemitério vai face-up para uma zona de Spell & Trap livre do controlador e fica ligada a um monstro face-up como Equip Card. O bônus vem de `EquipmentEffects`, ela conta como equipamento e sai como qualquer Equip Card. Beast of Gilfer (1242): o gatilho opcional ao chegar ao cemitério (P219, 005965E0) exige zona livre e um alvo do filtro de Equip (0057A470), pergunta ao jogador e equipa com ATK -500 (0058E580). A CPU sempre equipa um monstro do oponente. Evidência: `RE/docs/evidence/c03-gilfer-kiseitai.txt`.

Sword Hunter (1327) fica pendente: o perfil P001 não tem callbacks de carta, e o efeito não foi achado no motor nativo.

Validação: console no Lab (Gilfer destruído equipa o Summoned Skull do oponente, que cai para 2000; destruído o monstro, o Gilfer volta ao cemitério). Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 705/771.

### C04 — Kiseitai e Blast Sphere (05/12/2026)

Novo gancho `EffectMonster.OnAttackedFaceDown`, consultado em `EnqueueTargetedBattleResolution` antes de revelar um defensor face-down em Defesa: os passos devolvidos substituem a batalha (sem revelação e sem cálculo de dano). Novo passo `EquipFromField`, que usa o mesmo comando `BecomeEquipCardCommand` do `EquipFromGraveyard`: o monstro vai para uma zona de Spell & Trap livre do controlador como Equip Card do atacante ou, sem zona livre, é destruído (P190: 00582140, 0058CDF0, 00577840). Kiseitai (1170) cura metade do ATK do equipado em cada Standby do oponente. Blast Sphere (735), no Standby seguinte do oponente, destrói a si e ao equipado e causa dano igual ao ATK dele. As partes de Standby seguem o texto da carta, porque as rotinas nativas não foram localizadas. A fixture de `test_publish_playability` agora usa o Patrol Robo (579).

Validação: console no Lab (Summoned Skull ataca o Kiseitai face-down, que vira Equip sem batalha e cura 1250 no Standby; com o Blast Sphere, o Skull e a esfera são destruídos e o atacante sofre 2500). Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 707/771.

### C12 — Supply (05/12/2026)

O cemitério agora guarda quais cartas chegaram como material de Fusão (`Duel.SentAsFusionMaterial`, equivalente à flag 0x100000 do registro nativo lida em 00599E30). A marca entra logo depois de o pagamento de Fusão mandar o material ao cemitério, da mão ou do campo, e sai a cada nova chegada da carta. Isso é exposto como `ChooseFromZone.OnlySentAsFusionMaterial` e `BoardView.FusionMaterialsInGraveyard`. Supply (1524): o FLIP só age com 2 ou mais marcadas (00583150) e faz duas escolhas seguidas, cada uma de volta à mão (00590A20). O console do Lab ganhou `spawn ID SIDE fusion` (Fusion Deck), `fusion-begin hand|set I` e `fuse DECKINDEX hand:I|field:Z ... [defense]`, que usam o mesmo intent do App.

Validação: console no Lab (Thousand Dragon por Baby Dragon na mão + Time Wizard no campo; o FLIP do Supply oferece só os dois materiais e os devolve, a Polymerization fica). Build, 51445 checks, checagens de CI do App e do trace, `RE/scripts/duel_smoke.sh 1 60` (60/60, 949 ataques), 8 replays inalterados, testes Python. Cobertura 708/771.

## C07 — Gatilhos de cemitério/batalha e refinamento de FLIP

<a id="c07"></a>

Janelas de resposta, negadores, deck-out nativo (hoje é política simplificada) e mais gatilhos sob demanda. Fatia pura de chegada ao cemitério: P066/P044/P068/P030; [contrato C07](../../../docs/cards/c07-graveyard-arrival-effects.md). Integração depende da causalidade e ocorrência na fila (A02/A06). Roteiro 12 fecha ambiguidades de envio direto e callbacks faltantes; não bloquear outras famílias.

## C08 — Ampliar Morphing Jar #2

<a id="c08"></a>

Fusion/Extra Deck, tokens, controle de cartas alterado e seleção quando >5 monstros invocáveis. Não declarar paridade nativa até medir callbacks P182 no Windows.

## C09 — Rituais (`P269`)

<a id="c09"></a>

C09.1 implementa as 16 receitas P269 headless com mão/Set, tributos próprios e colocação por ocorrência. Oito magias e sete monstros do índice Done no escopo indicado após CI; Relinquished Partial. Seletor clicável da escolha já disponível para CPU/console, efeito próprio de Relinquished, interações, restrições de reviver e comparação nativa pendentes. [Contrato](../../../docs/cards/c09-queued-ritual-summon.md).

## C10 — Fusões restantes

<a id="c10"></a>

Respostas a Special Summon e efeitos próprios de três resultados ainda Partial; conferir restrições da versão Joey.

## C11 — Casos emblemáticos

<a id="c11"></a>

Exodia, Relinquished, Destiny Board, Scapegoat e condições especiais.

## C12 — Migrar famílias Done para a fila de ações

Movido do PLANS.md em 04/12/2026 (objetivo original do C12, concluído em 29/11):

<a id="c12--migrar-as-famílias-done-para-a-fila-de-ações"></a>

### C12 — fila única, sem legado

**Objetivo:** limpeza arquitetural, não migração comportamental. Eliminar toda resolução paralela, não apenas o inventário Done original. O gate reduzido C12.1 é histórico. A08 e novas cartas pela fila começam agora.

1. Inventariar App, CPU, Lab/console; retirar modo legado e fallback por operação.
2. Migrar famílias restantes para comandos/continuações, apagar resolvedores antigos e Pending legados; operação não suportada falha explicitamente sem mutação.
3. Extrair regras em Joey.Cards junto às migrações; Core mantém executor, legalidade, estado e scheduler. Não duplicar regra para preservar teste histórico.
4. Aceitar perda temporária de cobertura em vez de manter ou migrar o legado por obrigação. Retirar operações sem produtor, registrar lacunas e reclassificar o manifesto conforme suporte real; CARDS recupera a cobertura depois. Build e CI ativos verdes; sem testes novos por carta.

**C12 fecha quando:** nenhuma entrada de duelo usa resolução legada, nenhuma flag/fallback seleciona esse caminho, não há resolvedor duplicado nem segunda fila de regras; build e CI ativos aprovados. Relatar caminhos restantes.

[Histórico](CARDS.md#c12--migrar-famílias-done-para-a-fila-de-ações).


<a id="c12"></a>

**Política vigente (26/11/2026):** C12 é limpeza arquitetural. Não exigir migração de cartas, preservação de cobertura, teste individual ou paridade nativa como condição para retirar o legado. Operações sem produtor falham explicitamente sem mutação; reclassificar cobertura e devolver lacunas ao backlog CARDS. Os relatos seguintes são históricos. [Critério vigente](../../../PLANS.md#c12--fila-única-sem-legado).

O histórico abaixo registra os gates e estados vigentes em cada entrega, inclusive os requisitos anteriores de paridade; não deve ser interpretado como bloqueio adicional ao gate reduzido. #177 incorporou os persistentes de #150, #179 integrou Polymerization/Fusion Gate. Manter esses resultados e os testes existentes.

### C12 — Encerramento: sem segunda fila de regras (29/11/2026)

As filas auxiliares `queuedDeckSearches` e `queuedEffectDecisions` foram apagadas
(ACTIONS A10.13–A10.15): gatilhos de cemitério, recrutadores, Spear Cretin,
buscadores de ritual e Revival Jam são classes em `Joey.Cards` executadas pela
fila de ações. Critério de fechamento atendido; build, suíte ativa (51659) e
fumaça 60/60 verdes. Caminhos restantes (não paralelos, mas por catálogo de ID):
famílias FLIP, magias de busca, resposta à invocação (Trap Hole), rituais e
fusões; migram para classes em A10.

### C12 — Descarte obrigatório somente por comando (28/11/2026)

Removido `Duel.DiscardForEndTurn`, que movimentava cartas, emitia
evento e avançava o turno imediatamente. O único resolvedor de descarte
obrigatório passa a ser `EndTurnDiscardCommand` no executor tipado,
seguido pela resolução de End Phase/avanço e pelos gates existentes.
O atalho interno `EndTurn` ainda usado para preparar fixtures rejeita
mão acima do limite sem alterar a fase; não abre pedido que só o
resolvedor removido poderia atender.

O histórico `EndTurnTests.cs` permanece no repositório como baseline,
mas foi retirado da compilação e runner. `QueuedEndTurnChecks` mantém
a cobertura de infraestrutura A07 e verifica rejeição de índices
inválidos, de novo fim de turno, compra e descarte genérico enquanto
o pedido obrigatório está aberto. Sem novas regras ou promoção de carta.
Demo.cs: 2685 → 2664 linhas. CI obrigatório antes da integração.

Restam os atalhos internos Draw/EndTurn/NextTurn e os resolvedores
legados de invocação, ativação, batalha e escolhas, além de Pending*
compartilhados. Os primeiros são usados por fixtures ativos de CPU,
apresentação e scheduler; substituir a preparação por checkpoints
explícitos ou setup tipado, sem criar mecanismo paralelo para limpar
trace/reconfigurar gate. C12 segue parcial.

### C12 — Compra de turno e Standby por uma única fila (28/11/2026)

Removidos do Core `Duel.Draw` e `ResolvePostDrawStandbyEffects`.
`TakeTurnDraw` continua como primitivo privado do executor de
`TurnDrawCommand`; a oportunidade de Standby subsequente é composta
por `ResolveStandbyRevivalCommand`, invocação especial, continuação
de posição e LP existentes. Nenhum novo efeito de carta ou mudança
de política de fase. Demo.cs: 2664 → 2625 linhas.

Fixtures de CPU, ataques e FLIP que preparavam mãos por compra direta
passaram a admitir e drenar TurnDrawCommand na fila do próprio duelo;
quando há gate, configurá-lo antes da preparação e liberar essa
preparação. Os testes delimitam o trecho observado por offset do
trace, sem apagar entradas, substituir fila ou alterar autorização.
O helper transitório HistoricalTurnDrawFixture existe apenas no
assembly de testes para compilar os fontes históricos ainda opt-in;
ele também usa a fila, rejeita uso na suíte padrão e não preserva
a semântica antiga de configuração após mutações. A suíte histórica
não foi validada e será retirada da compilação por fatias. Sem
restabelecer o resolvedor antigo. CI integral obrigatório.

Restam EndTurn/NextTurn e ResolveDestinyBoardEndPhase, além dos
resolvedores de batalha, invocação, ativação e escolhas. Preservar
AdvanceTurn e PlaceEndPhaseMessage, usados pelo executor tipado.
C12 permanece parcial.

### C12 — Encerramento e avanço de turno somente pela fila (28/11/2026)

Removidos `Duel.EndTurn`, `NextTurn` e
`ResolveDestinyBoardEndPhase`. Os primitivos privados `AdvanceTurn`
e `PlaceEndPhaseMessage` permanecem sob os comandos tipados.
`EndTurnCommand` abre a fase, resolve retornos/limite de mão e
programa a colocação de mensagem ou `AdvanceTurnCommand`.
Nenhum resolvedor de turno alternativo no Core; compra e descarte
obrigatório já foram retirados pelas fatias anteriores.

Fixtures ativos usam `TurnFixture` (admissão real com origem Test,
drain limitado, sem limpar trace) ou checkpoints explícitos para
turnos posteriores. Configurar gate antes da preparação, liberar
essa preparação e delimitar o trecho observado. As extensões de
compatibilidade para fontes históricos ficam exclusivamente em
Joey.Tests, rejeitam uso na suíte padrão e não reintroduzem
mutação direta ou outra fila. Não há promessa de paridade da
suíte histórica, a retirar da compilação por fatias.

PR #269 integrou a compra após CI 46147492719 verde, corrigindo
também as duas compras dos fixtures de importação de deck.
Esta nova fatia exige CI antes de merge. Sem alteração de manifesto
ou alegação de paridade nativa de fases. Restam caminhos diretos
de invocação, ativação, batalha, posição e respostas; próxima fatia:
eliminar a entrada de Battle Phase direta (BeginBattle/EndBattle)
e depois resolvedores de combate, preservando primitivos usados
pelo executor. C12 permanece parcial.

### C12 — Transições da Battle Phase pela fila (28/11/2026)

Removidos `Duel.BeginBattle` e `EndBattle`. A entrada/saída
normal é admitida por `TryQueueBattlePhaseChange` e executada por
`ChangeBattlePhaseCommand`, incluindo os comandos de defesa e
`FinishBattlePhaseCommand` já existentes. Preservados os primitivos
privados `AllowsBattlePhaseChange`, `ApplyBattlePhaseChange` e
`EnterMainPhase2`. O último ainda é chamado pelo resolvedor direto
legado de resposta de ataque (Negate Attack); retirar esse caminho
na próxima fatia de combate, não o confundir com a transição normal.

Fixtures ativos com preparação real usam TurnFixture.Battle e a
mesma fila, antes de fechar o gate; matrizes que observam um ataque
isolado usam DuelCheckpoint com Battle Phase e turno legal.
A05.7 conserva a rejeição de ataque em Main e a entrada tipada,
delimitando o trace de combate por offset. Nenhuma limpeza do trace,
reconfiguração de gate ou segunda fila. Extensões antigas restritas
à suíte histórica opt-in de testes, sem mutação direta.

PR #270 integrado em fb9f46c após CI 46147696121 verde. Esta fatia
aguarda CI integral. Restam Attack/ResolveAttackResponse e a família
de resolvedores de batalha, invocação, ativação, posição e escolhas.
Sem promoção de cobertura ou alegação de fidelidade nativa nova.
C12 permanece parcial.

### C12 — Resolução de combate somente pela fila (28/11/2026)

Removidos Attack, BeginAttackResponse, PassAttackResponse,
ActivateAttackTrap, ResolveDeclaredAttack, CalculateBattle,
DealMonsterBattleDamage, FinishDeferredBattle, ResolveBattleOutcome
e BanishBattlingMonster do Core. Removida a reserva BattleContinuation
e seu campo deferredBattle, inclusive predicados e retomadas em
seletores. IsMarkedForBattleDestruction consulta apenas a reserva
tipada de combate. Negate Attack só encerra a fase por comando
no resolvedor de ataque restante. Demo.cs: 2579 → 2248 linhas.

Preservados os executores de declaração direta/alvo, resposta,
revelação, cálculo, dano, efeitos, remoções reservadas e seleção
pós-batalha. A06 compara o resultado esperado explícito da matriz
de defensor oculto e não o motor removido; o console testa
recrutamento a partir de combate tipado. Adaptação transitória
somente na suíte histórica opt-in, delegando à fila sem mutação
direta ou alteração de gate. Não validar a suíte histórica.
P188 Dimensional Warrior continua Partial: o único resolvedor
histórico de banimento duplo foi removido, e a configuração
de batalha já era recusada pela fila. Manifesto registra isso,
sem alteração de status ou promoção de cobertura.

PR #271 integrado em 9ee59b0 após CI 46150117684 verde.
Esta fatia aguarda CI integral. Restam resolvedores diretos de
invocação, posição, ativação, respostas de invocação e escolhas;
as funções de regra compartilhadas não devem ser confundidas
com entradas paralelas. Próxima fatia: retirar entradas de
invocação/Set diretas e adaptar apenas os fixtures ativos.
C12 permanece parcial.

### C12 — Auditoria de estados pendentes e FLIP legado (28/11/2026)

`PendingSpellTrapTarget` não tinha mais produtor (só era limpo): removidos
o estado, o cancelamento, o ramo da CPU e o seletor morto no App (sem
mudança visual: o ramo nunca era ativado). `RevealMonsterByEffect`, última
entrada direta (revelava e mutava na hora), foi removida. `TriggerFlip`
virou `OpenFlipChoice` e só abre escolhas (destruir, devolver, recuperar,
recrutar, pares S/T); os casos que mutavam direto (LP, banimento e dano,
moer, Ladybug, compra opcional, compra e descarte, Morphing Jar e #2) já
eram tratados antes pela fila e foram apagados, junto com três auxiliares
mortos (IDE0051). Demo.cs: 1549 → 1325 linhas.

Demais `Pending*` têm produtor e resposta pela fila (seleção para mão ou
campo, alvos de FLIP, respostas de invocação/ataque, decisões, fusão,
descarte de fim de turno); a fumaça de 60 duelos não encontra trava.
Restam duas filas auxiliares de regras, `queuedDeckSearches` e
`queuedEffectDecisions`: serão absorvidas pelos passos com pausa de A10.
Manifesto sem reclassificação: os caminhos removidos já não eram usados
por App/CPU; divergências de cobertura serão corrigidas pelos duelos com
o executável real (A09).

Validação: suíte ativa 51604 checks, 0 falhas; `RE/scripts/duel_smoke.sh 1 60`:
60/60, 1479 ataques. Cinco arquivos históricos saíram da compilação.

### C12 — Últimas entradas diretas retiradas (28/11/2026)

Removidos de `Duel` os 11 resolvedores internos que só testes
chamavam: `Equip`, `Play`, `ResolveCardSelection` (3 sobrecargas),
`SelectBatchCard`, `SelectFlipSpellTrapTarget`, `ResolveSpellTrapTarget`,
`PassSummonResponse`, `ActivateSummonTrap`, `ResolveFlipTarget`,
`ResolveEffectDecision` e `ResolveFusionSummon`. Em seguida o analisador
IDE0051 apontou 10 membros privados mortos (resolvedores legados de
alvo S/T, wipe, compra, LP e campo), também removidos. Demo.cs:
2102 → 1549 linhas. App, CPU e Lab já usavam apenas a fila.

Suíte ativa ajustada em três arquivos (equipamento e busca do Sangan
pela fila; comparação com o legado trocada por valores esperados).
52 arquivos históricos que chamavam os resolvedores removidos saíram
da compilação (`Compile Remove`, fonte preservada), assim como o bloco
histórico embutido de `Program.cs` (`HistoricalInlineChecks.cs`). A
suíte histórica já não completava (parava na checagem 43).

Validação: suíte ativa 51606 checks, 0 falhas; testes Python offline
verdes; `RE/scripts/duel_smoke.sh 1 60`: 60/60, 1479 ataques.

Resta para fechar C12: confirmar que não há segunda fila de regras nem
estados `Pending*` sem produtor e reclassificar o manifesto pelo suporte
real da fila (cartas Done cujo efeito só existia no caminho removido).

### C12 — Posição manual e ativação de Set somente pela fila (28/11/2026)

Removidos `Duel.ChangePosition`, `ActivateSetSpell` e
`ActivateSetFieldSpell`. App e CPU já usavam `TryQueueChangePosition`,
`TryQueueActivation(fromSet)`, `TryBeginQueuedFusionSelection` e
`TryQueueFieldSpellActivation`; Destiny Board e Royal Command têm o
produtor persistente. FLIPs fora de `CanQueueFlip` continuam recusados
explicitamente, como já eram no App/CPU; sem mudança de manifesto.
Preservados `CommitManualPosition`/`FinishManualPosition` do executor.
Demo.cs: 2218 → 2106 linhas. Fixtures: `TurnFixture.ChangePosition`,
`ActivateSet` e `ActivateSetField` pela fila (origem Test). Suíte ativa:
51586 checks, 0 falhas. Suíte histórica opt-in não validada.

Restam, internos e chamados só por testes: `Equip`, `Play`,
`ResolveCardSelection`, `SelectBatchCard`, `SelectFlipSpellTrapTarget`,
`ResolveSpellTrapTarget`, `PassSummonResponse`, `ActivateSummonTrap`,
`ResolveFlipTarget`, `ResolveEffectDecision` e `ResolveFusionSummon`.
Resolvedores privados que só esses caminhos usavam devem ser apagados
na mesma limpeza. C12 permanece parcial.

### C12 — Invocação Normal e Set somente pela fila (28/11/2026)

Removidos `Duel.Summon`, `SummonLeftmost` e `SetFromHand`. App e CPU
já usavam `TryQueueNormalPlacement`/`TryQueueSpellTrapSet`; o único
resolvedor de invocação/Set normal passa a ser `PrepareNormalPlacementCommand`,
`SummonCommand`/`SetCommand` e `FinishNormalPlacementCommand`. Preservados
os primitivos privados `CommitNormalPlacement`, `FinishNormalPlacement` e
`CommitSpellTrapSet`, usados pelo executor. Demo.cs: 2268 → 2218 linhas.

Fixtures usam `TurnFixture.Summon/SummonLeftmost/SetFromHand` (admissão
real com origem Test e drain limitado). Ativos ajustados: gate e sessão
de console configurados antes da preparação, tributos como ocorrências
rastreadas e trechos observados delimitados por offset. O wrapper
histórico `CreatePrimitiveActionQueue()` sem argumentos devolve a fila
já selada quando a configuração padrão coincide; nunca troca gate nem
concede lab edits. Suíte ativa: 51586 checks, 0 falhas (Fedora/.NET 10).
Suíte histórica opt-in reescrita mecanicamente, não validada. CI pendente.

Restam `ActivateSetSpell`, `ActivateSetFieldSpell`, `Equip`, `ChangePosition`,
`ResolveCardSelection`, `SelectBatchCard`, `SelectFlipSpellTrapTarget`,
`ResolveSpellTrapTarget`, `PassSummonResponse`, `ActivateSummonTrap`,
`ResolveFlipTarget`, `ResolveEffectDecision` e `ResolveFusionSummon`,
todos `internal` e chamados apenas por testes. Próxima fatia: posição
manual (`ChangePosition`) e ativação de Set. C12 permanece parcial.

### C12.1 — Estado anterior à decisão de redução do gate

Rituais, fusões de Polymerization/Fusion Gate e janelas de armadilha já
têm produtores na fila em recortes documentados. O App ainda ativa a
fila por `--queued-actions`. App e CPU chamam o ataque legado quando o
produtor enfileirado recusa a jogada. O combate básico
com alvo admite os 264 normais de C13 e conserva os IDs explícitos do
piloto inicial, seis recrutadores elementais e quatro FLIPs. Os testes
comparam cada normal com o legado nos dois lados, atacando, defendendo
de face para cima ou em defesa oculta e como aliado em ataque direto.
Masked Sorcerer e Bistro Butcher já executam suas compras após dano de
batalha pela fila. P168 também executa os efeitos de LP após a remoção
de batalha antes de oferecer as cópias. Sangan e Witch of the Black
Forest usam após batalha o mesmo produtor obrigatório de busca de
P006. Restam outros gatilhos de remoção, FLIPs e campos com contínuas
fora do piloto.

Para fechar o C12 completo após o gate reduzido, retirar os resolvedores
legados equivalentes do caminho padrão, desacoplar seus `Pending*` de
`ActionsBlocked` e registrar a redução de Demo.cs por fatia. Regras de
cartas sem equivalente jogável continuam nos IDs próprios.

### C12 — Posse intrínseca da fila (28/11/2026)

Cada `Duel` constrói uma única `ActionQueue`, imediata e sem
privilégios de laboratório por padrão. `Actions` devolve essa referência;
`ConfigureActionQueue` permite ao host escolher gate e privilégios uma
vez antes da exposição/admissão/continuação/Tick. O alias histórico
`CreatePrimitiveActionQueue` configura a mesma instância, nunca cria outra.
App e Lab configuram explicitamente quando precisam de gate gráfico ou
edições privilegiadas; headless e CPU não dependem de anexação. O console
`Attach` reutiliza a fila e não pode trocar gate nem elevar privilégios,
inclusive em duelo novo; use a configuração explícita ou a criação de
sessão de laboratório antes de expor a fila.

Retirados os predicados de existência que condicionavam ataque,
atributos contados e seletores. Preservados predicados de posse do pedido,
ocorrências e admissões. Testes de infraestrutura em ActionQueueChecks:
identidade, ausência de mutação na admissão, gate, configuração única e
privilégios do console. Sem alteração deliberada de regras de cartas ou
manifesto; comparações com o nativo e CI obrigatórios quando aplicáveis.

CI 46144985857: build e verificações Python/Node passaram; a suíte
C# parou na expectativa histórica de CPU sem fila. As duas expectativas
de ausência de fila em CpuDuelChecks foram substituídas pela admissão
intrínseca, mantendo as verificações de não mutação e de bloqueio.
App/Lab passaram a usar Actions ou ConfigureActionQueue também nos
reviews, comparadores e exportadores; alias CreatePrimitiveActionQueue
e overload Step(duel, bool) agora são internos para a suíte histórica,
não API de produção. Nova validação integral pendente.

Esta fatia não remove os mutadores legados, nem transforma automaticamente
os estados Pending* em comandos; o C12 permanece parcial. Próxima fatia:
retirar entradas internas sem consumidores modernos, preservando helpers
do executor e ajustando a compilação dos testes históricos em vez de
manter resolução paralela.

### C12.1 — Fila padrão

O App cria a fila ao iniciar duelo local ou Alpha. `--duel-headless`
também processa a fila, e o produtor padrão da CPU usa a fila anexada
pelo duelo. `--legacy-actions` seleciona o modo anterior. A flag
`--queued-actions` continua compatível com o padrão.

Compatibilidade transitória no modo padrão:

- Ataque fora das configurações admitidas pelo piloto, como FLIP de
  batalha ainda legado, certos combatentes, espectadores e contínuas.
  App e CPU só recorrem ao legado após uma indicação de configuração
  não suportada, com fonte e alvo rastreados e antes da admissão.
  Remover à medida que A06/C12 integrar esses caminhos.
- Ativações sem produtor de fila e respostas de seleção, armadilha ou
  efeito que ainda pertencem a um produtor legado. O App seleciona o
  produtor pela família da carta ou pelo tipo e origem da solicitação
  antes de tentar admitir. A CPU também escolhe pelo pedido pendente.
  Retirar os ramos equivalentes conforme forem migrados os produtores
  que abrem esses pedidos.

`Demo.cs` 2607 → 2607 linhas. A fatia muda a escolha de produtor no
App/CPU e preserva o comparador explícito para a etapa de remoção.
O smoke sem janela exercita o mesmo inicializador em Classic e
Instant. Os testes cobrem admissão, recusa sem fallback em fila
ocupada, alvo inválido ou ocorrência sem rastreamento, e 30 seeds do
Alpha por modo com o DAT local, incluindo fusões. O gate reduzido
fechou no commit `852c06c`. A cobertura de referência é 440 de
771 cartas Done e 9 Partial.
[PR #208](https://github.com/ffdiego/YugiRE/pull/208) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45827305917).

### Histórico das fatias

Reexpressar FLIP, seleções, P037/P039/P092, armadilhas e fusões como comandos (invariantes 1–5). Registrar aqui as cartas implementadas fora da fila enquanto `A02` não existir. Dívida inicial inclui as famílias dos lotes 6–14 (ver nota de consolidação abaixo), além das famílias listadas neste item.
  Dívida adicional: 21 equipamentos P025 (C04), fluxo legado de mão a migrar. Fatia C12: dez magias LP já têm admissão e executor opt-in para mão/Set, ainda falta migrar os produtores UI/CPU. [Contrato](../../../docs/cards/c12-queued-lp-spells.md). Pot of Greed e Upstart Goblin também usam admissão opt-in mão/Set, gasto separado e compras individuais; [C12 compra](../../../docs/cards/c12-queued-draw-spells.md). P037/P039/P092: nove magias de destruição de monstros migradas ao executor opt-in mão/Set, com vínculos e gatilhos após lote; [C12 wipe](../../../docs/cards/c12-queued-monster-wipes.md). P094/P141: Duster e Heavy Storm migradas, uma destruição por S/T ou FIELD e limpeza de vínculo; [C12 S/T](../../../docs/cards/c12-queued-spelltrap-wipes.md). MST/Remove Trap: consulta de candidatos e admissão por ocorrências, gasto, alvo primário e cascata Destiny Board; prompt bloqueante/UI/CPU pendentes em A06. [C12 seletivas](../../../docs/cards/c12-queued-targeted-spelltrap.md). Man-Eater Bug, Hane-Hane e Penguin Soldier: resposta de Flip Summon na fila, ReturnToHandCommand e cleanup separado; batalha, prompt UI/CPU e seleção de GY pendentes. [C12 FLIP](../../../docs/cards/c12-queued-monster-flips.md). P018: Magician of Faith e Mask of Darkness com recuperação de ocorrência do GY para mão por comando, resposta manual e finalização após gate; deck/batalha pendentes. [C12 GY](../../../docs/cards/c12-queued-graveyard-recovery.md). P006: Sangan/Witch com ocorrências Deck, MoveToHandCommand e ShuffleDeckCommand após transferência bem-sucedida; [C12 busca](../../../docs/cards/c12-queued-deck-search.md). P164: seis recrutadores com resposta opt-in após batalha legada, SpecialSummonCommand Deck → Field e shuffle somente após sucesso; [C12 recrutamento](../../../docs/cards/c12-queued-elemental-recruiters.md). P168 (Nimble Momonga/Giant Germ) e Bubonic Vermin: seleção de até duas cópias, invocação face-down quando exigida e shuffle único; efeitos de LP de batalha e FLIP durante ataque continuam legados. [C12 mesmo nome](../../../docs/cards/c12-queued-same-name-recruitment.md). P169: Spear Cretin com respostas obrigatórias dos dois donos, SpecialSummonCommand GY → Field e finalização após gate; [C12 ressurreição](../../../docs/cards/c12-queued-graveyard-revival.md). P165 Sonic Bird/Senju: resposta opcional Deck → Hand reutiliza P006, recusa sem RNG. [Contrato](../../../docs/cards/c12-queued-ritual-search.md). P082/P088: Needle Worm e Hiro's Shadow Scout em Flip Summon manual, mill individual ou draw seguido de descartes por ocorrência e finalização Exodia/deck-out. Bistro Butcher/Masked Sorcerer aguardam dano de batalha na fila (A07). [C12 deck flow](../../../docs/cards/c12-queued-flip-deck-flow.md). Greenkappa/Tornado Bird e Four-Starred Ladybug: par S/T/FIELD e wipe de Level 4 em Flip Summon manual; [contrato](../../../docs/cards/c12-queued-flip-field.md). P051/P052: banimento individual de Deck/Hand e dano após pagamento completo em Flip Summon manual; [C12 banish](../../../docs/cards/c12-queued-flip-banish-burn.md). Morphing Jar #2: ReturnToDeckCommand reservado, shuffle por dono e escavação por cota com SpecialSummon/SendToGraveyard individuais; [C12 Jar #2](../../../docs/cards/c12-queued-morphing-jar-2.md). C16: seis procedimentos Partial de invocação inerente por banimento GY, 0059DEF0/00599E30, comando Hand → Field com custo reservado; efeitos pós-invocação e UI/CPU pendentes. [Contrato](../../../docs/cards/c16-queued-graveyard-banish-summon.md). 1515/1516/1518: modificadores de batalha nativos em 0056DD30, invocação por fila e combate testado; Done no escopo headless após CI. [C16 atributos](../../../docs/cards/c16-elemental-battle-attributes.md). P117/P159/P160 ainda sem resolvedor; coleta direcionada `RE/scripts/completed/16-cards-revival-spells-ghidra.sh` e propriedade/controle/vínculos a coordenar A06/A08. [Lacuna](../../../docs/cards/p117-p159-p160-revival-spells-gap.md).

## C13 — Conferir os 264 Normal com o DAT real

<a id="c13"></a>

`dotnet run --project src/tests/Joey.Tests -- ../passion/data.dat` validou em Fedora/.NET 10 os 264 IDs e seus cenários de invocação, tributo, Set e ataque no sandbox. A execução usou o fingerprint do índice de packs versionado.

## C14 — Confirmar Sea Serpent `classCode=5` e testar P036 em duelo real

<a id="c14"></a>

**Adiado:** DAT local e teste opcional confirmam o código de classe para dois IDs dos packs. A comparação de P036 em duelo nativo permanece pendente. [Evidências](../../../docs/cards/p036-field-spells-sandbox.md).

## C15 — Fatias `Verified`

<a id="c15"></a>

**Adiado:** após massa crítica, comparar famílias e interações em decks dirigidos, com cenários equivalentes, estados, comandos e resultados observáveis; seed quando reproduzível. Um teste de família não promove automaticamente todos os IDs a Verified. Divergências materiais podem antecipar a coleta e devem virar regressões.

## C16 — Seletor de custo de invocação especial por banimento

<a id="c16"></a>

Reutilizar `GraveyardBanishSummonRules`, seleção genérica e zona de banimento para Dark Necrofear (P252), Soul of Purity and Light, Spirit of Flames, Aqua Spirit, Garuda the Wind Spirit e demais membros confirmados da família. Validar filtro, quantidade, identidade, custo atômico, gates e seleção UI/CPU; não declarar implementados gates ainda desconhecidos. [Contrato P252](../../../RE/docs/research/p252-necrofear-control-contract.md). Se A02/A08 já estiverem disponíveis, usar a API de comandos; caso contrário registrar migração em C12. Controle na End Phase fica separado. P253: contrato puro de oportunidade Aqua (Standby adversária) / Garuda (End adversária), produtores 005A76E0/005A4990, callback compartilhado ausente; [contrato](../../../docs/cards/c16-elemental-position-opportunities.md). Roteiro 17 coleta complementar ao 11; integração depende A06/A07/A08. Ambos Partial.

C12.1 integra os produtores CPU e console dos seis procedimentos C16 pelo executor existente. Em modo fila, após tentar a invocação normal, a CPU escolhe a primeira fonte elegível da mão, as primeiras ocorrências elegíveis do cemitério e a primeira zona livre. O console App/Lab aceita as ocorrências escolhidas pelo operador. O teste cobre ambos os lados, cópias, rejeição de custo inválido, origem e o gate entre banimento e invocação. O seletor gráfico reutiliza o produtor. A comparação visual e os efeitos posteriores pendentes continuam no escopo de C16/C17.

## C17 — Controle de Dark Necrofear e Prohibition

<a id="c17"></a>

Pendências distintas: identidade/owner/controller, saída do campo, vínculo e End Phase de P252 (roteiro 10); declaração e efetividade de Prohibition (roteiro 06). Dividir em novos IDs quando houver evidência suficiente. Royal Command permanece Partial; sua cadeia pertence a C06/C07. Não implementar por aproximação.

## C18 — Triagem de risco por slots de callback e mecânica

<a id="c18"></a>

**Objetivo:** orientar o custo de investigação, não substituir a interpretação do DAT ou o teste funcional. Fonte de slots: `RE/docs/evidence/card-callback-catalog.json` (primary, candidate, availability, preparation, target_preparation). A proposta de 25/11 registra 443 entradas: 0 = 15, 1 = 94, 2 = 134, 3 = 146, 4 = 47, 5 = 7. Contagens reproduzidas em 25/11 cruzando os 269 perfis com os 443 registros de callback do catálogo versionado; não representam os 771 IDs jogáveis.

| Slots preenchidos | Risco inicial |
| --- | --- |
| 0 | Indeterminado; revisar |
| 1 | Baixo |
| 2 | Médio |
| 3–5 | Maior |

Ajustar pelo comportamento: dano/cura/compra simples e bônus fixo tendem a baixo; busca/FLIP com seleção a médio; correntes/negação, controle, efeitos contínuos com timing complexo, vitória especial ou texto ambíguo a maior. Um único callback não prova simplicidade; muitos callbacks não provam complexidade. Divergência observada aumenta a prioridade de investigação e vira teste de regressão.

**Fluxo:** cruzar por resource ID (não índice interno), preservar os casos sem correspondência e os status de playability; acrescentar risco inicial, risco ajustado, justificativa e lacunas à taxonomia C01. Começar pela descrição local e evidências existentes; usar o SQLite cumulativo/bundles antes de pedir Ghidra. Para dúvidas materiais, investigar os predicados availability/candidate e demais callbacks pertinentes por família, agrupando apenas as lacunas em RE/scripts/pending. Não exigir exportação de todas as cartas de risco maior, nem promover uma hipótese a Verified. Se a dúvida impedir regra confiável, registrar Partial/Pending e seguir com outra família. Não versionar texto proprietário do DAT.

**Pronto quando:** a classificação é reproduzível e testada (incluindo 0 slots, IDs ausentes e ajustes por mecânica), com contagens auditáveis, exemplos, justificativas e fila de dúvidas direcionadas. C18 pode avançar antes de C12.1 como triagem/testes independentes; nenhuma nova implementação de cartas antes do gate. Depois, usar o risco para ordenar lotes e registrar testes por ID/família, sem tornar C18 inteiro pré-requisito de uma carta clara.

### C18.1 — Inventário reproduzível e triagem semântica opcional

Base `66f1fe1`, catálogo versionado e pack-index (771 entradas únicas nesta revisão). O cruzamento exato por resource ID e manifest vigente encontrou:

| Slots | Pending | Partial | Done |
| --- | ---: | ---: | ---: |
| 0 | 12 | 0 | 2 |
| 1 | 58 | 2 | 29 |
| 2 | 74 | 0 | 41 |
| 3 | 88 | 2 | 45 |
| 4 | 36 | 5 | 5 |
| 5 | 6 | 0 | 1 |
| Sem registro | 48 | 0 | 317 |

Sem Verified nesta base. Dos 48 Pending sem registro, 31 pertencem ao pack Joey e todos são classificados Effect no inventário de subtipos. Ausência de registro NÃO prova ausência de efeito; revisar regras por ID e callbacks globais existentes antes de solicitar Ghidra.

`python RE/scripts/card_effect_risk.py` cruza os metadados públicos sem DAT/EXE e escreve somente IDs, slots, risco inicial, status atual e motivos em scratch. `python RE/scripts/card_effect_risk.py --taxonomy scratch/card-taxonomy.json --pack joey` usa C01 real (valida fingerprints/referência) e eleva risco por famílias detectadas. Não baixa risco alto automaticamente e distingue ausência de registro, zero slots e Normal. O campo `reviewResourceIds` orienta a revisão, não prescreve extração nativa. O C01 é triagem lexical: vitória especial, timing contínuo, custos e efeitos específicos ainda exigem leitura semântica do texto local; nenhum resultado automático serve como ruling. O script não altera o manifesto, o catálogo nem as badges. Sem C01 local, a classificação semântica permanece explicitamente não avaliada. Testes offline em `RE/tests/test_card_effect_risk.py` cobrem joins, fingerprints, risco, registros inválidos e a distribuição real. CI pendente na criação do PR.

No fechamento de C12.1, o C01 local e os estudos estáticos produziram
4 Pending de risco baixo, 121 de risco médio e 197 de risco alto,
além de 9 Partial de risco alto no conjunto de 771 cartas. No pack
Joey, 1 Pending baixo, 68 médios e 134 altos, além de 7 Partial altos.
Os relatórios `scratch/c12-c18-risk-all.json` e
`scratch/c12-c18-risk-joey.json` permanecem locais.

### C18.2 — Reutilizar a campanha estática antes de pedir Ghidra

Cruzamento adicional sobre `66f1fe1`: 15 JSONL, 998 IDs sem duplicatas, 133 famílias. Entre as 331 entradas Pending/Partial do manifesto, 183 têm registro Mapeado, 127 Parcial, 1 Pendente e 20 não aparecem nos JSONL (ver estudos anteriores em [reconciliação](../../../RE/docs/research/card-static-sweep/reconciliacao.md); ausência no JSONL não é ausência de evidência). Status estático nunca promove playability.

As 60 entradas inacabadas sem slots úteis já estão nos JSONL: 48 sem registro (33 Mapeado, 15 Parcial) e 12 com slots nulos (9 Mapeado, 2 Parcial, 1 Pendente). O script agora cruza os 15 estudos e inclui fonte/família/status/lacunas por ID, contagem de pendências por família e pisos semânticos conservadores para as famílias auditadas sem slots. Não exporta descrições nem duplica os estudos. C18 continua Parcial até a execução do C01 real e a revisão dirigida dos riscos por família.

**Candidatos para depois de C12.1, não executar ainda:**
- Atributos derivados: Machine King, Shadow Ghoul, Lava/Swamp Battleguard, Harpie's Pet Dragon, Buster Blader, Muka Muka, Flash Assailant, Dark Magician Girl e Wodan (406/367/553/11/385/808/515/1111/759/234). Os dez efeitos estão Mapeado; reutilizar recálculo, não comandos que alterem ATK base. Nuvia, Boar Soldier, Pumpking e Maha Vailo têm restrições/lacunas adicionais (lotes 10/11); não promover por semelhança.
- Standby LP: Spirit of the Breeze, Dancing Fairy, Cure Mermaid, Marie the Fallen One (1437/1438/1441/1446), todos Mapeado. Depende da passagem de fase A07 e de emissão por ocorrência.
- Retorno/posição de fase: Sinister Serpent, The Wicked Worm Beast, Dark Zebra (474/22/1113), Mapeado; requer Standby/End e escolha/gate aplicável.
- Combate, controle, proteção, invocação restrita e Toons dependem dos contratos de ACTIONS; não antecipar com bypass. The Unfriendly Amazon (1431) continua Pendente estático; usar DAT/SQLite primeiro e coleta dirigida apenas se material.
- Exodia (20) é Pending no manifesto nesta base apesar de regra central Mapeado. Conferir escopo realmente acionável e testes (inclusive fila e término) antes de qualquer promoção; não contar esta revisão como implementação.

### C12.1 — Produtores FLIP de par S/T (Greenkappa e Tornado Bird)

Greenkappa (585) e Tornado Bird (1521) já têm executor de par tipado, incluindo FIELD e limpeza de vínculos. UI/CPU passam pelo produtor compartilhado quando o prompt pertence à fila. A primeira seleção mantém a ocorrência exata e permite desmarcar; segunda seleção distinta admite os dois alvos, sem movimento imediato. Em rejeição, não chama o resolvedor legado; substituição do primeiro alvo invalida a seleção sem movimentar o segundo. Combate legado permanece separado. Testes ampliam QueuedFlipFieldChecks para FIELD, seleção/desmarcação, stale, busy, ambos os lados e origem CPU; gates e limpeza de equipamento existentes preservados. Demo.cs 2623 → 2623 linhas. Sem carta nova, sem alteração de manifesto, CI obrigatório. Coordenar com #150 e demais produtores C12.1; default continua opt-in.

### C12.1 — Auditoria de gate sobre PR #150

Inspeção do head `bae311a` do draft #150, sem editar a branch reservada. CI do head passou; GitHub recusou merge enquanto draft. O título não significa gate fechado. Evidências de código:
- `src/Joey.App/Program.cs:41`: fila ainda opt-in (`args.Contains("--queued-actions")`).
- `src/Joey.App/DuelScreen.cs:199–216, 418–425, 553–559`: ativação fixa e seletiva já têm produtores específicos, mas fallback `Play`/`ActivateSetSpell` e `BeginFusionGate` continuam legados. Não remover fallback sem paridade das famílias jogáveis.
- `src/Joey.Core/Cpu/CpuDuelController.cs:203–232, 317–330`: caminho de Fusion Gate ativo/fusão e ataques ainda chamam métodos legados nesta branch; coordenar #137/#140/A09 antes de alterar.
- `src/Joey.Core/Duel/DuelActionQueue.cs:92–139`: dispatcher da fila cobre compra, LP, busca, wipes, persistentes e Fissure com mínimo único; empate de Fissure exige escolha explícita. Conferir integração UI/CPU dos seletores e outras ativações existentes, não assumir que executor implica produtor.
- `src/Joey.Core/Duel/Duel.cs`: 2616 linhas no head #150; `ActionsBlocked` ainda inclui `LegacyActionsBlocked`. Nenhuma linha removida nesta auditoria/triagem, nem mudança de comportamento.

Próximo passo C12: responsável do #150 deve concluir/revisar a fatia, reconciliar com a main e PRs ACTIONS; validar defaults, disponibilidade e escolhas, ordens de comandos e rejeições sem fallback mutante em regressões UI/CPU. Não marcar item 1 fechado nem iniciar novas cartas nesta rodada.

### C12.1 — Produtores de seleção de monstros FLIP (P072 e bounce)

Man-Eater Bug (500), Hane-Hane (540) e Penguin Soldier (601) usam o executor tipado existente também via UI/CPU. O primeiro alvo opcional é apenas seleção de interface, guarda a ocorrência e não altera zonas; a resposta final (0/1/2 para Penguin; 1 para os demais) é um comando, com limpeza e gate já existentes. Rejeição de resposta não cai no legado; troca por outra ocorrência do mesmo ID invalida a escolha. CPU preserva sua preferência por alvos adversários e origem Cpu. A posse do prompt é separada do estado ocupado da fila. O combate legado diferido permanece no caminho anterior; o produtor também reconhece os pilotos de FLIP em batalha já reservados pela fila. Nenhuma carta nova.

Testes em QueuedMonsterFlipTargetChecks: ambos os lados, três cartas, seleção stale, duplicata, busy, zero/um/dois alvos, troca da ocorrência, execução e origem CPU. Demo.cs 2623 → 2623 linhas (não se remove legado ainda; reutilização do executor). CI obrigatório; gate C12.1 permanece aberto. Coordenar alterações próximas em DuelScreen/CPU com #150 e ACTIONS.

### C12.1 — Produtores de seleção Deck/GY → Hand (P006/P165/P018/Fusion Sage)

Base `bd4dc3e`. A janela CardSelectionScreen e a CPU usavam ResolveCardSelection/SkipOptionalCardSelection mesmo para prompts com executor tipado. Fusion Sage é exclusivo da fila e o clique legado era recusado; os demais podiam mutar imediatamente. Novo adaptador `DemoQueuedHandSelection.cs` compartilha admissão Player/Cpu, preserva a identidade da requisição e da ocorrência no índice mostrado, e nunca recorre ao legado após rejeição ou fila ocupada. P006 Sangan/Witch, P165 Sonic Bird/Senju, P018 Magician of Faith/Mask of Darkness e Fusion Sage (C02.2) usam a resposta existente quando no escopo suportado. P018 permanece restrito ao FLIP manual Main; batalha legada com deferredBattle, Deck→Field, GY→Field e escolhas múltiplas não são migradas nesta fatia. Sem novas cartas. Não alterar layout visual.

Teste: estende QueuedDeckSearchChecks e QueuedGraveyardRecoveryChecks para ambos os lados, duplicatas, resposta stale, escolha inválida, não mutação na admissão, bloqueio de segundo clique e origem CPU. Os checks de executor/gate/shuffle existentes permanecem. CI requerido. Demo.cs 2623 → 2623 linhas (adaptador novo, nenhum resolvedor legado removido nesta fatia; preservar comparadores legados até C12 fechar). PR #150 também toca CPU em outras regiões; reconciliar sequencialmente. Gate C12.1 permanece aberto.

### C12.1 — Produtores de seleção Deck/GY → Field (P164/P168/P169/Bubonic Vermin)

Base `269ac62` (#161 integrado). Novo `DemoQueuedFieldSelection.cs`: produtor compartilhado de seleção de recrutas (P164), até duas cópias (P168), Bubonic Vermin e revival obrigatório de Spear Cretin (P169). UI mantém escolhas parciais por ocorrência em memória local da janela, sem mutar Deck/campo ou a lista de seleção legada; Done/Skip e clique final usam os comandos existentes. CPU escolhe no máximo as vagas disponíveis e admite o lote completo. Preserva posição fixa de recrutamento, opção Set DEF de P169, zero seleções quando permitido, identidade, shuffle após sucesso e apresentação por comando. Inclui P164 após batalha concluída (inclusive piloto já suportado); batalha FLIP ainda diferida continua legado até ACTIONS concluir. Não altera layout, motor de combate, manifest nem cobertura.

Checks estendidos: QueuedDeckRecruitmentChecks, QueuedGraveyardRevivalChecks, QueuedSameNameRecruitmentChecks e QueuedRitualSearchChecks (resposta opcional P165 do #161). Ambos os lados, escolhas inválidas, cópias, 0/1/2, posição, gate e CPU. Demo.cs 2623 → 2623; produtores migrados, resolvedores legados preservados para caminhos ainda não migrados. CI obrigatório. Gate C12.1 continua aberto.

### C12.1 — Ativação Fusion Sage de mão e Set

Fusion Sage (1040/P134) já tem executor e o produtor de resposta obrigatória do #161. O App agora consulta a mesma disponibilidade do produtor para mostrar a ativação de mão e admite mão/Set pela fila. CPU admite a fonte legal e responde pelo fluxo existente. O gate de apresentação recebe a projeção da ativação antes do gasto. Testes C# cobrem ambos os lados, mão/Set, alvo inexistente, fila ocupada, projeção e ativação seguida de busca com CPU. Demo.cs 2622 → 2622 linhas. Sem lógica de carta nova ou alteração de cobertura. O gate C12.1 continua aberto.

### C12.1 — Produtores Fissure de mão e Set

Fissure (1001) usa o executor seletivo existente. App admite mínimo único pelo dispatcher e, em empate, mantém a ocorrência da magia e oferece somente os alvos válidos do mesmo grupo. O clique revalida fonte e alvo no Core; Backspace fecha a escolha. CPU registra a primeira ocorrência válida como escolha explícita pelo mesmo produtor. A apresentação reutiliza a projeção de ativação para mostrar a fonte antes do gasto. Sem ampliação de catálogo, alterações de manifesto, mudanças em Demo.cs (2622 → 2622 linhas) ou novos critérios de alvo. #150 cobre outras famílias e deve preservar o produtor ao reconciliar. Testes automatizados cobrem CPU de mão/Set nos dois lados, empate, pose oculta inelegível, admissão, projeção de apresentação e efeito. O gate C12.1 permanece aberto.

A reconciliação preserva a fatia de Fissure já integrada em `b6d7b91`: o mesmo helper de disponibilidade de mão e o produtor CPU conservam Fissure, acrescentando Fusion Sage sem fallback mutante. Novo CI obrigatório; a base antiga de #172 permanece intacta.

### C12.1 — Produtores de magias fixas no App e CPU

O App tinha uma lista de famílias própria e usava `CanActivateFromHand` legado, ocultando executores já existentes para Blue Medicine, Eternal Rest e Giant Trunade. A CPU chamava `Play` diretamente mesmo com fila ativa para magias LP, compra e limpeza S/T. Agora `SupportsQueuedFixedSpell` e `CanQueueFixedSpellActivation` no Core reutilizam validadores dos produtores, incluindo identidade/targets, fonte mão/Set e bloqueio. O App usa a admissão `TryQueueActivation`, sem fallback após rejeição. CPU em modo fila usa os mesmos produtores para LP, compra e limpeza S/T de mão/Set, preservando a heurística anterior (compra deixa uma carta no Deck; limpeza exige vantagem numérica, excluindo a própria fonte Set). Blue Medicine e Giant Trunade já tinham executor; não há efeito novo. Não acrescenta estratégia de uso de wipes de monstros à CPU. A admissão não retorna metadados de movimento legado: apresentação lê a fonte pelo gate A03.

Regressões em CpuDuelChecks: 32 combinações CPU (8 IDs, 2 lados, mão/Set), query sem mutação, busy/face-up, apresentação antes do gasto, LP/compra/retorno/destruição, ausência de alvo/Deck, Raigeki pela admissão App. Demo.cs 2622 → 2622 linhas; resolvedores legados permanecem para o modo legado e famílias não migradas. Sem mudança de manifesto/badges, sem carta nova, sem alteração do default; CI obrigatório. Smoke gráfico local ainda pendente. Gate C12.1 continua aberto; reconciliar #150 antes da migração dos persistentes e restantes produtores.

### C12.1 — Produtores de seleção S/T individual

MST (1079), Remove Trap (1004) e Spiritualism (1539) já possuíam executor tipado. O App agora usa o query de candidatos por ocorrência em mão/Set, incluindo FIELD. A escolha provisória permanece local à UI, sem abrir PendingSpellTrapTarget legado, gastar a fonte ou criar uma segunda fila; bloqueia outros inputs de jogo, cancela por Backspace ou mudança de turno/estado. O clique revalida a ocorrência exata na posição exibida e o produtor revalida a fonte/alvo; rejeição não cai no legado. CPU usa o mesmo produtor e preserva preferência por alvos adversários. A03 recebe snapshot da fonte antes do gasto. Preservadas as restrições do executor, inclusive MST não ativável no turno do Set, Remove Trap face-up e retorno de Spiritualism.

Regressões em CpuDuelChecks: 20 combinações (dois lados, mão/Set, MST/Remove Trap/Spiritualism, FIELD onde legal), gate, origem CPU, ausência de prompt legado, retorno vs destruição e substituição por outra ocorrência de mesmo ID. Demo.cs 2622 → 2622 linhas. Sem cartas novas, alteração de manifesto ou cobertura; fila continua opt-in, legado ainda existe para o modo antigo e outros fluxos. Smoke gráfico pendente. C12.1 permanece aberto.

### C12.1 — Reconciliação de persistentes, P025 e produtores CPU (#150)

Base `15a36f79` (#176 integrado, CI 45656718361 verde). Recuperados os executores, contratos e regressões de #150 sem alterar a branch draft original. As fatias fixas e seleção S/T já integradas (#174–176) permanecem autoritativas; não duplicar seus prompts/testes. FIELD (13 P036 + Fusion Gate), Infinite Cards e Set FIELD passam pelos comandos existentes/recuperados; substituição FIELD envia cada ocorrência separadamente ao GY e revalida a lista antes da ativação. `CommitFieldActivation`, `CommitInfiniteCardsActivation`, `CommitSpellTrapSet` e `CommitEquipmentActivation` compartilham mutações finais com adaptadores sem fila. App usa query de legalidade e gate A03 com destino FIELD correto, inclusive voo Set; o Set stamp de S/T no FIELD é aproximação já documentada em #150, não fidelidade validada.

Equipamentos P025: produtor de mão/Set por ocorrência no App e CPU, incluindo executores dinâmicos já existentes; seleção local guarda candidatos, revalida identidade, permite cancelamento sem custo e não chama legado após rejeição. CPU mantém preferência pelo próprio monstro de maior ATK elegível. CPU em modo fila também admite Normal Summon, monster Set, tributos, Set de armadilhas e mudança manual de posição/Flip Summon pelo mesmo produtor do App. Decisão opcional que fica na fila usa política da CPU independentemente de Ask/Off do humano. O App não repete a apresentação após admissão. Fusion Gate: só ativação, seleção/fusão permanece legada. Não ampliar heurística de outros FIELD/Infinite Cards. Respostas a armadilhas e efeitos de batalha ainda dependem A06.

Regressões recuperadas de #150: 56 combinações de FIELD, substituições, stale e gates, Infinite Cards mão/Set, Set FIELD/S/T, 84 combinações P025 e CPU, Fusion Gate CPU, Normal Summon/Set e Flip/Skelengel nos dois lados. Metadados CPU dos equipamentos ajustados à apresentação única. Demo.cs 2622 → 2615 linhas. Manifesto recebe somente referências de evidência, sem alteração de status/badge. CI novo obrigatório; revisão gráfica local não executada. Gate C12.1 segue aberto: fusão/ritual, decisões de resposta/combate, procedimentos C16 e demais fluxos já jogáveis precisam ser inventariados e reconciliados antes de default.

### C12.1/A06 — Produtores de ataque com alvo

Reconciliação integral de #173 (CI anterior 45621745102 verde) sobre main `d45553f`, preservando produtores de #177. `TryQueueAttack` reúne ataque direto e com alvo nos pilotos existentes, reutilizado por App, CPU e console. O gate diferencia a mira já executada pelo jogador do cue completo de CPU/console. Regressões de App e headless, ambos lados, Classic/Instant, trace e estado final. Não ampliar regras de combate nesta fatia. Fora dos pilotos, `Attack` legado ainda existe; não declarar paridade/default. Demo.cs 2615 → 2615 linhas. Novo CI obrigatório; não altera cobertura/Verified.

### C12.1 — Fusão: Polymerization e Fusion Gate

Base `a975b26` (#178 integrado). A janela existente continua produzindo escolha sem gasto; a validação de receita/material/destino foi extraída de DemoFusion para compartilhar com o comparador legado. A confirmação App/CPU admite PrepareFusionSummon por requisição e ocorrências exatas (incluindo FusionDeck, anexado ao enum sem renumerar zonas). Após a prévia A03, Polymerization gasta a fonte; cada material da mão/campo emite SendToGraveyard ou Banish para Fusion Gate; cada vínculo/LP decorrente tem seu comando e gate; SpecialSummon move o resultado exato do Fusion Deck; FinishFusionSummon abre gatilhos somente depois de toda a fila drenar. Gate próprio/adversário fica ativo, banimento não dispara gatilhos de GY. Materiais não são destruição nem tributo. A fila admite a resposta somente durante a requisição exata; mudanças antes da execução rejeitam sem gasto, alterações externas durante lote reservado faultam em vez de prosseguir com pagamento parcial. Invocação do FusionDeck e banimento de campo não são autorizados fora do lote reservado. CPU preserva escolha de maior ATK e materiais sugeridos, não retorna metadados de animação legados.

Regressões: 12 combinações fonte/lado/posição com resultado duplicado, campo oculto, gate antes de gasto, stale antes/depois de admissão, trace, CPU nos dois lados, gatilho Witch após colocação. Demo.cs 2615 → 2618 (contrato de snapshot V11); DemoFusion conserva comparador legado e compartilha validação. Sem cartas novas, sem alteração de cobertura/default. Não afirma timings nativos nem integração V11; validação gráfica e reconciliar PR #143 pendentes. CI obrigatório. Próximo: ritual/C16, respostas de armadilhas/combate, inventário de bypass restante antes do gate C12.1.

Complemento: primeira CI 45678471983 verde. Caso de Gate adversário/equipamento falhou na fixture (contexto de equipamento omitido); corrigido sem alterar elegibilidade. Incluído contrato `DuelSpecialSummon.FusionMaterials` do #143 em ambos os caminhos, com materiais imutáveis na ordem escolhida e teste por referência no executor. Facilita reconciliação V11 sem depender do resolvedor legado. Ainda não integra a camada Draw/áudio de #143; sem claim de fidelidade. Regressões de comandos nus e vínculo de equipamento separado. Novo CI obrigatório.

### C12.1 — Invocação inerente de C16 pela CPU e pelo console

Base `067aa87` (#179). CPU em modo fila e console App/Lab usam `TryQueueGraveyardBanishSummon` com origens distintas. Cada custo aguarda o próprio gate antes da invocação. SQLite v6 validado pelo hash e fingerprint do EXE. As funções `0059DEF0` e `00599E30` constam nas decompilações, nas funções suplementares e nas janelas de assembly. A heurística CPU é do sandbox. No Lab com DAT local, Dark Necrofear foi invocado em defesa aberta após três banimentos de Kuriboh por ocorrência, na ordem selecionada. `Demo.cs` tem 2618 linhas antes e depois. O comparador legado P252 continua disponível para os testes. Próximas lacunas do gate C12.1 incluem o seletor gráfico C16, rituais e respostas de combate/armadilhas. CI obrigatório.

### C12.1 — Seletor clicável de C16

Base `3b0eaa7` (#180). A ação da mão abre a lista de custos quando a
fila pode admitir o monstro. O clique registra a ocorrência localmente.
Ao completar o custo exato, o App usa o mesmo produtor da CPU e do
console. A lista usa os modos 7–9 de `0040C940`; o branch default de
`0043A060` escolhe `selectlist`. Consultados o SQLite v6 e o
disassembly no EXE de mesmo fingerprint. O adaptador usa o Draw, os recursos e a geometria da lista estável de V11. Posição aberta e cancelamento reutilizam
controles provisórios. O teste App sem janela passa pelo produtor do
clique nos dois lados, em ATK/DEF, com custos de uma a três ocorrências,
desmarcação, cancelamento, bloqueio de mutação na admissão e custo no
trace. Ainda falta comparação pareada do componente e do cursor,
incluindo transições e controles de confirmação originais. Demo.cs
2618 → 2618. O gate C12.1 segue aberto em rituais e respostas de
armadilhas/combate. CI obrigatório.

### C12.1 — Produtor de Ritual na CPU (C09)

A CPU em modo fila usa `TryQueueRitualSummon` para fontes de mão ou
Set. A sugestão preserva a ocorrência do resultado e escolhe um custo
sem tributos redundantes por subtotais de nível e presença no campo. Com campo cheio, tributa
primeiro um material do campo e usa a zona liberada. A política de escolha é do sandbox. O critério
de custo vem do executor e das evidências `00599570/005995E0`.
Testes nos dois lados cobrem mão/Set, vaga livre/campo cheio, cópias,
custo por ocorrência e gate antes da colocação. Demo.cs tem 2618 linhas
antes e depois. O formato de sugestão da CPU ainda espera o produtor
clicável. Sem mudança de heurística no modo legado. CI obrigatório.

### C12.1 — Produtor clicável de Ritual (C09)

O App em modo fila seleciona os tributos da mão e do campo por ocorrência.
A seleção mostra apenas materiais que permitem completar o custo e conserva
a ocorrência do monstro Ritual. Cancelamento, posição e confirmação usam
controles provisórios. O teste de startup sem janela percorre as APIs do
produtor em ambos os lados, de mão e Set, campo cheio e vaga livre, ATK e DEF,
cancelamento, ausência de mutação prematura e pagamento pela fila.
Comparação pareada com o original segue pendente. Demo.cs 2618 → 2618.
Manifesto e cobertura preservados. O gate C12.1 segue aberto.

### C12.1 — Alvo da mudança de posição de Dream Clown

Após a mudança de ataque para defesa, o App, a CPU e o console usam o
seletor compartilhado e admitem um comando de posição tipado. O executor
revalida a ocorrência adversária e usa a destruição e os vínculos da fila.
Royal Command mantém a supressão restrita aos FLIPs. O modo legado continua
disponível para comparação, com execução direta bloqueada enquanto o
seletor enfileirado está ativo. Demo.cs 2612 → 2614 pelo bloqueio transitório.
As regressões cobrem os dois lados, alvo aliado inelegível, Royal Command,
origem CPU/console e ausência de mutação na admissão. Cobertura preservada.
O gate C12.1 segue aberto, incluindo respostas à declaração de ataque.

### C12 — Retirada de execução direta nos produtores gráficos

App admite fases, compra, set, summon, posição, campo, seleção, respostas e fusão exclusivamente pelos produtores tipados; abrir seleção de fusão não move cartas. CPU com fila rejeita prompts legados; modo CPU sem fila e resolvedores Core ainda pendentes. Não manter fallback para recuperar cobertura. Reavaliar Royal Command, Destiny Board e outras ativações sem produtor no manifesto antes do fechamento. Build/CI requeridos.

### C12 — CPU sem motor alternativo

CpuDuelController.Step exige fila anexada e só admite comandos tipados; retirados resolvedores de turno, combate, magia, equipamento, seleção e respostas. O overload booleano obsoleto rejeita false e existe apenas para compilar chamadas históricas ainda não arquivadas. Os checks ativos de CPU preservam admissão/ordem, deck-out e rejeição sem mutação; comparações com legado e duelos sintéticos legados arquivados. Próxima fatia: retirar overload, migrar Lab/SandboxDuelRunner e tornar fila obrigatória no Core, apagando mutadores públicos e estados legados. Não promover cobertura de operações sem produtor.

### C12 — Lab pela fila

SandboxDuelRunner agora admite compra, dano, invocação, combate e fim de turno pela ActionQueue, drena com gate headless e registra comandos executados. Rejeições/limites do piloto encerram o duelo como Unsupported, sem fallback. Fixtures de monstros usam IDs Normais conhecidos com stats sintéticos; não há alegação de paridade nativa. O próximo passo é remover os mutadores públicos e separar inicialização/fixtures do motor.

### C12 — Fechar a fronteira dos mutadores diretos

Mutadores antigos de Duel deixam de ser API pública; apenas Joey.Tests tem acesso interno transitório para preparação e consultas históricas. App e Lab não usam esses métodos. Checkpoints de observação hidratam turno/fase/Set anteriores explicitamente, sem reproduzir a velha execução para preparar testes; EffectPilotComparison usa ativação/equip/destruição tipadas. Isto fecha acesso externo, não apaga o código interno ainda: a próxima fatia deve tornar ActionQueue intrínseca ao duelo, retirar friend access após arquivar testes restantes, apagar resolvedores/estados antigos e reclassificar o manifesto. A fila continua com gate configurável e os checkpoints não são prova de save/load nativo.

### C12 — Reclassificação inicial da cobertura

A auditoria dos gates de combate (IsOrdinaryBattlePilot/IsBattleFlipPilot) demonstrou perda de suporte em 15 resource IDs: 255, 461, 491, 523, 526, 585, 597, 608, 627, 1163, 1307, 1338, 1435, 1436, 1521. Foram reclassificados de Done para Partial, sem descartar a evidência histórica. Morphing Jar #2 foi separado do grupo FLIP básico para preservar os demais. Royal Command permanece Partial, com lacuna de ativação. Badge: 461/771 Done+Verified e 24 Partial. Esta é uma primeira auditoria objetiva, não uma certificação de que os demais Done suportam todas as configurações da fila. Remover asserções Python que congelavam status específicos no teste de publicação da badge; manter invariantes de classificação e geração.

### Lote CARDS — efeitos contados e contínuos

Joey.Cards recebe definições puras de Gift of The Mystical Elf, Jar of Greed, Gravity Bind, Royal Command, Destiny Board e auras elementais. Reutilizados produtores LP/Draw/Persistent/EndPhase e comandos existentes; nenhum executor paralelo ou novo opcode. IDs conferidos em card_identities do SQLite cumulativo v3 e pack-index; textos completos do DAT não disponíveis neste ambiente. Seis auras restauradas Done, oito IDs inéditos Partial por janela limitada de Trap (incluindo Spirit Messages); Royal Command permanece Partial. ACTIONS: generalizar admissão/resolução de Normal/Continuous Trap em janelas apropriadas, negated chains e apresentação; não duplicar comandos para cartas individuais. AI: heurística apenas provisória; validar em duelos diferenciais. Sem novos testes individuais, CI estrutural requerido. Cobertura prevista 467/771 Done+Verified, 26 Partial.

### Lote CARDS — equipamentos aditivos (27/11/2026 UTC)

Dez IDs pela fila EquipCommand existente, com definições puras em Joey.Cards. Lightning Blade (1422) Done: +800 ATK em Warrior, -500 ATK global por vínculo válido em WATER revelados. Nove Partial: 303, 310, 312, 313, 320, 1042, 1058, 1182, 1420. Bônus inicial, elegibilidade e limpeza de vínculo; CPU não ativa efeitos Partial. Riders pendentes: gatilho S/T→GY com dano/retorno ao topo e custo opcional de LP/tributo, manutenção Standby, redirecionamento de ataques, destruição pós-batalha. ACTIONS deve fornecer pontos genéricos de chegada ao cemitério e decisões, não um executor por carta. Identidades do SQLite v3/pack-index; sem DAT integral, comparação nativa ou novos testes individuais. Cobertura proposta 468/771 Done+Verified, 35 Partial.

### Lote CARDS — posição e remoção seletiva

Definições puras em Joey.Cards/PositionAndRemovalEffects.cs. Stop Defense (319) Partial, Block Attack (1043) Done, De-Spell (1009) Partial. Produtores de posição/remoção existentes; posição forçada não consome mudança manual e abre gatilho Dream Clown. Sem FLIP genérico por efeito, Stop Defense só admite revelados; De-Spell somente revelada. Não filtrar Set pela identidade secreta. Sem novos testes por carta; CI estrutural, sem paridade nativa. Cobertura prevista 469/771, 37 Partial.

### Lote CARDS — revival por magia

Monster Reborn (1008) Partial. Definição em Joey.Cards, produtor ativação→gasto→abertura do seletor existente→SpecialSummonCommand. App/CPU/console usam a mesma seleção; somente Normal do próprio cemitério e ataque revelado, sem inferir dono/controlador ou histórico de invocação adequada. Sem novos testes por carta; CI estrutural, sem paridade nativa. ACTIONS precisa de ownership/control, posição de invocação e seleção de alvo pré-ativação/correntes. Premature Burial depende de vínculo, custo e remoção consequente. Cobertura prevista 469/771, 38 Partial.

### Lote CARDS — manipulação da mão

Graceful Charity (968), Delinquent Duo (1071), Confiscation (1070), The Forceful Sentry (1077) Done no escopo sem correntes. Definições puras em Joey.Cards e produtor genérico de seleção Hand→GY/Deck. Owner é quem escolhe, SourceSide é quem possui a mão; escolha obrigatória sequencial, ocorrência revalidada, RNG somente no executor. Reutilizados Draw/Discard/ReturnToDeck/Shuffle e lista genérica; CPU usa valores somente na janela de escolha. Graceful adia Exodia ao fim do efeito. Custo de LP usa primitiva existente, não significa dano de efeito nativo; ACTIONS distinguir semântica, RNG nativo e correntes. VISUALS deve reproduzir janela original da mão. Sem teste individual novo, CI estrutural e validação diferencial pendente. Cobertura proposta 473/771, 38 Partial.

### 11/12/2026 — Lote CARDS: Jam Defender, Tailor of the Fickle, Collected Power, Painful Choice

Callbacks nativos lidos no Ghidra headless ([c-batch-1211](../../../RE/docs/evidence/c-batch-1211.txt),
[c-batch-1211b](../../../RE/docs/evidence/c-batch-1211b.txt)). Jam Defender (1428): `AttackResponseTrap` contínua; a
janela de ataque agora também oferece Armadilhas de face com `ActivatesAgainWhileFaceUp`. Tailor of the Fickle (1074)
e Collected Power (1527): passo `MoveEquipment` + `BoardView.EquipFits` (só Equip Spells; Collected Power move primeiro
e destrói depois, como `00590BA0`). Painful Choice (1081): `ChooseFromZone.Among` (o oponente escolhe entre as 5
mostradas) e `SendFromDeckToGraveyard`. Validação: console do Lab nos quatro cenários, 51520 checks C#, 303 testes RE
(8 pulados), smoke 60/60 (938 ataques), replays 6 Match + relinquished Inconclusive (987, como antes) + exodia2
Mismatch em #850 (regressão de `12e3c6c`, corrigida no runner na entrada seguinte). Sem comparação nativa nem conferência no App. 712/771.

### 11/12/2026 — Penguin Knight e trava do Spellbinding Circle

Penguin Knight (198, nativo `00584440`, comandos 0xD6 e 0x60): `DuelEventView.FromDeck` na chegada ao cemitério e o
passo `ReturnGraveyardToDeck`, planejado na hora de rodar (o cemitério lido na chegada perdia as cartas moídas depois).
Spellbinding Circle (348) passa a Done: `HoldsPosition` no monstro ligado. Validação: console (Needle Worm moendo o
Penguin Knight; posição recusada só no monstro preso), 51520 checks C#, 303 testes RE, smoke 60/60, replays como
antes (6 Match, exodia2 Mismatch #850, relinquished Inconclusive 987). 714/771.

### 11/12/2026 — exodia2 volta a Match; CPU no Tailor e Collected Power

O exodia2 dava Match até 87a3f22; `git bisect` aponta `12e3c6c` (V48, perguntas nativas antes das escolhas no campo).
O Penguin Soldier passou a perguntar "return another monster?" antes da segunda escolha, e o `ydr-replay` respondia
essa pergunta pela próxima ativação 0x72, que não existe: devolvia um monstro só. O runner agora responde sim a uma
pergunta do mesmo efeito que acabou de escolher no campo quando o replay nomeia mais uma escolha (0x79/0x08) ainda não
usada. Resultado: 7 Match (exodia2 1065/1065) e relinquished Inconclusive 987, como em 05/12. Tailor of the Fickle e
Collected Power ganham `CpuWantsToActivate` (`EquipmentEffects.Helps`: bônus no próprio monstro, penalidade no do
oponente), para a CPU não mover Germ Infection ou Paralyzing Potion para si nem destruir os próprios equipamentos.

### 11/12/2026 — C06 Kunai with Chain completo

Com a observação do mantenedor (o humano recebe as 3 opções no original), o Kunai with Chain responde ao ataque do
oponente como `00594520`/`0058CCA0`: só Defesa, só equipar ou ambos (`ChooseOption`, janela tipo 3; CPU: ambos), só a
troca sem monstro próprio para equipar, só o equipamento fora do ataque. Passa a `Done` (715/771). Detalhes e validação
no histórico V48 de [VISUALS](VISUALS.md).

### 11/12/2026 — C06 7 Completed, Magic-Arm Shield e Dark Spirit of the Silent

- 7 Completed (`005948B0`, `00584500`; [evidência](../../../RE/docs/evidence/c-7completed.txt)): só em Machine; depois do
  alvo, dlg 0x7F na janela de 2 opções (tipo 2 = `0043FD20(texto, 2, -1)`, sem cancelamento: o despachante `005BF9C0` só
  passa resposta padrão ao tipo 3). A escolha fica na carta (`ChooseOption.Remember`, `ChosenOptionModifier`) e a entrada
  `EquipmentEffects` com `AttackOrDefense` soma só ATK ou só DEF. Novo gancho `CardBehavior.OnEquipActivated` (passos da
  própria magia de equipamento logo após o vínculo, fora de corrente). CPU: sempre ATK (`00592A50(carta, 1)`).
- Magic-Arm Shield (`00581210`, `0057B0E0`, `0058D220`): no ataque do oponente, toma outro monstro de face dele e o faz
  alvo do ataque. Sem marcador de retorno (o Change of Heart chama `00574900`), então o controle fica: hipótese sem
  captura. `RedirectAttack` depois de passos pendentes passa a seguir a carta para onde ela foi.
- Dark Spirit of the Silent (`005831F0`, `0058DCC0`): outro monstro de face do oponente faz o ataque no lugar (para Ataque
  antes, se em Defesa), contra o mesmo alvo; passo novo `ReplaceAttacker` (conta como ataque do novo atacante).
- [Evidência](../../../RE/docs/evidence/c-batch-1211c.txt). Validação: 51523 checks C#, 303 testes RE, 8 replays (7 Match,
  relinquished 987), console (ATK/DEF, alvo não Machine recusado, tomada e redirecionamento, troca de atacante), Xvfb (janela
  do 7 Completed), smoke 60/60 (966 ataques).


### 11/12/2026 — C06 Light of Intervention

- Light of Intervention (regra nativa 0x47F; [evidência](../../../RE/docs/evidence/c-light-of-intervention.txt)): nova
  `FieldRule.MonstersCannotBeFaceDown`. Um Set da mão vira Normal Summon em Defesa com a face para cima (`SummonCommand.Defense`,
  conta como invocado; `005AD740`/`005ADB10` forçam o bit de face), admitido só quando a Normal Summon seria (`00570AC0` →
  `00570A70`); invocação especial com a face para baixo cai com a face para cima em Defesa; efeitos não viram monstros para
  baixo (`005754A0` mantém a face num único chamador, `00587C7F`: generalização como hipótese).
- Validação: 51523 checks C#, 8 replays (7 Match, relinquished 987), console (Set do Feral Imp em Defesa de face para cima;
  The Shallow Grave traz os dois monstros de face para cima em Defesa).

### 11/12/2026 — C06 Chain Energy

- Chain Energy (regra nativa 0x436; [evidência](../../../RE/docs/evidence/c-chain-energy.txt)): nova
  `FieldRule.HandPlaysCostLifePoints`. Custo = 500 × cópias de face para cima e não negadas nos dois lados (`005699C0` →
  `00569820`). Pago por `0059D040` (registro 043 de custo) em cada colocação a partir da mão: magia/armadilha ativada ou
  baixada (`005796C0` via `0059FD60`), Normal Summon/Set (`005AD740`) e Special Summon da mão (`005ADBF0`). As portas
  `00570A10`/`0057EAC0` só permitem a jogada enquanto o custo for menor que os PV.
- Engine: `ActionQueue.AdmissionPrelude` põe um `DamageCommand { Paid = true }` antes do primeiro comando de uma jogada da
  mão admitida por jogador/CPU/console (`HandPlayCost.cs`); a magia rápida da mão numa corrente paga antes do
  `RevealResponseActivationCommand`. A porta fica no despachante de intenções e em `CanPlaceFromHand`/`CanSetFromHand`/
  `CanActivateFromHand` e nas ofertas de magia rápida da mão.
- Custo pago deixa de gerar `DamageTaken` (argumento 3 do 043 = 0, sem 0xBD): Numinous Healer e Attack and Receive não
  respondem a pagamentos. Replays inalterados.
- Pendente: o registro de anúncio 0x1E (destaque da carta) não é apresentado. Light of Intervention: monstro só invocável
  por Flip não comparado sob a regra (anotado no manifesto).
- Validação: 51523 checks C#, 8 replays (7 Match, relinquished 987), console (Normal Summon e Set pagam 500 cada, Chain
  Energy não paga por si mesma, recusa com 500 PV, Numinous Healer não oferecido), smoke 60/60.

### 11/12/2026 — C06 Dimensionhole

- Dimensionhole ([evidência](../../../RE/docs/evidence/c-dimensionhole.txt)): candidato `0057BD90` (monstro numa zona de
  monstro do ativador, sem escudo `0056C510`), dlg 0x7E, primário `0058F2D0` (remoção por `00579790` → `005747E0`, modo
  0x23 com os bits de face e posição; fichas 0x780–0x783 ficam). Passo novo `BanishUntilNextStandby` →
  `BanishUntilStandbyCommand` (remoção com vínculos, como uma destruição com banimento, mas causa `Banish`) e
  `Duel.HeldMonsters`: a zona fica ocupada (`ZoneBlocked`, `BlockedMonsterZones`) e o monstro volta na Standby Phase seguinte
  do controlador (`ReturnHeldMonsterCommand`), na mesma zona e posição, sem contar como invocação.
- Hipóteses: a rotina de retorno não está no cache de decompilação; a volta não tem apresentação (a carta reaparece pelo
  estado do tabuleiro); a CPU não a usa.
- Validação: 51523 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60 (966 ataques), console
  (remoção, zona 2 recusada para invocação, volta na Standby do turno 3 em Defesa e nada na Standby do oponente; ficha fica).

### 11/12/2026 — C06 Mask of Dispel

- Mask of Dispel ([evidência](../../../RE/docs/evidence/c-mask-of-dispel.txt)): candidato `0057C060` (carta de face para
  cima, não armadilha, nas zonas de magia/armadilha ou de campo de qualquer lado, exceto ela mesma), dlg 0x9E, primário
  `0058FF70` (vínculo `005747E0` modo 2); as limpezas de vínculo `00574D10`/`00576360`/`00577280` destroem a 0x589 junto.
- Engine: passo `LinkSelfToSpellTrap` → `LinkSpellTrapCommand` (`SpellTrapLinkModifier`), `EffectContext.LinkedSpellTrap`;
  `Duel.NoteSpellTrapLeaving` (em `ClearSpellTrapSlot` e nas saídas da zona de campo) marca os vinculados e
  `DestroyOrphanedSpellTrapLinks` os destrói na passada de eventos após o comando. `OnStandbyPhase`: 500 de dano ao
  controlador da carta vinculada na Standby dele (rotina nativa do dano não localizada; segue o texto).
- Validação: 51523 checks C#, 8 replays (7 Match, relinquished 987), console (vínculo na Chain Energy do oponente, 500 na
  Standby dele, MST na Chain Energy destrói a Mask em seguida), 303 testes RE, smoke 60/60.

### 11/12/2026 — C06 Soul Exchange

- Soul Exchange ([evidência](../../../RE/docs/evidence/c-soul-exchange.txt)): disponível só na Main Phase 1 (`00582080`),
  candidato `00579C40` (monstro do oponente), dlg 0x96, primário `0058E160` (pula a Battle Phase por `00579930(lado, 0x12,
  1)` e vincula em modo 3). Passo novo `AllowTributeOf` → `AllowTributeCommand` (`TributableByModifier` com o turno);
  `Duel.LentTributeSlot` oferece o monstro emprestado como tributo extra (`NormalPlacementIntent.OpponentTribute`, console
  `oN`); a validação do tributo usa o lado de cada tributo. App: clicar no monstro emprestado durante a escolha de tributos.
- Hipóteses: um monstro emprestado por invocação; o empréstimo vale só no turno da ativação; a CPU não a usa.
- App (Xvfb, duelo `--duel` com o console ao vivo F10 para montar o cenário): ativação, dlg 0x96, pergunta de tributo,
  clique no Feral Imp do oponente, Summoned Skull invocado e Battle Phase recusada. O modo `--duel-script` não aceita
  entrada de turno (por desenho).
- Validação: 51522 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60 (966 ataques), console
  (Soul Exchange no Feral Imp do oponente, Tribute Summon de nível 5–6 só com `o3`, Battle Phase
  pulada).

### 11/12/2026 — C06 Major Riot

- Major Riot ([evidência](../../../RE/docs/evidence/c-major-riot.txt), com Ultimate Offering e Spirit Elimination): disponibilidade `00581790` (monstro da zona de
  monstro do ativador para a mão, evento 0x1C com destino 0xB, por efeito do oponente), primário `0058BB10` (conta os
  monstros de cada dono sem fichas, devolve todos e então, o ativador primeiro, Special Summon da mão em Defesa face-down de
  min(contagem, monstros de nível ≤ 4 elegíveis, zonas livres)). A pergunta usa a linha dlg 0xC7 (`00597B50` caso 0x1C).
- Engine: evento novo `DuelEventKind.MonsterReturnedToHand` (dono, `FieldSide`, `EffectOfSide`) levantado em
  `Duel.ReturnMonsterToHand` com janela de resposta (`ActivationPromptEvent.ReturnedToHand`); `FieldMonster.Owner` e
  `IsToken`; Special Summon face-down da mão por efeito de carta passa a ser aceito.
- Hipóteses: as escolhas são obrigatórias quando há monstro elegível; monstros de Fusão voltam ao Fusion Deck e não
  contam; a CPU ativa quando o oponente tem ao menos tantos monstros.
- Validação: 51522 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60 (966 ataques), console
  (Hane-Hane do oponente devolve o Feral Imp; Major Riot devolve os 3 monstros; Feral Imp volta face-down; o oponente
  invoca 2 de nível 4; Summoned Skull de nível 6 não é oferecido).

### 11/12/2026 — C06 Chain Destruction completa

- Chain Destruction ([evidência](../../../RE/docs/evidence/c-chain-destruction-drill-bug.txt)): disponibilidade `00580450`
  e candidato `0057B010` aceitam invocação Normal, Flip ou Special (eventos 5–7) de monstro de face para cima, sem escudo
  (`0056C510`), ATK ≤ 2000, de qualquer lado; o primário `0058CFD0` destrói as cópias do controlador do monstro. A carta
  agora responde também à invocação do próprio dono.
- CPU: `IEventResponse.CpuWantsToRespond(ctx, e)` (padrão `CpuWantsToActivate`) recebe o evento da janela, também nos elos
  da corrente aberta por ela (`PendingEffectDecision.Event`, `Chain.Answered`); a Chain Destruction da CPU só responde a
  invocações do oponente. Sem isso a CPU encadeava a própria carta na invocação própria (smoke caía de 966 para 946).
- Validação: 51522 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60 (966 ataques), console
  (Feral Imp invocado pelo dono destrói as 2 cópias da mão e a do Deck).

### 11/12/2026 — C06 Big Shield Gardna completa

- Big Shield Gardna ([evidência](../../../RE/docs/evidence/c-big-shield-gardna.txt)): a rotina nativa `00583510` só é
  chamada, na resolução, por Tribute to the Doomed e Thousand Knives (`00585C80` testa os IDs 0x3FF/0x4BB), Nobleman of
  Crossout (`0058C080`) e Soul Exchange (`0058E160`); com a Gardna de face para baixo e sem negação (`0056B440`), ela vira
  de face para cima em Defesa (`00574F40`, sem FLIP) e a magia não faz mais nada.
- Engine: passo genérico `SpellShield(FieldMonster)` (`Cancelled`), propriedade `CardBehavior.CancelsDesignatingSpells`;
  as quatro magias rendem o passo antes de agir.
- Validação: 51522 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60 (966 ataques), console
  (Tribute to the Doomed na Gardna baixada: virada em Defesa 100/2600, nada destruído).
- Correção (mesmo dia): com Major Riot baixada dos dois lados, a segunda era oferecida no meio do efeito da primeira e a
  resposta travava a fila (escolha legada pendente). Hipótese adotada: devoluções à mão durante a resolução de uma corrente
  não abrem janela (a lista nativa de eventos é limpa no fim da corrente); bloquear todas as janelas no meio da corrente
  quebrava o replay jam (#608), então a regra vale só para `MonsterReturnedToHand`. As re-invocações agora respeitam as
  zonas bloqueadas (Dimensionhole). Validação: 51522 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987),
  smoke 60/60 (966 ataques), console (duas Major Riot: sem segunda janela, segue para a escolha da mão).

### 11/12/2026 — C06 Drill Bug completa

- Drill Bug ([evidência](../../../RE/docs/evidence/c-chain-destruction-drill-bug.txt)): o primário nativo `0058F640`
  pergunta ao humano dlg 0x47 ("Do you wish to place Parasite Paracide at the top of the Deck?"); a CPU sempre aceita
  (`DAT_00a558b4 = 1`). O lote de batalha agora para depois da ativação (072): a pergunta (`AskParasiteSearch`) vem antes
  da busca e da explosão (07C), no ataque a monstro e no direto.
- Dívida: o efeito continua na tabela legada `BattleDamageEffectRules`, por ID.
- Validação: 51522 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987; jam, 1062 e relinquished respondem a
  pergunta pelos próprios registros, sem decisões inferidas), smoke 60/60 (966 ataques), console (ataque direto, sim e não).

### 11/12/2026 — C06 Thunder Dragon

- Thunder Dragon ([evidência](../../../RE/docs/evidence/c-thunder-dragon.txt)): a disponibilidade nativa `0057F930` só exige
  a carta na mão; o primário `00585730` adiciona a primeira cópia do Deck sem escolha (`00576050`), pergunta ao humano dlg
  0x1C pela segunda (a CPU sempre aceita) e embaralha o Deck.
- Novo caminho genérico de efeito de monstro ativado da mão: `EffectMonster.ActivatesFromHand`, `HandMonsterEffectIntent`
  (Main Phase do controlador), cursor Activate no App, `activate hand N` no console e laço da CPU. O descarte é o custo;
  o efeito aparece na pilha do Cemitério e resolve sem abrir corrente (janela nativa não observada). Novo passo
  `AddFirstFromDeck` (sem janela de escolha, com `Added`/`Remaining`).
- A CPU ativa quando vê menos de 2 cópias fora da mão (escolha, não nativa).
- Validação: 51523 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60 (966 ataques; os decks do
  smoke não têm a carta), console (sim, não, Deck sem cópia), teste de clique no App (Activate, pergunta, 2 adicionadas,
  Deck 36→34) e um passo da CPU num teste temporário.

### 11/12/2026 — C06 Destruction Punch

- Destruction Punch ([evidência](../../../RE/docs/evidence/c-destruction-punch.txt)): a disponibilidade `00583370` pede o
  tempo 0xD, o bit de defesa 0x20 do bloco de batalha do alvo (`005B7C50`) e ATK do atacante menor que a DEF; o primário
  `0058DE30` destrói o atacante. Classe `AttackResponseTrap`.
- Hipótese: a engine só tem a janela de declaração de ataque; a nativa vem depois do cálculo dos valores de batalha
  (um alvo face-down já estaria revelado). Registrado no manifesto.
- Validação: 51523 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60, console (alvo em
  defesa: atacante destruído e ataque encerrado; alvo em ataque: sem janela).

### 11/12/2026 — C06 Fairy's Hand Mirror

- Fairy's Hand Mirror ([evidência](../../../RE/docs/evidence/c-fairys-hand-mirror.txt),
  [auxiliares](../../../RE/docs/evidence/c-fairys-hand-mirror-helpers.txt)): responde a um elo do oponente que é magia de
  alvo único (`00581540`, lista `00567C90`); o novo alvo é outro monstro que a própria magia aceitaria, nunca o atual
  (`00582520`); dlg 0x8A antes da escolha; a CPU pega o primeiro válido do próprio lado e depois do outro (`00595360`);
  o primário `00589C00` grava o novo alvo no elo.
- Engine: a corrente guarda a escolha única de alvo de cada elo de magia; `ChainLinkView.OtherTargets` lista as
  alternativas pelo filtro dessa escolha; o passo `RedirectPreviousLink` troca `Chosen`. Como o passo seguinte à ativação
  já foi lido quando a ativação termina, o elo redirecionado substitui o monstro antigo pelo novo nos passos que resolvem.
- Limitação: só magias de classe na corrente (Equip Spells e magias de alvo legadas não formam elo).
- Validação: 51523 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60 (966 ataques), console
  (Change of Heart redirecionado; sem segundo alvo, sem oferta). Teste de clique no App não concluído.

### 11/12/2026 — C03 Dimensional Warrior pela fila

- Dimensional Warrior ([evidência](../../../RE/docs/evidence/c-dimensional-warrior.txt)): o primário `0058CC00` percorre
  os dois blocos de batalha a partir do jogador da vez; o monstro ainda no campo é banido (`00577950`) e o marcado como
  destruído (0x10) é banido em vez de ir ao Cemitério (`00578250`).
- Engine: `MonsterCard.BanishesBattlersAfterDamage`; o destruído sai na explosão (07C) para os banidos
  (`FinishBattleRemovalCommand.Banish`, sem eventos de Cemitério) e cada sobrevivente sai com `BanishCommand`, que agora
  aceita a zona de monstros. A regra morta por ID (`DimensionalWarriorRules`) e seus checks não executados foram removidos.
- Validação: 51523 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60, console (atacando e
  destruindo; face-down revelado por atacante mais fraco; Sangan banido sem busca).

### 11/12/2026 — Revisão: Fairy's Hand Mirror, Dimensional Warrior e Destruction Punch

- Fairy's Hand Mirror: a lista nativa de magias de alvo único (`00567C90`, mais Equip Spells por `00567B00`,
  [evidência](../../../RE/docs/evidence/c-fairys-hand-mirror-gate.txt)) agora é declarada nas classes
  (`SpellCard.TargetsOneMonster`, 13 magias; Equip Spells pelo subtipo), em vez de valer para qualquer magia com uma
  escolha. O redirecionamento por reflexão não alcançava alvos capturados em lambdas (Nobleman of Crossout usa o nome do
  alvo no filtro do Deck): o elo redirecionado agora reexecuta o efeito da carta do início, com as respostas gravadas da
  ativação e o novo alvo. Console: Change of Heart, Snatch Steal e Nobleman of Crossout redirecionados.
- Dimensional Warrior também bane depois do efeito de um FLIP atacado (`FinishBattleFlip`), que tinha caminho próprio.
  Console: FLIP sobrevivente e destruído; o Equip Spell de um sobrevivente banido vai ao Cemitério.
- Destruction Punch: só alvo face-up em defesa. A janela nativa vem depois da revelação, e destruir o atacante antes
  dela pularia a revelação e o FLIP.
- Validação: 51523 checks C#, 303 testes RE, 8 replays (7 Match, relinquished 987), smoke 60/60; CI verde até cca5d81.
