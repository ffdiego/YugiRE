# V48 — janelas de pedido do jogador humano (09/12/2026)

Alvo: `joey_pc.exe` SHA256 db8fe7b7…, endereços VA. Captura: probe 94
(`RE/scripts/regression/94-wine-human-prompt-windows.gdb`) num Single Duel sob Proton, dirigido por
`RE/scripts/proton_drive.py`; sessão em `scratch/proton-capture.EKLrW9` (não versionada; capturas em `shots/`).

## Regra geral

- `005BF800(texto)` grava o texto em `00A53760`, zera o tipo `00A53770` e arma o pedido `00A53774 = 1`
  (`005BF972`/`005BF986`).
- `005BF9A0(tipo, arg)` só troca o tipo e o argumento (`00A53770`, `00A53758`).
- O laço principal (`005BC669`) chama o despachante `005BF9C0` a cada passada; com pedido armado e sem janela
  ativa ele constrói a janela da tabela `005BFC8C`: 0 → `0043F120` (um botão OK, grupo 0 de `button_e.txt`),
  1 → `0043F740` (sim/não), 2/3 → `0043FD20` (N botões), 6 → `004404E0` (posição), 7 → `004409F0` (moeda),
  8 → `00441210` (contagem de descarte), 9 → `00441780`.
- Logo, todo texto de pedido sem tipo explícito abre a janela de OK (ex.: dlg 0x5E alvo da lista, 0x65
  equipamento e, por hipótese, os textos por carta de `00592BB0`). Um texto seguido de `005BF9A0(1, 0)` vira
  pergunta sim/não (tributos).

## Observado (Monster Reborn)

1. `00593710`: com candidatos (`00599E30`), dlg 0x5E "Select a card from the list that you wish to designate
   as target." (probe: `k=t dlg=94`, sem `k=w`) → janela tipo 0 com OK (`shots/ok-window-0x5e.png`).
2. Depois do OK, a lista modo 6 (`0040C940(side, 6, …)` em `005936D4`) com o fundo `selectlist`
   (tijolos e areia), não o `gravelist` da consulta ao cemitério (`shots/list-after-ok.png`).
3. Escolhida a carta, dlg 0xF7 + `005BF9A0(6, 800)` → janela de posição (`shots/position-0xf7.png`).

## Observado (equipamento e tributo)

Segunda sessão `scratch/proton-capture.HCCmGy` (humano = lado 1; cartas forçadas no topo do deck com
`RE/scripts/native_force_cards.py`, ver [native-scenario-forcing](native-scenario-forcing-2026-12-09.md)).

- Axe of Despair: `k=t dlg=101` (0x65 "Designate the monster that you wish to equip.", caller `00593B6E`), sem
  `k=w` → janela de OK (`shots/equip-ok-0x65.png`). Depois do OK, a escolha é direto no campo, sem legenda
  (`shots/equip-field-pick.png`).
- Summoned Skull (1 tributo): `k=t dlg=1` (tabela `005EFA30`, caller `0059E7F3`) e `k=w type=1 arg=0` (caller
  `0059E7FC`) → janela sim/não "Summoning this monster requires 1 Tribute. Do you wish to Summon?"
  (`shots/tribute-yesno-0x01.png`); dlg 0x02 para 2 tributos. Com Sim, os tributos são escolhidos direto no
  campo, sem legenda e sem dlg 0x03 (`shots/tribute-field-pick.png`).

## Textos de alvo por carta (estático)

- `00593440` é o passo comum de alvo no campo; seus 13 chamadores (`00593970`, `00593BA0`, `005944D0`, `00594810`,
  `00594860`, `00594A10`, `00594B70`, `00594BB0`, `005952C0`, `00595310`, `005974D0`, `00597520`, `00597570`) são
  callbacks `target_preparation` de 63 cartas (`card_callback_slots`).
- Passo 0: com candidatos (`0059DCA0`), `00592BB0(card)` lê o resource ID (`004022E0`, CARD_ID.bin) e chama
  `005BF800(dlg)` sem tipo → janela de OK. Passo 1: escolha no campo (`005929D0`, `005BEED0`, `0059DC50`, `00592B00`).
- Tabela em `src/Joey.LookAndFeel/Dialogs/NativeTargetPrompt.cs`; `%s` por `005BDF40` (só o primeiro). Padrão 0x6F
  ("Designate 1 monster.") para Chain Destruction (969), Shadow of Eyes (1325), Bite Shoes (1330) e Collected
  Power (1527).
- Não capturado sob Proton; conferido no App sob Xvfb (Stop Defense, MST).

## Botão direito (estático)

- Janela de OK, vtable `005DACF8`: a entrada (+20h) é `0043F4D0`, que só chama a entrada do botão (+E8h, +30h). A do
  sim/não (`005DAD68` +20h, `0043FAF0`) lê o botão direito (entrada +34h) ou a tecla 0x14, fecha com "não"
  (`0043E0A0(0)`) e toca o som 2. Logo, o OK não tem cancelamento: botão direito e Esc não fazem nada. O Update
  (`0043F630`) é o do sim/não sem o segundo botão. Decompilação em
  [v48-ok-window-input.txt](../evidence/v48-ok-window-input.txt).

## Marca do tributo (estático, 10/12/2026)

- Escolha (`0059DF40` casos 3/5, `005AA440(0xf000f0)`): `00486CA0 → 004879A0 → 00486D80(…, 0)`, objeto de sacrifício
  (vtable `005DBD24`, `sacrifice.txt`) parado no contador 128. Mesma zona de novo: ignorada. Botão direito: `00486D20` e
  estado 1 (sim/não de novo).
- `00486CC0 → 00487B00`: com marca existente chama a virtual +14h (libera, contador até 384); sem marca cria no modo 1.
- Tributo na invocação: comando 0x68 (`004074F0`, um por carta): caso 0 espera a lista de efeitos esvaziar, caso 1
  `00486CC0` (libera), caso 2 espera de novo, caso 3 tira a carta do campo (`005700F0`, `005675C0`, `0040CE10`). Os
  comandos 0x34/0x35 (`00407A90`/`00407AC0`) são do fluxo de batalha (`005A0F00`, `005A1580`, `005A40F0`).
- Draw `004870B0` e Update `00487060`: [v48-tribute-mark-draw.txt](../evidence/v48-tribute-mark-draw.txt) e as
  instruções em [v48-tribute-mark-draw-ins.txt](../evidence/v48-tribute-mark-draw-ins.txt) /
  [ins2](../evidence/v48-tribute-mark-draw-ins2.txt); criação e liberação em
  [v48-tribute-mark.txt](../evidence/v48-tribute-mark.txt), [object](../evidence/v48-tribute-mark-object.txt) e
  [release](../evidence/v48-tribute-release.txt).

## Ritual (estático, 10/12/2026)

- `005999D0` estado 0x80: `00599850`/`00598ED0`/`00598F30` validam; m = 0xFF, devidas = nível do monstro; humano: dlg
  0xCF e `005BF9A0(9, nível)` (estado 100); CPU: estado 0x78 (escolhe sozinho pelo mesmo `00599140`).
- Janela tipo 9: construtor `00441780` (vtable `005DAE88`, `ritualdlg.txt`, +0x174 = nível), Update `00441AD0`
  (`005995E0`; fecha com `0043E0A0` quando `00599840` = 0), Draw `00441B10` (estrelas; sprite 1 se i ≥ nível −
  devidas). Evidência: [v48-ritual-window.txt](../evidence/v48-ritual-window.txt),
  [draw](../evidence/v48-ritual-window-draw.txt), [ins](../evidence/v48-ritual-window-ins.txt).
- `00599140`: legal se L ≥ R e L < m + R, senão `00599570(outros, n−1, R−L, min(m, L))`; da mão só com zona livre;
  a cópia do monstro de Ritual fica de fora. Pagamento: campo `00577B30`, mão `00575AF0` (não é o comando 0x68).
- Estados 100/99: acha o monstro na mão e abre a posição (`005ADB10`).

## Pendente

- Quando aparecem 0x03–0x05/0x43 (não vistos nos fluxos normais de tributo e equipamento).
- Na lista do original a miniatura mostra ATK/DEF embaixo e um ícone em cima; a nossa ainda não.

## Observado (escolha na mão do oponente, 10/12/2026)

Sessão `scratch/proton-capture.I65a9H` (não versionada; humano = lado 1; Confiscation idx 113 e The Forceful Sentry
idx 281 forçados no topo do deck, CPU com Armored Lizard). Estático em
[v48-opp-hand.txt](../evidence/v48-opp-hand.txt), [v48-bcec0.txt](../evidence/v48-bcec0.txt) e
[v48-hand-reveal.txt](../evidence/v48-hand-reveal.txt).

- Confiscation (`00589A90`) e The Forceful Sentry (`00589DB0`), com alvo no oponente (`00593CC0`), chamam `005BCEC0`
  = `005BCC70` tipo 5 → `005A9B50`. Passo 0: dlg 0xF4 "Select 1 card from your opponent's hand." na janela de OK
  (capturado nas duas cartas). Passo 1: `00579930(oponente, 3, 1)` e `(…, 4, 1)` ligam os bits 3/4 da mão; clique
  na mão do oponente (`005AA440(0x10000)`). Passo 2: o comando `005B9170(8, oponente, índice << 8 | 0xB)`. Passo 3:
  bits desligados.
- Na tela: depois do OK as cartas da mão do oponente aparecem de face, no lugar de sempre e ainda giradas 180°, sem
  legenda. O hover é o de sempre (a carta desce, moldura de seleção) e o painel de detalhe mostra a carta. Ao clicar,
  a mão volta a ficar de costas na hora, e a carta escolhida vai ao Cemitério (Confiscation) ou ao Deck (Sentry, deck
  35 → 36).
- De brinde: o Delinquent Duo da CPU fez o humano descartar pela janela tipo 8 "Discard from your hand." com um verso,
  como já portado.
- Rigras Leever (`0058EA30`) usa o tipo 1 (`005BCDC0`) para cada lado, isto é, cada jogador descarta da própria mão,
  diferente do texto da carta; não alterado.

## Lido e observado (Kunai with Chain e Skull Lair, 10/12/2026)

Evidência: [v48-kunai.txt](../evidence/v48-kunai.txt), [v48-skull-lair.txt](../evidence/v48-skull-lair.txt),
[v48-nbutton.txt](../evidence/v48-nbutton.txt).

- Kunai with Chain: `0057FAE0` só aceita fora do contexto 0x480 um monstro próprio de face; `00594520` mostra
  "Designate one of your own monster that you wish to equip." (OK) e o humano clica; a carta fica equipada (+500).
  Capturado sob Proton com o Kunai forçado no deck. No contexto 0x480 (declaração de ataque, atacante do oponente de
  face em Ataque e não blindado) o humano recebe dlg 0x103 na janela tipo 3 e a CPU fica com "ambos"; observado pelo
  mantenedor no original em 11/12/2026 (a nota anterior, "só a CPU", estava errada). Portado (passo `ChooseOption`).
- Skull Lair: `00583240` devolve 3 para a carta baixada (sempre ativável) e 2 quando há monstro de face com Nível
  entre 1 e o tamanho do próprio Cemitério; com 2 e virada do Set, sim/não 0x10E "Use the effect now?" (não: fica
  de face sem efeito). `0057CE80`: OK 0xA4 "Select the number of monsters to remove from the graveyard.", lista
  modo 0x23 (até 12, botão direito encerra), reaberta sem o texto enquanto `0059DCA0` não acha monstro de face do
  Nível igual à contagem; banimento; `00591040` mostra OK 0x6D "Designate a monster that you wish to destroy." e o
  clique (região 0xE000E0, `0057C1C0`) escolhe o alvo. A CPU toma a maior contagem que acerta um monstro do oponente,
  senão um próprio.
- `0043FD20`: janela de N botões (tipos 2/3 de `005BF9A0`), botões `3taku_*` de `button_e.txt` a 0x17 px um do outro.
  Vtable `005DADA8`: Update `004402A0` (setas 1/2 movem o foco +ECh e o cursor; entrada 6 clica o foco; o botão clicado
  grava o índice em +10h), Draw `00440470` (moldura, botões, depois o texto), entrada `004401C0` (botão direito ou 0x14
  só com padrão +F0h ≥ 0), espera `00440260`. Base `00487E70(texto, 0)`: sem a faixa 0x28. Centro do botão i de n:
  `cy + alturaTexto + 0xE + (i − n)·0x17 − h/2`. Evidência: [v48-nbutton-window.txt](../evidence/v48-nbutton-window.txt),
  [v48-nbutton-ins.txt](../evidence/v48-nbutton-ins.txt), [v48-nbutton-vtable.txt](../evidence/v48-nbutton-vtable.txt).

