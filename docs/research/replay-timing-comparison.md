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

## Fases ao vivo e retenção nativa do aviso (03/12/2026, 2.ª rodada)

O harness agora toca o caminho **ao vivo** da fase (banners, giro de turno), sem que a apresentação produza comandos:
com `replayFrameElapsed` ativo, `AdvanceDuelPhases` não espelha mais a fase; no aviso de Draw ele espera a compra
de turno do próprio replay (`replayTurnDrawDue`) em vez de chamar `TryQueueTurnDraw`. Para isso o gate passou a
deixar terminar a continuação que sobra do lote do turno anterior (descarte de End Phase), que antes travava fila e
fase uma esperando a outra (também valia no jogo ao vivo).

**Evidência nativa (objdump no EXE de referência):** o comando de fase `00404920` inicia o aviso e depois consulta
o painel até ele ficar livre. A consulta de ocupado do painel (vtable `005DBB1C`, slot `0x14`, `004812B0`) devolve
ocupado enquanto o giro (`+0x150`) está abaixo de `0x200` **ou** o contador do aviso (`+0x14C`) está abaixo de `0x80`.
O aviso continua desenhando o fade de `0x80` a `0x100` (32 atualizações; Battle 40), mas a fila já segue: 16
atualizações (Battle 24) + uma de consulta = os 17/25 medidos na cabeça da fila. A compra de turno (`0x61`) vem depois
da retenção de `0x50`. O App adotou isso: `NativePhaseNotice.HoldUpdates` (16/24) define `PhaseBusy`, o banner
continua visível até 32/40, e a compra de turno é enfileirada após a retenção do aviso de Draw.

Exceção (relato do mantenedor, 03/12): na troca de turno, `00481230(-1)` chama `00480BC0`. Essa função reescreve o
mesmo aviso (estado `+0xA0` = 6, contador `+0xA4` = 0), então o fade do End Phase termina quando o giro do turno
começa. O App antes deixava o "End" desbotando por baixo do aviso do próximo turno. Agora zera o aviso nesse ponto,
sem mudar o tempo, que já seguia a retenção.

Resultado no chainlink (Match, 15 352 quadros; antes 11 042 no espelho e 17 273 ao vivo com retenção de 32/40):

| Âncora | espelho | ao vivo, retenção 32/40 | ao vivo, retenção nativa |
| --- | ---: | ---: | ---: |
| 0x03 avanço de turno | −81,0 | −17,0 | **−1,0** |
| 0x61 compra de turno → colocação | (−38,5 geral) | +47,5 | **−7** |
| 0xCE colocação (inclui Battle `0x53`) | −18,5 | +11,9 | **−2,5** |
| 0xCF fim (`0x55`/`0x02`) | −39 | −6,5 | **−3,5** (n=2 limpos; o 3.º tem efeito) |

O que sobra é fora da fase: `0x3C` (+22,5) e `0x43` (+50) mais lentos no App; o bloco de batalha `0x33` (−35, comandos
`0x30`/`0x31`/`0x35`/`0x80`/`0x75` sem contraparte) e efeitos (`0x7C`, compras dentro de efeito) mais rápidos.

**Próximo passo:** `SnapshotBattleRemoval` (nativo 4 atualizações, App 26,5) e dano de LP (`0x43`: 22 × 72), com
evidência nativa antes de mudar; depois o bloco de declaração de ataque. Repetir em outro replay (jam/exodia) exige
nova captura do original (≈13 min com `scripts/native_replay_play.py`).

## Comando de LP e ordem da batalha (03/12/2026, 3.ª rodada)

O `--timing-out` agora lista também `allCommands` (todo comando do App com quadros de início e fim), para atribuir cada
intervalo a um comando.

**Comando de LP (`0x42`/`0x43` → `00408470`, objdump):** máquina de cinco estágios em `A558AC & 0x7F`. 0: se nenhum dos
dois contadores de LP (`+0xE98`/`+0xED8`) já está retido, pede `0047C4F0(delta, -1, 1)` (com retenção: só a rampa).
1: espera a consulta de ocupado dos dois (`0047C4B0`: rampa `+0x34` < 0x100 ou delta sem retenção). 2: conta 0x80 por
atualização nos bits 7–13 até passar de 0x500 (11 atualizações). 3: `0047C4F0` de novo, que só libera a retenção.
4: espera o consumo. O flash depois do último passo não retém. Uma cura de 1000 no original segura 55 atualizações =
1 + 32 + 11 + 1 + 10. O App passou a modelar isso (`NativeLifePointPresentation.CommandPauseUpdates`, `CommandBusy`):
curas 54/55 e 50/51; antes, o flash de 31 também retinha.

**Dano de batalha:** o original segura o `0x43` só 22 atualizações porque a rampa já foi pedida antes, pela
apresentação do combate (`00414110` estado 7, chamada em `00414261`, retenção 1; ver
[V06](native-attack-life-routing-2026-11-24.md)), durante o `0x31` (33 atualizações). O App não tem a apresentação do
resultado de batalha e pede a rampa só no `DamageCommand` (52 atualizações; +32 no intervalo).

**Ordem da destruição:** no original a batalha é `0x31` (33) → `0x3C` (4) → `0x43` (22) → `0x7C` (27, a explosão). No App
o `SnapshotBattleRemoval` tira o monstro do campo e segura a explosão (26), o dano vem depois e o `FinishBattleRemoval`
não segura nada. A duração da explosão coincide, mas está no comando errado. Corrigido depois, por decisão do mantenedor (seção abaixo).

**Próximo passo:** (1) decidir a ordem da destruição acima; (2) feito na 4.ª rodada; (3) segundo replay com nova
captura do original.

## Resultado de batalha `0x31` (03/12/2026, 4.ª rodada)

**Evidência (objdump):** o handler `00407A20` chama `00413BA0 → 004140B0`, que põe o mesmo objeto da espada
(`005F2FC4`) no estado 7. Ele só vai para o 6 quando o alvo existe, o lado não atacante não leva dano e as flags do
registro não têm o bit 1. No chainlink as flags são 3 ou 6 (bit 1 ligado) ou o alvo é −1, então nenhuma batalha passa
pelo 6. Depois o handler consulta `00413B80`, ou seja, o slot +4 `00413F10`, ocupado nos estados 4, 6 e 7. O estado 7
(`00414180`), no contador 0, pede o LP dos dois lados com retenção (`00414261`), toca o som de dano e marca um objeto
de carta (`0041CEE0`, modo 2, 0x100). Depois soma 8 até 0x100: são 32 atualizações, e todo `0x31` medido segura 33.

**App:** a resolução devolve o dano que o Core enfileirou (`BattleCalculationObservation.PlannedDamage`, um plano: o
Kuriboh ainda pode cancelá-lo). Depois da espada, o gate segura `NativeBattleResult.Updates` (32) e prepara a rampa do
LP com retenção (`PrepareHeldChange`). Quando o `DamageCommand` chega, sobram só a pausa e o consumo. Se o dano não
chega, o pedido é cancelado quando a fila fica ociosa; isso é hipótese, porque o ponto de cancelamento do original não
foi recuperado. O visual do objeto de carta do estado 7 **não** está portado, nem o som: `0x414273` toca `0x10000009` só quando uma carta foi marcada e nenhum LP foi pedido (destruição sem dano); com dano, o som vem do pedido de LP (`0047C4F0`). O dano letal mantém o número inteiro (o alvo do Core é limitado a 0; teste em `NativeLifeDeltaChecks`). O ataque direto segue sem essa retenção:
o total do App (espada 32 + dano 59) já fica a ~4 atualizações do original (33 + 33 + 29).

Chainlink (Match, 15 704 quadros): bloco de ataque `0x33` −35 → **−3,4**; LP de batalha `0x43` +32 → **0,0**. Os 8
replays do `ydr-replay` continuam iguais (7 Match, relinquished Inconclusive em 987), e o exodia2 (Kuriboh) fecha em Match
também pelo App.

**Resta:** `0x3C` +22,5, a explosão no snapshot (ordem da destruição, decisão do mantenedor acima); efeitos
(`0x7C`/`0x61` dentro de efeitos, comandos nativos `0x72`/`0x91`/`0x0A`/`0x0B` sem contraparte); segundo replay com
captura nova.

## Validação fora da amostra: jam (03/12/2026)

Nova captura do original (`native_replay_play.py jam.ydr --seconds 1500`, 1357 comandos, palavra de velocidade 30) e o
App no mesmo replay (Match, 34 570 quadros). 219 âncoras pareadas, 191 intervalos limpos. Mediana App − original:

| Âncora | n | chainlink (ajuste) | jam (fora da amostra) |
| --- | ---: | ---: | ---: |
| 0x03 avanço de turno | 54 | −1,0 | **−1,0** |
| 0x33 ataque | 12 | −3,4 | **−4,5** |
| 0xCE colocação | 23 | −2,5 | **−2,5** |
| 0xCF fim | 14 | −3,5 | **−4,0** |
| 0x3C snapshot | 13 | +22,5 | **+22,5** (explosão no comando errado, pendente) |

LP: o `DamageCommand` de batalha com rampa preparada segura 12,5–13 atualizações no App contra 15 no original
(intervalo `0x43` sem comandos nativos); curas 48,5–53. As medianas de `0x43` (+19,5) e `0x42` vêm de intervalos com
efeitos (Drill Bug, Parasite Paracide, tokens) que o App executa antes do `FinishBattleRemoval` (`0x7C`) e o original
depois, ou com comandos nativos sem contraparte (`0x72`, `0x91`, `0x8F`, `0xA5`). Isso é ordem de efeitos, não duração.

## Ordem da destruição como no original (03/12/2026, decisão do mantenedor)

O mantenedor decidiu que a ordem dos eventos e o tempo de "drama" seguem o original. Na batalha comum, o `0x3C`
(`SnapshotBattleRemoval`) agora só registra a remoção. O monstro fica no campo durante o dano (`0x43`) e a janela de
resposta, e sai do campo com a explosão no `FinishBattleRemoval` (`0x7C`), que também o leva ao cemitério. O FLIP mantém
o `DetachBattleRemoval` próprio. Se o monstro já saiu por outro meio durante a janela, a remoção é pulada em vez de falhar.

| Âncora | chainlink antes → agora | jam antes → agora |
| --- | ---: | ---: |
| 0x3C snapshot | +22,5 → **−3,5** | +22,5 → **−3,5** |
| 0x43 LP de batalha | 0,0 → **0,0** | (efeitos) |
| 0x7C remoção | (efeitos) | −26 → **−2,5** |

Os −3,5 restantes do `0x3C` são a retenção de 4 atualizações do original no registro, ainda não investigada. Os 8
replays do `ydr-replay` continuam iguais. O resto da diferença está nos efeitos (comandos nativos `0x72`, `0x91`,
`0x8F`, `0x0A`/`0x0B` sem contraparte, e a ordem dos efeitos de dano de batalha em relação ao `0x7C`).

## Uso do efeito (`0x72`), Standby e compra (03/12/2026, 5.ª rodada)

**Comparador.** A sonda 92 registra a cabeça da fila só quando as palavras mudam. Dois comandos idênticos seguidos
(Appropriate comprando 2: `0x61 1 1`, `0x61 1 1`) viram uma linha nativa. O comparador passou a juntar do mesmo jeito
as âncoras idênticas e seguidas do App (sequências adjacentes). Os números de `0x61` das seções anteriores (−32, −38)
**não são comparáveis** aos de agora. Mesma ferramenta, antes → depois desta rodada: chainlink −1192 → −936 atualizações
no total; jam −2917 → −2575.

**Compra nativa = 12 atualizações por carta (estático + medido).** `0x61` → `00571E30` tem três estágios (0→1, 1 move a
carta por `0040CDB0`, 2 decrementa a contagem). Entre eles o portão `005BC740 → 005BDC40 → 0040CF20` não chama o
despachante enquanto a carta anda (8 passos de `00418B60`) e ainda devolve ocupado na chamada que libera: 3 passagens +
9 = 12. O App leva 9 (8 + 1). A diferença de 3 é a mesma das outras âncoras (−1 a −4: passagens do handler) e não foi
portada.

**Uso do efeito `0x72` = 20 atualizações** (`00406B20`, brilho `00450260` no lugar da carta, 17 passos + passagens). O
App já tinha o equivalente (`ShowCardEffectCommand`, 20), mas só nos gatilhos de monstro. Agora:

- Um gatilho de carta virada para cima que vira elo (Appropriate, Card of Safe Return) mostra o uso antes da corrente,
  depois de aceita a pergunta opcional. Isso inclui a zona de Magia/Armadilha, com o brilho da cor de Magia/Armadilha,
  porque `00406B20` passa o índice da carta a `00450260`. Chainlink: compra → 2×`0x72 1141` → `0x0A`×2 → `0x0B`;
  as quatro lacunas de −42 caíram para menos de 15.
- Um efeito de Standby que tem algo a fazer mostra o uso antes de agir (jam: `0x72 1441` antes dos 800 PV, `0x72 1426`
  antes da ficha). Sem nada a fazer, não mostra (o jam não tem `0x72` nesses turnos). Na End Phase o original não mostrou
  `0x72` nos dois replays, então lá nada muda. Antes de manutenções (pagar ou destruir) o brilho é **hipótese**: não há
  replay com elas.

**Standby como comando (`0x51`).** Ordem nativa no jam: `0x61`, gatilhos da compra (`0x88`, `0x72`, `0x42`), `0x51`,
efeitos da Standby, `0x52`. O Core agora oferece os eventos da compra antes e enfileira `BeginStandbyPhaseCommand`.
Esse comando abre a Standby uma vez por turno e então agenda revivals, cartas separadas, Dark Zebra e efeitos de
Standby. O App mostra o aviso nesse comando e segura a fila durante o hold (16 atualizações). A ordem gatilhos da compra
→ Standby foi **observada** no jam. A posição do revival e da carta separada em relação aos gatilhos da compra é
**inferida**. Padrão compra → `0x51` → `0x72` → cura: −40 → −2.

**Aberto.**
- ~~FLIP com devolução ao deck antes da Battle Phase no jam~~: não era divergência. O Parasite Paracide (762) é virado
  na Main Phase nos turnos 35, 37 e 39 nos dois lados (registros 741–750, 809–818, 865–874). O comparador é que
  pareava turnos diferentes num trecho repetitivo (turnos 33–45). Agora ele só pareia âncoras do mesmo turno (a
  contagem de `0x03` faz parte da chave): 120/120 âncoras no chainlink, 257/257 no jam. Os totais passam a somar mais
  lacunas (chainlink −1891 em 109, jam −3840 em 243) e não se comparam com os anteriores.
- `0x91`: virada + reação do Joey (seção acima). `0x70` (42), `0x8E`/`0x8F` (11) e o `0x72` de cartas ativadas da mão continuam sem contraparte no App.

## Ativação de carta baixada (`0x91`) e reações do Joey (6.ª rodada)

**Handler.** `0x91 → stub 005B96C7 → 00408030`, quatro subestados em `00A558AC` (tabela `004081F4`):
- **0 (`00408099`):** `00403BC0(lado, carta)` despacha `005DA3D8 = 00402BE0`. É a reação do lado do Joey (lado =
  `(~00A54E5C)&1`), que sorteia a fala com o RNG de apresentação `0055C140`.
- **1 (`004080C8`):** espera todos os objetos da cena `[005F3280+132C, +1330)` ficarem livres (`vtable+4`). Depois,
  se a carta ainda está baixada, pede o modo 2 em `0040CD70`. `0040CF20 → 0040CFA0` toca o som raw 6 (`card_open`)
  e vira a carta com `0041D580 → 004189D0`, em 8 passos de face mais o commit. A probe 93 registra o fim em
  `0040D051`.
- **2 (`0040815F`):** marca a face, `00570710` grava só um bit e `00403BF0` despacha `005DA3DC = 004030F0`. É a reação
  do outro lado.
- **3 (`004081AE`):** espera de novo os objetos da cena.

A reação é o objeto de `00402E00(reação, som)`, vtable `005DA840`:
- O ocupado `00416BB0` é `obj+1C && obj+4`.
- O contador soma 8 por atualização. O objeto se desliga com contador ≥ 256 e a fala terminada.
- Esse é o modelo de `NativeReactionPlayback`.

**Probe 93** (`scripts/regression/93-wine-replay-reaction-timing.gdb`) é a probe 92 mais `00402E00` e `0040D051`.
Jam no Classic, captura `scratch/proton-capture.BMbYGj`, até o turno 52. Os 12 `0x91` medidos (atualizações desde
o `0x91`):

| Lado | Reação (chamador) | Fala, duração do WAV | Fim da virada | `0x0E` |
| --- | --- | --- | ---: | ---: |
| Joey (0) | 2 (`00402DA7`) | `0x38` Joey_20, 111 | 122–123 | 125–126 |
| Joey (0) | 2 (`00402D7A`) | `0x33` Joey_15, 109 | 120 | 123 |
| Joey (0) | 10 (`00402DD9`) | `0x39` Joey_21, 206 | 218 | 221 |
| outro (1) | 4 (`00403303`) depois da virada | `0x52` Joey_46, 45 | 10 | 60 |
| outro (1) | 4 (`00403303`) depois da virada | `0x53` Joey_47, 54 | 10 | 68 |
| outro (1) | 4 (`004032DE`) depois da virada | `0x57` Joey_51, 21 → piso 32 | 9 | 44 |

**Regra observada.** A reação segura a fila por max(32, duração do WAV a 30/s) mais cerca de 3 atualizações. A virada
leva 9–10:
- No lado do Joey, a reação vem antes da virada, porque o subestado 1 espera por ela.
- No outro lado, a reação vem depois, e o subestado 3 espera por ela.
- O `0x72` seguinte (brilho, 20) não muda.

O App faz a revelação em 29 (virada 9 + brilho 20), sem reação. Faltam ≈ 50–60 por revelação do outro lado e
≈ 110–210 do lado do Joey. No jam antigo isso soma a maior parte dos 986 do `0x91`. Duração do WAV medida no
`Voice.dat` local, pelo cabeçalho `fmt`/`data`.

**Outras reações na mesma captura.**
- `0xCF` da mão: reação 7/`0x3A` (lado do Joey) e 4/`0x57` (outro lado). As duas já existem no App: `reaction07` e o
  pedido `PlayerActivationSound`.
- `0xE6`: `004036D6`, som `0x4D`.
- Pedidos (0, 0): não criam objeto.

**Aberto.** Portar as reações da revelação exige três coisas:
- os seletores de `00402BE0` e `004030F0` (classe, ID e RNG de apresentação);
- o desenho dos bustos `reaction02/04/10`, cujos manifestos têm grupos `12`, `13` e `1001` que o `NativeReaction07` não
  lê (Draw `00416BC0`);
- a voz.

Sem esse desenho, segurar a fila seria uma pausa sem imagem, e a pesquisa de reações proíbe isso. É trabalho da
trilha V18/V31, não de ordem.

## Passagens do handler em comandos que movem carta e `0x8F` (7.ª rodada)

**Medido nas três capturas** (jam `1D97Dn`, chainlink `oWe014`, jam `BMbYGj`), duração da cabeça até a cabeça seguinte:

| Comando | Original | App antes | Notas |
| --- | ---: | ---: | --- |
| `0x61` compra | 11–12 | 9 | estático `00571E30`: 3 passagens + 9 |
| `0x8E` descarte (mão → GY, inclusive End Phase) | 11 (48 de 50) | 8 | `00408EE0` |
| `0x79` destruição por efeito | 7 (74 de 79) | 4 | |
| `0x8F` Magia/Armadilha resolvida → GY (`00409240`) | 11 (46 de 53) | 0, ou 9 só para Magia da mão | |

**App.**
- `NativeCommandPacing` fixa o mínimo de cada um desses comandos, contado do início em atualizações:
  - compra 12;
  - descarte 11;
  - destruição 7;
  - resolvida → GY 11.

  O portão segura a conclusão até lá. São as passagens do handler e a chamada que libera ainda ocupada, que a viagem
  do App sozinha não tem.
- Todo `SendToGraveyardCommand` da zona de Magia/Armadilha (carta resolvida) agora viaja até o GY. Antes, só a Magia
  ativada da mão viajava; Armadilhas e Magias baixadas reveladas iam direto.

Harness (comparador por turno, Classic):
- chainlink −1891 → −1490 (compra: mediana −5,8 → +1,0; `0x42` −12,5 → −1,5; `0xCF` −13,0 → −3,5);
- jam −3758 → −3481 (compra: mediana −4,0 → 0,0).

A compra só com compras soma 63 no App e 60 no original (5 cartas). Isso é a meia atualização por quadro de 60 FPS,
não ajuste. Replays `ydr-replay` inalterados.

**Drill Bug sem Parasite no Deck.** O `0x43` de mediana +19,5 no jam não era duração. Era o uso (`0x72`, 20) que o App
mostrava depois do dano de batalha do Drill Bug mesmo sem Parasite Paracide no Deck. Nesse caso o original vai direto
ao `0x7C`, nos 8 casos do jam. Agora o Core não agenda o uso nem a busca sem Paracide (observado). `0x43`: +19,5 → −0,5.
Total do jam −3481 → −3644, porque o App deixou de ter um tempo que o original não tem. Replays inalterados.

**Aberto.**
- As reações do Joey: feitas na seção seguinte.

**Passo anterior (feito acima):** rodar o caminho "ao vivo" da fase (banners, giro de turno) no harness, sem deixar a apresentação
produzir comandos (compra do turno, mudança de fase); medir também comandos não mapeados do App (início/fim) para
atribuir cada intervalo a um opcode; repetir em outro replay (jam/exodia) para separar regra de ruído.

## Reações do Joey no App (8.ª rodada)

`NativeReactionBank` (LookAndFeel) lê qualquer `reactionNN.txt` como o Draw `00416BC0`:
- a base recortada pelo quadrilátero das linhas 1–4;
- os dois grupos (cabeçalho nas linhas 5 e 8) com os códigos 1/2/9, 3/8, 10, 4, 11 e 12.

`NativeReactionSelector` porta `00402BE0` (lado do Joey) e `004030F0` (outro lado). `NativeJoeyVoice` mapeia o pedido
para `Joey_NN.wav`.

O App (`LiveActivationReaction.cs`) toca a reação nas ativações da mão e de carta baixada de classe 21/22:
- **Lado do Joey (o lado de longe):** a reação vem antes da viagem ou da virada.
- **Outro lado:** a reação vem depois, antes do brilho. Ela substitui a legenda "Spell activated", que era
  provisória.

A fila espera:
- o contador ≥ 256;
- a fala pelo comprimento do WAV, lido do cabeçalho em `Voice.dat` (`JoeyVoiceLengths`), com ou sem `--no-audio`.

A reação 0 é só som, como `00403090`: espera a fala, sem mínimo.

O harness agora vê o duelo do lado 1, como o Replay Mode (`00A54E5C&1`). Assim o Joey é o lado 0 nos dois.

**Chainlink:** total −1490 → −1214. Três lacunas de `0x7C` com `0x91` foram de −45/−53 para +4/+12. Uma ficou em +81:
o original sorteou a reação só com voz (`Joey_18`, 39 atualizações, `0x91` = 52) e o App sorteou a `Joey_20`
(111 atualizações).

**Jam (captura da probe 93, mesmo trecho de 220 lacunas):** total −2932 → −2422.
- As lacunas com `0x91` do lado do Joey foram de −116,5 para −3,5 e de −167,0 para +3,0.
- As do outro lado foram de −60,5 para −3,5 e de −42,5 para +14,5.
- Duração no App (reação + `0x72`): 142 contra 125 + 1 + 20 no original, e 86 contra 60/68 + 21.

**Limites.**
- O RNG de apresentação do App não é o `0055C140`, por isso a fala sorteada pode diferir.
- O modo de seis escolhas foi ligado na 9.ª rodada (seção seguinte).
- A reaction10 (códigos 1001/13) não é desenhada: a fala e a espera acontecem, o busto não.
- Os IDs especiais dos dois seletores ainda não reagem, e a reação 0 de `0xE6` (`0x4D`, `004036D6`) ainda não tem
  contraparte.
- Os pixels dos bustos ainda não foram comparados com o original.
- O `0xCF` com −207,5 foi resolvido na 9.ª rodada.

## Reação do Joey ao baixar carta e modo de seis escolhas (9.ª rodada)

**`0xCF` de −207.** No jam, 4 Sets do Joey seguram a fila por 237 atualizações em vez de 34: DNA Surgery (turno 0),
Scapegoat (14), Magic Drain (26) e Michizure (40). Nenhum passa por `00402E00`, por isso a probe 93 não os registrou.

O subestado 0 de `CF` (`00405CB0`) despacha conforme o caso:
- Set: `00403C50 → 005DA3E4 = 00403700`.
- Ativação: `00403BC0`.

`00403700` só age no lado do Joey e cria o busto direto com `004166F0`: `bust_up/reaction05.txt` (`005EB578`), fala
`0x10000041`. Isso acontece quando o turno `00A577F8` está fora de `[005EB558, 005EB558 + 8)`, e a função grava o
turno em `005EB558`. O PE começa esse valor em −8.

Os Sets do Joey nos turnos 6 e 18 caem dentro da janela e ficam em 34, como o modelo prevê. No App, `BeginLiveSetReaction`
toca a reação, e o voo da carta espera a reação terminar. Os 4 casos foram de −207,5 para −3,5; jam −2422 → −1606. No chainlink, os 2 casos iguais foram para −3,5/−2,0.

**Modo de seis escolhas.** `00A577FA` guarda duas coisas:
- bit 0: o jogador do turno, invertido por `004048C0` junto com `00A577F8++`;
- bits 1–3: a fase, gravada por `00404920` com o argumento do opcode `0x50+n` (3 = Battle Phase).

Portanto, seis escolhas = Armadilha do Joey no Battle Phase do oponente. A reaction10 do jam (turno 25) veio logo depois
de `0x53`/`0x56`/`0x33`.

Com o modo de seis escolhas ligado:
- A lacuna da reaction10 no jam foi de −130,5 para −35,5 (o App sorteou outra das seis).
- Totais: jam −1511, chainlink −806 (antes −2422 e −1214).

**Reaction10 continua sem busto.** O código 13 compõe uma máscara com um fundo que rola pelo progresso
`contador·256 / max(256, voz·8)` (`004AD9C0`, superfície em `obj+B0`). Os grupos com flag (1001) desenham pela via
`00417F40` + `[+0x4C]`. Portar sem quadros nativos para comparar seria inventar a composição.

## Limites do método (o que NÃO está provado)

- Só 143 dos 677 comandos do original têm contraparte mapeada; o resto do tempo está no intervalo, não numa medida.
- O original grava a ordem da fila com compras multi-carta expandidas e, a partir do registro ≈266 do chainlink, uma
  ordem que não coincide registro a registro com a do `.ydr`; por isso o pareamento é por palavras, não por índice.
- Um replay, uma execução do original; Wine/Xvfb com renderização por software lá e llvmpipe no App.
