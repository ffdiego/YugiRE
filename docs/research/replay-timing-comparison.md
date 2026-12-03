# Tempo do App × original no mesmo replay (03/12/2026)

Objetivo: conferir que **o comando de animação e o seu tempo** coincidem com o original, sem exigir pixel ou cor.
Ambos em Classic: o probe 92 lê o DWORD `005EB618` a cada troca de comando do original (valor **30** em todas as 677
trocas do replay) e o App usa o perfil Classic (30 atualizações/s, padrão desde e0e8494).

## Como rodar

```sh
python3 scripts/native_replay_play.py scratch/replays/X.ydr --seconds 720      # original sob Proton; probe.jsonl no RUN
scripts/app_replay_timing.sh scratch/replays/X.ydr scratch/timing-app-X.json   # App (gate real + loop de quadros) sob Xvfb
python3 scripts/replay_timing_compare.py scratch/proton-capture.RUN/probe.jsonl scratch/timing-app-X.json
```

O App toca o replay pelo mesmo `YdrReplayRunner` do Joey.Lab (decisões do replay → comandos), com `AppActionPresentationGate`
e a metade de atualização de `DrawDuel` (`AdvanceDuelFrame`) mais o desenho, em quadros fixos de 1/60 s numa thread de
renderização; uma thread de trabalho alterna com ela (ping-pong), então nada roda ao mesmo tempo. Um bombeamento sem janela
travou em estados que só avançam no desenho (voos, poses). O tempo é contado em quadros, não em ms de parede.

## Resultado do chainlink (694 registros; original 372 s, App 184 s)

Âncoras = comandos que o motor mapeia às quatro palavras do registro (compra, LP, colocação, declaração de ataque,
remoção, avanço de turno). 64 âncoras pareadas, em ordem, pelas palavras. Diferença App − original por intervalo até a
âncora seguinte, em atualizações de 30 Hz (mediana): 0x03 turno −81,5 (original: `0x01`+`0x50` ≈ 82); 0x33 ataque −48,5;
0x7C −61,5; 0xCE −23; 0xCF −30; 0x3C −10; 0x42 +1; 0x43 +50. Soma dos intervalos pareados: original 10 956, App 2 044.

**Leitura provisória (hipóteses, não verificadas no assembly):**
- O App não segura a fila durante o banner de início de turno/Draw Phase (`0x01` 2134 ms + `0x50` 566 ms no original): o
  comando de compra do turno começa 0,5 atualização depois do avanço de turno. O banner pode estar sendo desenhado em
  paralelo (PhaseBusy); falta medir início→fim da compra para saber se o tempo visível é o mesmo.
- Intervalos de ataque (`0x33`): o original gasta ≈ 83 atualizações em `0x0C/0x35/0x80/0x75/0x30/0x31` onde o App usa ≈ 33.
- `0x3C→0x7C` (remoção) e LP (`0x42/0x43`) ficam perto, mas com poucas amostras.

## Limites do método (o que NÃO está provado)

- As âncoras `0x61` são ambíguas (palavras iguais a cada compra); o pareamento guloso cruza trechos e produz os intervalos
  de −1370 a −350 (original com 7–10 comandos `0x72/0x8E/0x0A/0x0B` no meio que o App nem executa: o runner pula os
  registros dentro de blocos de efeito). Esses intervalos são limites inferiores, não medidas.
- Só 143 dos 677 comandos do original têm contraparte mapeada; fases, avisos, embaralhamentos e brilho de ativação não
  são âncoras. Próximo passo: registrar também os comandos não mapeados do App (início/fim) e parear por índice de
  registro do replay em vez de palavras, para atribuir cada diferença a um opcode.
- Um replay, uma execução; Wine/Xvfb com renderização por software no original e llvmpipe no App.
