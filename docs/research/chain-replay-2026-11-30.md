# Replay de correntes do mantenedor (30/11/2026)

**Fonte:** `scratch/replays/chainlink-replay.ydr` (não versionado), 5790 bytes, SHA256
`d4712215778e9e49d2aaddb134fd9ca84e62efb8ea5639cf6357d047d8574983`, gravado pelo mantenedor no Joey original. Lido com
`python3 scripts/inspect_joey_replay.py <ydr> --csv <csv>` (694 registros, 16 turnos).
Lado com bit alto 0x8000 = mantenedor (lado 1 abaixo).

## Leitura dos registros

- `0x72 <cardId> <arg>`: o efeito de uma carta é usado. O byte baixo de `arg` coincide
  com a região da carta (0x05/0x08 Card of Safe Return, 0x07 Time Machine, 0x0E Revival Jam).
- `0x0A <região> <n>` / `0x0B <região> <n>`: abre / resolve o elo `n` de uma corrente.
- `0x61`: uma carta comprada. `0xE6 <cardId>`: o monstro volta ao campo.
- Hipótese de leitura, não validada por breakpoint.

## Turno 8 (registros 248–278)

O mantenedor compra 5 cartas fora da Draw Phase (carta 590, descarte de ambos). O
oponente vira **Appropriate** uma vez (`0x0E 5 1 1`, `0x72 1141`), sem compra extra.
Confirma: uma resposta por compra, não por carta; a compra que abre a carta não paga.

## Turno 13 (registros 369–405)

O oponente ataca e destrói **Revival Jam** em batalha:

1. `0x72 1405`: Revival Jam declara o efeito (sem pagamento de PV aqui).
2. `0x72 950`: **Time Machine** ativa; `0xE6 1405`: Revival Jam volta ao campo.
3. `0x72 1429` ×2: as duas **Card of Safe Return** usam o efeito.
4. `0x0A 5 1`, `0x0A 8 2`, `0x0B 8 2`, compra, `0x0B 5 1`, compra: as duas formam uma
   corrente de 2 elos, resolvida do último para o primeiro, 1 carta cada.
5. `0x72 1141` ×2: **Appropriate** responde às duas compras; corrente de 2 elos,
   2 cartas cada (4 compras do oponente).

O mesmo padrão se repete nos turnos 14–16 (registros 461–583, 656–687).

## Comparação com o YugiRE

Cenário equivalente no App (`scratch/c06/replay13.txt`, captura `scratch/c06/r13`):
Revival Jam pergunta o pagamento (recusado), Time Machine devolve em defesa, cada Card
of Safe Return pergunta e compra 1, Appropriate compra 2 duas vezes.

- **Igual:** o resultado (lado 1 +2 cartas, lado 0 +4), a ordem das compras e a ordem
  Revival Jam → Time Machine → Card of Safe Return → Appropriate.
- **Corrigido no mesmo dia:** os gatilhos de cartas face-up que disparam juntos (ou
  enquanto uma corrente está aberta ou um efeito espera escolha) formam uma corrente
  quando ela termina; o jogador do turno liga primeiro. A pergunta opcional da Card of
  Safe Return é feita ao entrar na corrente; recusada, a carta não vira elo. Uma carta
  que ouviu dois eventos vira dois elos. Recaptura `scratch/c06/r13`/`r13v`: corrente de
  2 Card of Safe Return (as duas perguntas antes das compras, LIFO), depois corrente de 2
  Appropriate, com os marcadores CHAIN LINK.
- **Ainda diferente / não verificado:** os dois marcadores de Appropriate se sobrepõem
  na mesma carta; a ordem entre gatilhos dos dois jogadores num mesmo evento é hipótese
  (regra da época), não observada no replay.
