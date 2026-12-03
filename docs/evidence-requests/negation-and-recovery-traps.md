# Armadilhas de negação e recuperação (Gust, Driving Snow, Armored Glass, Mystic Probe, Metal Detector, World Suppression)

Cartas pendentes (A10/C06) que dependem de **janelas de resposta** que o motor ainda não abre. O motor hoje só oferece
resposta a eventos de monstro (invocação, dano, Set, Graveyard de monstro…); o evento "carta enviada ao Cemitério"
(`CardSentToGraveyard`) é publicado **sem** janela de resposta, porque o original não foi observado.

| Carta | ID | Gatilho do texto | O que falta saber |
| --- | --- | --- | --- |
| Gust | 1134 | uma ou mais Magias suas destruídas e enviadas do campo ao Cemitério por efeito do oponente | existe janela de resposta? quando? |
| Driving Snow | 1135 | idem para Armadilhas | idem |
| Armored Glass | 1136 | um monstro recebe um Equip | janela após o Equip ou durante a ativação? |
| Mystic Probe | 1138 | uma Magia Contínua é ativada | janela é a corrente da ativação? |
| Metal Detector | 1139 | uma Armadilha Contínua é ativada | idem |
| World Suppression | 1137 | uma Magia de Campo é ativada | idem |

## Perguntas

1. Quando a **Mystical Space Typhoon / Heavy Storm / Dust Tornado** do oponente destrói uma Magia sua, o jogo
   oferece o prompt "ativar Armadilha?" (dlg 0xA9–0xCB: qual id aparece no `.ydr`?) e **antes ou depois** do
   registro 0x79 (carta removida)? Com várias cartas destruídas (Heavy Storm), é **um** prompt ou um por carta?
2. Gust e Driving Snow só respondem a **efeito do oponente**? E a destruição por **batalha** ou por custo próprio
   (Mirror Force sua, Premature Burial)? (esperado pelo texto: não; confirmar que não há prompt.)
3. A resposta é uma **corrente nova** (o 0x72 da ativação vem antes do 0x79 final)? Pode responder à Magia Contínua
   Mystic Probe com a corrente aberta (ativar a Magia Contínua → prompt antes do efeito/Set)?
4. Armored Glass / Metal Detector / Mystic Probe / World Suppression: o efeito é "durante este turno" — o
   `.ydr` mostra o efeito **negado** (sem 0x72 do efeito) para ativações seguintes no mesmo turno? Em que turno acaba?

## Deck

`negation-and-recovery-traps.ydc` (spec em `.deck.txt`): as seis cartas testadas, os gatilhos (Mystical Space
Typhoon, Dust Tornado, Heavy Storm, Gravity Bind e Swords of Revealing Light como Magia/Armadilha Contínua e Magia
Normal, Umi como Campo, os Equips Sword of Dragon's Soul e Mask of Brutality) e 20 Baby Dragon de enchimento.
Cabeçalho copiado do `deck.ydc` de exemplo (não validado no editor do original).

## Cenários (um replay por cenário; qualquer oponente CPU que tenha Magia/Armadilha de remoção ajuda — senão use as
## cartas do deck no seu próprio lado)

| # | Montagem | Observar |
| --- | --- | --- |
| G1 | Magia sua virada no campo; oponente destrói com MST | Q1: prompt de Gust? posição vs 0x79 |
| G2 | Duas Magias suas + Heavy Storm do oponente | Q1: um prompt ou dois? |
| G3 | Armadilha sua Set; oponente destrói com MST/Dust Tornado | Driving Snow (idem Q1) |
| G4 | Sua própria Heavy Storm destruindo sua Magia | Q2: sem prompt |
| A1 | Equipar um monstro (Sword of Dragon's Soul) com Armored Glass Set | Q3: janela e efeito sobre outros Equips |
| M1 | Ativar Gravity Bind / Swords of Revealing Light com Mystic Probe / Metal Detector Set | Q3–Q4 |
| W1 | Ativar Umi com World Suppression Set | Q3–Q4 |

Use `deck build ... --limits` para trocar cartas e `ydr-replay` para confrontar o motor depois.
