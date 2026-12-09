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

## Pendente

- Textos por carta de `00592BB0` (ID de carta → dlg); quando aparecem 0x03–0x05/0x43 (não vistos nos fluxos
  normais de tributo e equipamento).
- O botão direito na janela de OK (vtable `005DACF8`) não foi lido.
- Na lista do original a miniatura mostra ATK/DEF embaixo e um ícone em cima; a nossa ainda não.
