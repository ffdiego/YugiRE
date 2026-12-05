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

## O prompt é uma entrada da fila nativa (29/11/2026)

`FUN_005B9470` é o despachante da fila nativa: `switch` sobre o opcode da
entrada ativa (`DAT_00A550A0 & 0xFFF`). O prompt de ativação (`FUN_0040BE00`) é
o `case` dos opcodes **0xA0, 0xA1 e 0xA2**; os argumentos da entrada trazem o
tipo de pedido (word alta de `DAT_00A550A0`), o **ID da mensagem do evento**
(word baixa de `DAT_00A550A4`) e um argumento (word alta).

**Correção:** uma versão anterior desta nota listava produtores com opcodes
0xAE, 0xB2, 0xC6 e 0xB1 como eventos do prompt. Isso estava errado: são
outros opcodes da fila (ex.: `FUN_00576170`, 0xAE, conta monstros e sorteia);
a numeração apenas coincide com os IDs de mensagem.

Entradas chegam à fila por `FUN_005B9170` (88 chamadores, nenhum com opcode
constante 0xA0–0xA2) e por `FUN_005B9370`, que só recebe o que
`FUN_005BC580` drena de um buffer secundário (`FUN_00449DF0`). Os produtores
das entradas de prompt ainda não foram identificados; o buffer secundário é o
candidato.

### Coleta dinâmica 1 — demonstração (29/11/2026)

`scripts/proton_capture.sh scripts/regression/80-wine-prompt-events.gdb 240`
(Proton 9.0 Beta, Xvfb 800×600, GDB com breakpoints de hardware em
`FUN_005B9170` e `FUN_0040BE00`), duelo de demonstração CPU × CPU iniciado sem
cliques. Em 240 s: **nenhuma** entrada em `FUN_0040BE00`; uma única entrada de
opcode na faixa 0xA9–0xCB (0xB2, não relacionada ao prompt). Indica que o
prompt é a interface do jogador humano e não roda entre duas CPUs.

## O que não está demonstrado

- Quem preenche `DAT_00A550A4` e com que prioridade/ordem (rota em `FUN_005B9470`).
- Se o prompt aparece para os dois jogadores ou só para o humano, e se a CPU usa a mesma janela.
- Quando o prompt é suprimido (sem carta ativável, opção de configuração, "Missed your chance").

Próxima coleta útil: Frida no original sob Proton com hook em `FUN_0040BE00`
registrando o ID do evento a cada prompt durante um duelo comum.

## Prompts de troca de fase (29/11/2026)

Busca na tabela de diálogos por texto constante (sugestão do mantenedor):

| dlg | Texto |
| --- | --- |
| 0xFB | "Your opponent is about to end his turn." |
| 0x110 | "Your opponent's Battle Phase will soon end." |
| 0xFA | "Activate the effect of %s?" |
| 0x10D | "Activate the effect of a card?" |

Os prompts de fase são escritos do ponto de vista de quem não está no turno.
Nenhum desses IDs aparece como constante nas decompilações: o produtor deve
chegar por tabela ou cálculo e fica para coleta de memória. O C# pergunta ao
outro jogador antes de `EndTurnCommand` e antes do fim da Battle Phase
(`OfferPhaseTrapsCommand`).

## Observação do mantenedor no original (29/11/2026)

Comportamento observado jogando o Joey original (não é evidência de assembly):

- O prompt só aparece quando o jogador tem uma carta setada que pode ser
  ativada naquele momento.
- No turno do oponente aparece em vários eventos. No próprio turno, para as
  próprias armadilhas, só ao atacar (confirmado pelo mantenedor; o assembly
  ainda não mostra onde essa condição é aplicada).
- Na declaração de ataque oferece qualquer armadilha ativável; as que têm
  condição (ex.: Negate Attack, "quando o oponente declarar um ataque") só
  quando ela vale.
- Também aparece em outros estágios, como a troca de fase (não está na lista
  0xA9–0xCB; investigar).
- Não há opção para desligar. O botão direito responde "não"; segurar o
  botão direito pula o prompt sem mostrá-lo. Com o prompt aberto, o clique
  direito não acende o botão "Não": a caixa apenas faz a mesma animação de
  saída de quando "Não" é clicado (confirmado).
- Só o jogador humano é perguntado (coerente com a coleta 1: o construtor não
  roda na demonstração CPU × CPU).

## Uso no C# e hipóteses em aberto

Contrato para a janela de resposta genérica (C06/A10): eventos tipados
equivalentes a esta lista; cada armadilha declara a quais eventos responde.

Situação das hipóteses do C# após a observação do mantenedor:

1. Armadilhas normais: no turno do oponente, a cada evento; no próprio turno,
   só ao declarar ataque (`OfferAttackerTrapsCommand`, antes da janela do
   defensor ou do combate). **Ajustada** à observação.
2. Ordem entre os lados: irrelevante para o humano (só ele é perguntado); a
   CPU decide pela própria política.
3. A janela abre apenas quando há carta elegível: **confirmada** por observação.
4. Na declaração de ataque, qualquer armadilha ativável: **confirmada** por observação.

Ainda sem demonstração: produtores das entradas 0xA0–0xA2 e dos prompts de
fase (0xFB, 0x110). O buffer drenado por `FUN_005BC580` mostrou ser o registro de replay
(`FUN_00449D50`, chamado por `FUN_005B9170` e `FUN_005B93F0`), não a origem
dos prompts. Fechar exige coleta dinâmica com jogador humano simulado.

Coleta que fecha as quatro: Frida no original sob Proton com hook em
`FUN_005B9170` (opcode, lado) e em `FUN_0040BE00` (evento e lado de cada
prompt), em um duelo comum com armadilhas setadas dos dois lados.
