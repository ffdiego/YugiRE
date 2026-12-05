# Morphing Jar #2: o que o original grava no embaralhamento

Texto do DAT (#1163): *FLIP: devolve todos os monstros do campo aos respectivos Decks e embaralha; cada jogador
compra até ter o mesmo número de monstros (Nível ≤ 4) que foram devolvidos ao seu Deck; Invocação-Especial deles
viradas em Defesa; as demais compradas vão ao Cemitério.*

## Dúvida / o que trava

`replaycomrelinquishe.ydr` (A11) para no registro #935/#987 (**Inconclusive**): depois do efeito do Morphing Jar #2
(registro #868) a mão do lado 0 difere (`hand[5]` = 660 no motor, 958 no replay), porque a ordem do Deck após o
embaralhamento do efeito não é conhecida. Hoje o motor devolve os monstros ao **topo** do Deck e embaralha com seu
próprio RNG; não sabemos se o original grava a semente (0x60?) para cada Deck desse efeito, nem em que ordem.

## Perguntas

1. Ao virar o Jar #2, o `.ydr` traz um registro **0x60** (embaralhar Deck, arg1 = semente de 15 bits) para **cada
   jogador**? Em que posição relativa aos registros de devolução (0x8E?) e de compra?
2. Há registro **0xC6** (embaralhar mão) ou **0xAE** (embaralhar campo) junto?
3. Os monstros devolvidos entram no topo antes do embaralhamento (como assumimos) ou o embaralhamento cobre o Deck
   inteiro de outra forma? Ordem de devolução: slot do campo, lado ativo primeiro?
4. As cartas "compradas" para igualar a contagem saem do topo do Deck já embaralhado, na ordem? Quais vão ao
   Cemitério (não-monstro ou Nível > 4) e em que ordem de registros?
5. Com **0** monstros devolvidos (campo vazio além do Jar) e com monstros de Nível > 4 devolvidos: o que é comprado?

## Deck

`morphing-jar-2-shuffle.ydc` (spec em `morphing-jar-2-shuffle.deck.txt`): 2× Morphing Jar #2 + 38 monstros
**distintos** (nenhum repetido), para que cada compra identifique a posição exata no Deck. Gerado com o limite
candidato da lista (Jar #2 = 2 cópias). Cabeçalho copiado do `deck.ydc` de exemplo — **não validado** no editor do
original; se o jogo recusar, anotar a mensagem (isso também ajuda a decifrar o cabeçalho).

## Cenários (jogar em Duelo contra a CPU, gravar replay de cada um)

| # | Montagem | Observar |
| --- | --- | --- |
| S1 | Jar #2 virado em Defesa com **2 monstros seus** (Nível ≤ 4) já no campo; oponente com ≥ 1 monstro | Q1–Q4: registros 0x60/0x8E, quem compra quantas, ordem |
| S2 | Jar #2 sozinho no campo (nada a devolver além dele mesmo) e depois com oponente vazio | Q5: contagem quando só o Jar é devolvido |
| S3 | Igual a S1, mas com 1 monstro de **Nível ≥ 5** entre os devolvidos (use um do deck) | Q5: Nível > 4 na contagem e no descarte |
| S4 | Duas cópias: virar a segunda **no turno seguinte** | o segundo embaralhamento usa nova semente? ordem do Deck depois |

Dica: para forçar o Jar a ser comprado cedo, não há como fixar a mão no original; jogue algumas partidas e
guarde o replay em que o Jar aparece cedo, ou use o Set + virar via ataque do oponente.

## Como usar o replay

`dotnet run --project src/Joey.Lab -- ydr-replay X.ydr --dat ../passion/data.dat` e, se parar de novo em
"Hand differs after the engine reshuffled…", as sementes dos registros 0x60 do efeito dizem como alimentar o
embaralhamento (como já feito para 0x60/0xC6 em A11).
