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

Pareamento por **sequência**: as âncoras (comandos que o motor mapeia às quatro palavras do registro) são alinhadas com
as linhas nativas por subsequência comum mais longa (`difflib`), não de forma gulosa. Só entram intervalos "limpos":
âncoras vizinhas também no App e sem comando nativo de tipo âncora entre elas. 64 âncoras pareadas, 49 intervalos limpos,
14 descartados (o original rodou um comando âncora que o App não produziu: divergência real a investigar à parte).
Diferença App − original, em atualizações de 30 Hz, por âncora de partida (mediana; resultado idêntico em duas execuções
do App, 11 042 e 11 052 quadros):

| Âncora | n | App − original | O que o original faz no intervalo |
| --- | ---: | ---: | --- |
| 0x03 avanço de turno | 5 | −81,0 | `0x01` (2134 ms) + `0x50` (566 ms) |
| 0x61 compra | 13 | −38,5 | `0x51` + `0x52` (566 ms cada) + `0x0D`/`0xE6` |
| 0xCE colocação | 5 | −18,5 | `0x6F`/`0x92` (≈1133 ms), `0x53`, `0x56` |
| 0xCF carta colocada | 3 | −39 | `0x55`/`0x02` (End Phase) |
| 0x33 declaração de ataque | 6 | −35,4 | `0x0C`/`0x35`/`0x80`/`0x75`/`0x30`/`0x31` |
| 0x3C remoção (snapshot) | 8 | **+22,5** | nada (4 atualizações no original, 26,5 no App) |
| 0x43 dano de LP | 1 | **+49,5** | nada (22 no original, 71,5 no App) |
| 0x7C remoção | 7 | −124 | efeitos (`0x72`, `0x8E`, `0x0A/0x0B`) que o App não executa como comandos |

**Achados:**
1. O App está **mais lento** que o original em `0x3C` (+22,5, constante em 8 de 8) e em `0x43` (+49,5): são os dois
   casos em que não há comando nativo no intervalo, logo a diferença é duração de animação do próprio comando. Candidatos
   de maior ganho: a remoção de batalha (`SnapshotBattleRemoval`, nativo 133 ms) e o dano de LP.
2. O App está **mais rápido** onde o original tem comandos sem contraparte no App: turno (`0x01`/`0x50`), fases `0x51`/`0x52`/
   `0x53`/`0x55`, notícias `0x6F`/`0x92`, bloco de batalha `0x30`/`0x31`/`0x35`/`0x80`/`0x75`.
3. **Armadilha do método (o motivo de 2):** com `labSession` ativo o App espelha a fase lógica e *suprime* banners de fase
   e de início de turno (`AdvanceDuelPhases`, "lab phase mirror only"). O harness atual mede esse caminho, então os banners
   não entram em nenhum dos intervalos. Esperar a apresentação ficar ociosa antes de cada decisão não mudou nada
   (11 042 → 11 052 quadros), o que confirma que nada está sendo exibido.
4. Constantes do App para os banners: 32 atualizações (fases comuns) e 40 (Battle); o original segura a cabeça da fila por
   17 (`0x50`–`0x52`) e 25 (`0x53`) atualizações e 64 no início de turno. Como a cabeça da fila e o banner visível são
   coisas diferentes, **não** dá para concluir daqui que a duração do banner está errada; é a próxima medição.

**Próximo passo:** rodar o caminho "ao vivo" da fase (banners, giro de turno) no harness, sem deixar a apresentação
produzir comandos (compra do turno, mudança de fase); medir também comandos não mapeados do App (início/fim) para
atribuir cada intervalo a um opcode; repetir em outro replay (jam/exodia) para separar regra de ruído.

## Limites do método (o que NÃO está provado)

- Só 143 dos 677 comandos do original têm contraparte mapeada; o resto do tempo está no intervalo, não numa medida.
- O original grava a ordem da fila com compras multi-carta expandidas e, a partir do registro ≈266 do chainlink, uma
  ordem que não coincide registro a registro com a do `.ydr`; por isso o pareamento é por palavras, não por índice.
- Um replay, uma execução do original; Wine/Xvfb com renderização por software lá e llvmpipe no App.
