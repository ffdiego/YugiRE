# Sword of Deep-Seated: volta ao Deck só saindo do campo?

Texto do DAT (#1042): *A monster equipped with this card increases its ATK and DEF by 500 points. When this card is
sent to the Graveyard, place it on top of your Deck.*

## Dúvida

O texto não diz "from the field". Hoje o motor (`EquipmentRiders.cs`, C04.7) só devolve a carta ao topo do Deck quando
ela sai do campo para o cemitério; descartada da mão ela fica no cemitério (leitura conservadora). O mantenedor lê que
ela volta sempre, inclusive em descarte.

## Perguntas

1. Descartada da mão (limite de 6 cartas no End Phase), ela vai ao topo do Deck? Que registros o `.ydr` grava
   (descarte, depois devolução ao Deck)?
2. Destruída no campo (monstro equipado destruído em batalha), a ordem é cemitério → topo do Deck antes da próxima
   compra?

## Cenário

1. Usar `sword-of-deep-seated-discard.ydc` com a ordem do arquivo (as 3 Swords estão no topo: mão inicial).
2. Turnos 1 e 3: não jogar nada, comprar até 7 cartas e descartar uma Sword no End Phase. Anotar a carta comprada
   no turno seguinte (Sword = voltou ao topo).
3. Depois: equipar uma Sword num monstro e deixá-lo ser destruído em batalha; conferir a próxima compra.

## Deck

[`sword-of-deep-seated-discard.deck.txt`](sword-of-deep-seated-discard.deck.txt) →
[`sword-of-deep-seated-discard.ydc`](sword-of-deep-seated-discard.ydc): 3 Sword of Deep-Seated + 37 monstros distintos.
