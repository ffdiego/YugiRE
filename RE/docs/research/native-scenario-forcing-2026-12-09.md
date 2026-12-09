# Forçar cenários no original via memória (09/12/2026)

Alvo: `joey_pc.exe` SHA256 db8fe7b7…, endereços VA (Wine carrega a imagem na base preferida 0x400000).
Ferramenta: `RE/scripts/native_force_cards.py`. Uso: só em sessões descartáveis de `scripts/proton_capture.sh`;
grava a memória do processo em execução (`/proc/PID/mem`), nunca os arquivos originais.

## Para quê

Capturar um fluxo nativo (janela de pedido, animação, efeito) exige ter a carta certa na mão na hora certa.
Montar o deck no editor não basta: o embaralhamento e a CPU estragam o cenário. A CPU pode, por exemplo,
destruir a magia antes da ativação ou deixar o campo sem alvo. A solução é reescrever o topo do deck dos dois
lados, já dentro do duelo: as próximas compras do humano trazem as cartas do cenário, e as da CPU trazem cartas
inofensivas (monstros fracos sem efeito, nenhuma armadilha ou magia de remoção).

## Layout

| O quê | Endereço | Formato |
| --- | --- | --- |
| Bloco do jogador | `0x00A55D64 + lado·0xD44` | PV uint16 em +0, contagem da mão (byte) em +4 |
| Contagem do deck | byte alto da word em `0x00A55D68 + lado·0xD44` | |
| Mão | `0x00A56434 + lado·0xD44` | uint32 por carta |
| Deck | `0x00A56574 + lado·0xD44` | uint32 por carta; elemento 0 = próxima compra (`00569010` retira, `0056CEF0` põe na mão) |

Palavra de carta: `instância << 24 | lado << 12 | índice`. O índice (12 bits) é o índice interno da carta, isto é,
a coluna `idx` de `scratch/allcards.txt`, não o resource ID (`#`). O script troca só esses 12 bits, e a carta mantém a
sua instância.

**Gravar o deck, não a mão.** A mão na tela guarda a própria cópia de cada carta comprada, e clicar age sobre essa
cópia. Na primeira tentativa, reescrever a palavra da mão foi ignorado: a carta mostrada, Graceful Dice, foi a ativada.
Uma carta posta no elemento 0 do deck chega na compra seguinte como qualquer outra.

O lado humano depende da sessão: no Single Duel de 09/12 o humano era o lado 1. Confira com `show`, que lista mão e
topo do deck dos dois lados.

## Roteiro

```sh
cd RE
scripts/proton_capture.sh regression/94-wine-human-prompt-windows.gdb 900 &   # ou outra sonda
# menus até o duelo com scripts/proton_drive.py (ver memória native-ui-injection)
PID=$(pgrep -f joey_pc.exe | head -1)
python3 scripts/native_force_cards.py find "Axe of Despair|Summoned Skull"    # idx 581, 582
python3 scripts/native_force_cards.py $PID show
python3 scripts/native_force_cards.py $PID top 1 581 582       # humano: próximas compras
python3 scripts/native_force_cards.py $PID top 0 3 3 3         # CPU: Armored Lizard (idx 3), inofensivo
```

Grave antes da fase de compra do turno desejado. A mão inicial já foi comprada quando o duelo aparece, então o cenário
começa na primeira compra. Para várias cartas no mesmo turno, use cartas de compra (ex.: Pot of Greed) no topo seguidas
das cartas do cenário.

## Comandos

- `PID show`: mão e cinco primeiras cartas do deck dos dois lados.
- `PID top LADO CARTA...`: grava as posições 0, 1, … do deck.
- `PID deck LADO POS CARTA [POS CARTA ...]`: grava posições arbitrárias.
- `PID set LADO SLOT CARTA ...`: grava a mão (só a lógica; a UI não acompanha, ver acima).
- `find TEXTO`: regex em `scratch/allcards.txt` (gerado com `--list-cards`).

## Validado

Sessão `scratch/proton-capture.HCCmGy`: Axe of Despair e Summoned Skull gravados no topo do deck do lado 1 chegaram
nas compras seguintes. Com eles foram capturadas as janelas de equipamento e tributo de
[v48-native-prompt-windows](v48-native-prompt-windows-2026-12-09.md). O topo do deck da CPU ainda não tinha sido
gravado nessa sessão.
