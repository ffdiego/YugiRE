# Eventos que abrem o prompt de ativação (28/11/2026)

**Alvo:** `joey_pc.exe`, SHA256 `db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de`.
**Método:** estático, sem executar o jogo. SQLite de conhecimento local
(`scratch/joey-knowledge.sqlite`: tabelas `refs` e `decompilations`) e a tabela
de diálogos do DAT local (`bin#/dlg_indxeng.bin`: deslocamentos `uint32` para
`bin#/dlg_texteng.bin`, textos terminados em `\0`). Endereços são VAs.

## Função do prompt

`FUN_0040BE00` (chamada por `FUN_005B9470`) lê o ID da mensagem do evento na
word baixa de `DAT_00A550A4`. Para IDs em **0xA9–0xCB** monta o texto
`[evento] + "\n" + dlg 0xCC` e abre o pedido com `FUN_005BF9A0(tipo, …)` e
`FUN_005BF9C0()` (despachante de UI já descrito em
[P002](p002-native-decision-dispatch-2026-11-21.md)). Fora dessa faixa,
mostra só a mensagem pedida (ex.: 0x8C, troca de controle designada).

`dlg 0xCC`: *"Do you wish to @3activate@0 a @2Quick-play Spell@0 or @2Trap@0 card?"*

## Eventos (dlg 0xA9–0xCB)

| ID | Evento |
| --- | --- |
| 0xA9 / 0xAA | Você / o oponente invocou um monstro |
| 0xAB / 0xAC | Você / o oponente fez Flip Summon |
| 0xAD / 0xAE | Você / o oponente fez Special Summon |
| 0xAF / 0xB0 | Você / o oponente setou um monstro |
| 0xB1 | Alvo do ataque definido (`'%s'`) |
| 0xB2 | Posição de um monstro mudou |
| 0xB3 | Um monstro foi virado face-up |
| 0xB4 | Controle de um monstro trocou |
| 0xB5 | Efeito reverso (FLIP) ativado por batalha |
| 0xB6 / 0xB7 | Você / o oponente declarou batalha |
| 0xB8 | Monstro destruído em batalha |
| 0xB9 / 0xBA | Você sofreu / causou dano de batalha |
| 0xBB / 0xBC | Você / o oponente recebeu dano refletido |
| 0xBD / 0xBE | Você recebeu / causou dano |
| 0xBF / 0xC0 | Magia / Armadilha destruída |
| 0xC1 / 0xC2 / 0xC3 | Armadilha contínua / Magia contínua / Magia de campo jogada |
| 0xC4 | Monstro equipado |
| 0xC5 / 0xC6 | Um jogador comprou |
| 0xC7 | Monstro do campo voltou à mão |
| 0xC8 | Carta do Deck para o cemitério |
| 0xC9 / 0xCA | Você / o oponente descartou |
| 0xCB | Monstro do campo para o cemitério |

Mensagens relacionadas: 0x07/0x08 *"… is activated. Chain another card?"*,
0xCD/0xCE (escolher carta para ativar/encadear), 0x107 *"Missed your chance!
Cannot activate effect."*

## Os eventos são entradas da fila nativa (29/11/2026)

`FUN_005B9170(opcode, a, b, c)` acrescenta uma entrada de 8 bytes à fila em
`DAT_00A550A8` (até 0x100 entradas; 88 chamadores). `FUN_005B9470` é o
despachante: `switch` sobre `DAT_00A550A0 & 0xFFF` (entrada ativa). Exemplos de
produtores de eventos do prompt, com o lado no bit 15 do opcode:

| Produtor | Opcode | Evento |
| --- | --- | --- |
| `FUN_00576170` | 0xAE | Special Summon do oponente |
| `FUN_005749B0` | 0xB2 | Posição mudou |
| `FUN_005797E0` | 0xC6 | Compra |
| `FUN_00583510` | 0xB1 | Alvo do ataque |
| `FUN_004797E0` (via `FUN_00566420`) | 0xCB / 0xC9 | Monstro ao cemitério / descarte |

Logo, o prompt acontece quando a entrada do evento é executada na fila, depois
das ações que a enfileiraram. É o mesmo modelo do C# (evento registrado pelo
estado e oferecido depois do comando).

## O que não está demonstrado

- Quem preenche `DAT_00A550A4` e com que prioridade/ordem (rota em `FUN_005B9470`).
- Se o prompt aparece para os dois jogadores ou só para o humano, e se a CPU usa a mesma janela.
- Quando o prompt é suprimido (sem carta ativável, opção de configuração, "Missed your chance").

Próxima coleta útil: Frida no original sob Proton com hook em `FUN_0040BE00`
registrando o ID do evento a cada prompt durante um duelo comum.

## Uso no C# e hipóteses em aberto

Contrato para a janela de resposta genérica (C06/A10): eventos tipados
equivalentes a esta lista; cada armadilha declara a quais eventos responde.

Hipóteses do C#, **não** demonstradas no assembly:

1. Armadilhas normais são oferecidas só ao jogador que não está no turno.
2. Ordem de pergunta: lado 0 antes do lado 1, slots em ordem crescente.
3. A janela abre apenas quando há carta elegível.
4. Na declaração de ataque, a janela de ataque existente também oferece
   armadilhas normais elegíveis.

Coleta que fecha as quatro: Frida no original sob Proton com hook em
`FUN_005B9170` (opcode, lado) e em `FUN_0040BE00` (evento e lado de cada
prompt), em um duelo comum com armadilhas setadas dos dois lados.
