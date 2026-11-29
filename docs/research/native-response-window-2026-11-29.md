# Janela de resposta nativa: quando o jogo pergunta "ativar uma carta?" (29/11/2026)

**Alvo:** `joey_pc.exe`, SHA256 `db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de`.
**Método:** somente estático. Decompilações do SQLite local
(`scratch/joey-knowledge.sqlite`) e textos do DAT (`dlg_texteng.bin`).
Endereços são VAs. Nada foi executado nem capturado.

## Resumo

O original não pergunta a cada ação. As regras **registram eventos**, e a
janela só abre quando **existe ao menos uma carta ativável** para o evento
registrado. A verificação percorre o campo (e a mão do jogador indicado) com
um teste por carta e outro pelo tipo de tempo do efeito. Se ninguém tem o que
ativar, não há diálogo.

## Peças

| VA | Papel (inferido do código) |
| --- | --- |
| `00598590(lado, tipoEvento, arg)` | **Registra um evento.** Empilha em `DAT_00A55C94`/`DAT_00A55CA8` (até 15) e arma a janela: liga o bit `0x2000` de `DAT_00A55CE8` e grava o lado nos bits 11–12. Tem 16 chamadores em `005749B0…00579330`, os executores das regras (invocação, ataque, fases etc.). |
| `00579810` / `00579890` | Abre e fecha um **lote de ação**: contador no byte baixo de `DAT_00A55C94`. Abrir o lote mais externo limpa a lista e desarma a janela, de modo que os eventos de uma ação composta se acumulam e a pergunta vem no fim. |
| `005BBE40` | Passo do motor (chamado por `005AC310`). Com a fila de comandos vazia e o bit `0x2000` ligado, roda a janela `00597E90`. |
| `00597E90` | **Máquina de estados da janela** (`DAT_00A55CE8 >> 5 & 0x3F`). |
| `00597A00(lado)` | **O gate:** devolve 1 se houver carta ativável. |
| `0057E160` | Lê a carta da zona (dono, slot) e monta o descritor de ativação: `0057E650` para carta face-down, `0057E490` para face-up. |
| `005976F0(lado, carta, tipoTempo)` | Confere o **tipo de tempo** do efeito da carta contra a situação atual. Alguns tipos valem só para quem não é o jogador da vez (`DAT_00A577F8` bit 0); outros, para cartas específicas por ID interno. Os tipos 0xD/0xE/0x13–0x15 delegam a `005683F0`. |
| `0057E220` | O mesmo teste para cartas da mão (Quick-Play), só para o lado indicado. |
| `00597B50` | Monta o texto: a mensagem do evento mais recente da lista, `<BR>` e **dlg 0x10D**, *"Activate the effect of a card?"*. |
| `005B3B50` | Decisão da CPU quando o lado consultado não é humano. |

## Fluxo de `00597E90`

1. **Estado 0:** checa fim de duelo (`005BC050`) e chama
   `00597A00(lado)`. Se der 0, não pergunta nada e a janela se encerra.
2. **Estado 1:** para a CPU (bit do lado em `DAT_00A54E5C >> 1`), decide com
   `005B3B50`. Para o humano, monta o texto (`00597B50`) e abre a **caixa
   tipo 1** (`005BF800` + `005BF9A0(1,0)`), a mesma caixa de sim/não do V33.
3. Os estados seguintes (2, 10, 11, 0x14, 0x15…) tratam a resposta: escolha
   da carta, execução e envio pela rede (`005BD090(0xF059…)` nos duelos em
   rede). A janela volta a ser armada para encadear.

## Gate `00597A00(lado)`

```
para cada dono em {0,1}:
  para cada zona 0..9 (5 monstros + 5 magias/armadilhas, registro de 0x48 bytes):
    se há carta e 0057E160(descr, lado, dono, zona) e
       005976F0(lado, carta, tipoTempo(descr)): devolve 1
se lado == jogador da vez (DAT_00A577F8 bit 0):
  para cada carta da mão do lado:
    se 0057E220(descr, lado, i) e 005976F0(...): devolve 1
devolve 0
```

## Consequências para o YugiRE

- A pergunta só deve existir quando o Core tiver ao menos uma opção legal.
  Isso já vale para o `PendingEffectDecision.Choices` (A10, `b28cc6d`) e para
  as janelas de invocação e ataque. As ações sem oferta (troca de fase,
  ataque) seguem o mesmo princípio: registrar o evento e perguntar só se o
  gate achar carta.
- Uma ação composta pergunta **uma vez no fim do lote**, com a lista de
  eventos acumulada. O texto usa o evento mais recente.
- **Texto:** este caminho usa dlg 0x10D (*"Activate the effect of a card?"*).
  O mantenedor confirmou no original, com Mirror Force contra um ataque:
  *"Your opponent has declared battle. Activate the effect of a card?"*. O 0xCC
  pertence ao caminho por opcode `0xA0–0xA2` (`0040BE00`), cujos produtores
  continuam desconhecidos.
- **Correntes:** depois de uma ativação, a janela é rearmada e o gate roda de
  novo sobre a nova situação, agora a ativação. O jogo pergunta *"Chain
  another card?"* (dlg 0x07/0x08) só se houver carta que responda a essa
  ativação. Hoje o YugiRE volta a perguntar pelas cartas restantes do mesmo
  evento.

## Corrente: `005BAFD0` e `005BAAB0` (29/11/2026)

- **Pergunta:** `005BAAB0(elo, lado)` monta o texto com `005BDF40`, usando o
  nome da carta do elo (`00402290`):
  - dlg 7 *"@2%s@0's effect is activated. @3Chain@0 another card?"* quando o
    tipo da carta (`004025D0`) é < 0x15, isto é, monstro;
  - dlg 8 *"@2%s@0 is activated. @3Chain@0 another card?"* para magia ou
    armadilha.

  A janela é do tipo 1, `005BF9A0(1,0)`. A CPU decide por `005B3B90`.
- **Ordem**, nos estados 0xB–0xE de `005BAFD0`:
  - 0xB: o gate `0057EF90(elo, 1 − controlador)` vê se o oponente do
    controlador do último elo tem carta; se tem, 0xC pergunta a ele.
  - 0xD: o mesmo gate para o próprio controlador; se tem, 0xE pergunta.
  - Um elo novo volta ao estado 1, e o ciclo recomeça a partir dele. Se os
    dois recusam, ou se há mais de 15 elos, a corrente fecha
    (`DAT_00A55C88 = 1`), e a lista de eventos é limpa
    (`DAT_00A55C94 &= 0xFFFF00FF`).
- **Gate** `0057EF90`: as 10 zonas do lado, mais a mão se o lado for o
  jogador da vez. A carta face-up passa por `0057E490`, a Set por
  `0057E650`. Com eventos pendentes, cada carta é testada contra cada evento
  (`0057E880`/`0057EAC0`). Sem eventos, é testada contra o elo. Assim uma
  carta que responde à invocação (o Torrential sobre o Trap Hole) pode
  encadear.
- **YugiRE** (C06): `Chain` em `CardActivation.cs` segue essa ordem. Os
  candidatos são os da própria janela (os eventos pendentes), e a resolução
  vai do último elo para o primeiro.
- **Divergência registrada:** o YugiRE paga a carta (manda ao cemitério) ao
  ativar. No original ela fica no campo até resolver, com o número do elo
  (V23).

## Pendências

- Mapear o tipo de tempo (`descr >> 6 & 0x3F`) para os eventos do YugiRE,
  caso a caso, a partir de `005976F0`/`005683F0`.
- Quais executores chamam `00598590` e com que `tipoEvento`. A tabela de
  `00597B50` já liga cada tipo a um texto: 1 vez do oponente, 3 fim de turno,
  5–8 invocações e Set, 0x12 declaração de batalha, 0x15 destruição em
  batalha, 0x17–0x1A contínuas e equipamento etc.
- Capturar em Proton um duelo humano com resposta e corrente, para confirmar
  o texto (0x10D ou 0xCC) e a ordem das perguntas.
