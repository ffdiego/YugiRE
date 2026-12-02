# Replay no original: reprodução e tempo por comando (02/12/2026)

**Alvo:** `joey_pc.exe` SHA256 `db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de`, sob Proton + Xvfb
(`scripts/proton_capture.sh`). Dinâmico: o replay `chainlink-replay.ydr` tocado no Replay Mode do original.

## Como rodar

```sh
python3 scripts/native_replay_play.py scratch/replays/X.ydr --seconds 300   # toca e grava probe.jsonl
python3 scripts/native_replay_timing.py scratch/proton-capture.*/probe.jsonl scratch/replays/X.ydr --json out.json
```

- O jogo lista os replays em `C:\Yu-Gi-Oh! Power of Chaos Common\` (a pasta que ele mesmo cria, com `system.dat`), não em
  `C:\joey\saves`. `YUGIRE_REPLAYS="a.ydr b.ydr"` em `proton_capture.sh` copia os arquivos para lá (prefixo descartável).
- Navegação (800×600): clicar (400,300) sai da demonstração; DUEL MODE (400,340); REPLAY MODE (400,490); primeiro replay da
  lista (330,240); LOAD (355,387). `scripts/proton_drive.py RUN_DIR shot|click|key|type` envia eventos X (libXtst) e tira
  screenshot; serve para explorar outras telas.
- Sonda `scripts/regression/92-wine-replay-command-timing.gdb`: a cada mudança do comando da cabeça da fila
  (`00A550A0/A4`, visto em `005B9470`) grava o instante; `005B9170` registra os enfileiramentos. Só 9 comandos passam por
  `005B9170` (os da abertura); o restante do replay entra na fila por outro caminho. A demonstração que o jogo inicia
  sozinha vem antes: o analisador usa o último duelo (o último `0x14`).

## O que foi observado (chainlink, 212 comandos)

- A ordem dos comandos do original coincide com a do `.ydr` do início ao fim do trecho gravado (o `0x61` de várias cartas toca
  uma carta por vez, com argumento regressivo).
- O relógio é quantizado em ~33 ms (quadros de 30 Hz). Durações da cabeça da fila, em ms (mediana):

| Opcode | ms | | Opcode | ms |
| --- | ---: | --- | --- | ---: |
| 0x61 compra | 400 | | 0x31 resultado de batalha | 1100 |
| 0x01 início de turno | 2134 | | 0x33 declaração de ataque | 1099 |
| 0x50 / 0x51 / 0x52 fases | 566 | | 0x3C snapshot de remoção | 133 |
| 0x53 Battle Phase | 833 | | 0x42 / 0x43 LP | 1833 / 734 |
| 0x55 End Phase | 567 | | 0x6F / 0x70 | 1133 / 1400 |
| 0x20 | 300 | | 0x60 embaralhar deck | 1399 |
| 0x02 / 0x03 / 0x0D / 0x0C / 0x30 / 0x56 | ~33 | | | |

Os ~33 ms são comandos sem espera própria; o tempo visível de um efeito é a soma dos comandos que o compõem. A comparação
com a apresentação do App (duração por gate) é o próximo passo e a resposta à pergunta de tempo da fatia A11.

## Limites

- Uma execução, um replay; a janela de 170 s cobre ~210 dos 694 comandos. Aumentar `--seconds` para o replay inteiro.
- O replay no original só repete resultados gravados: não mostra decisões. Serve para tempo, aparência (screenshots com a
  sonda 89) e estado em memória.
- O tempo medido é o do Wine/Xvfb com renderização por software, não de uma máquina Windows.
