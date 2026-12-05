# A05.1 — Cenários a partir de YDR

O formato existente [YDR](../../RE/docs/29-replay-ydr.md) guarda três listas de resource IDs por lado e registros de quatro words. Não é por si só uma lista de decisões legais. Um replay de operações resolvidas é oráculo para A05, mas não prova a regra que o produziu.

`RE/scripts/export_joey_replay_scenario.py` reusa o leitor existente e gera **o mesmo roteiro textual do console A04**, com índice/offset/opcode nativo e fingerprint do arquivo, sem identificador do save. Não cria novo formato de cenário. Modo estrito: qualquer registro não suportado aborta o intervalo inteiro, antes de abrir o arquivo de saída; não sobrescreve arquivos. O estado anterior ao intervalo é fornecido em um roteiro de checkpoint; não afirmar que o checkpoint coincide com a memória nativa. Executar em duelo vazio com DAT. Exemplo:

```sh
python RE/scripts/export_joey_replay_scenario.py scratch/replays/duel.ydr --start 1060 --count 1 --checkpoint scratch/replays/before-1060.txt --output scratch/replays/1060-console.txt
dotnet run --project src/Joey.Lab -- duel-console --dat /path/data.dat scratch/replays/1060-console.txt
```

O exemplo 1060 refere-se à amostra Relinquished já documentada; o checkpoint é privado, não fornecido pelo YDR. Comandos draw e LP são a primeira fatia. Opcode 0x61: RE/docs/21-native-card-draw.md, 005B9F50/00578860/00571E30; somente (0,5,0) e (1,1,0). 0x43: 005784E0; 0x42: 005787F0, magnitude >0, args (magnitude,0,1), bit15 lado. SQLite privado quick_check OK; 00408470 confirma sinal por variante e flag final. Rejeitar variantes com bit12–14, p3=0, zero e quaisquer outros opcodes. Não inferir terminal nativo em deck-out simultâneo/curto. Para início, `--opening-order scratch/order.json --start 2 --count 2` valida prefixo 14/10 e dois draws de cinco; exige ordem **observada independentemente após shuffle**, arrays resource ID por lado {"0":[...],"1":[...]}, inventário exato com multiplicidade, listas 1/2 vazias. Não confundir ordem serializada com ordem embaralhada; seed/cabeçalho e fusão ainda precisam ser confirmados. Primeira amostra com Fusion Deck não é suportada no modo opening-order.

## Próximos passos

1. Obter YDR e captura correlacionada antes de uma operação de interesse (estado completo, posição das ocorrências, decks em ordem, LP, turno/fase, flags/links/decisões; não publicar bytes privados). Identificar serialização de seed e listas no carregador nativo. Ver RE/docs/evidence/joey-native-shuffle-matching-2026-11-08.md: reconstrução high-mode confirmada com seed e palavras de deck observadas, mas não prova que o cabeçalho YDR forneça essas entradas.
2. Expandir projeção CE/CF/8E/79 somente com decodificação por variante e identidade; distinguir movimento gravado de decisão de jogador. Não aplicar snapshot ou comandos resolvidos como prova de paridade das regras.
3. Validar o mesmo roteiro headless e no App, relacionando os registros nativos aos comandos C# e suas continuidades. A05 fica parcial até comparador e critérios em PLANS.

Testes Python sintéticos incluem flags, limites, duplicatas, privacidade, rejeição de opcode e saída atômica quanto à validação. CI pendente. Nenhum YDR privado versionado.

## A05.2 — Cabeçalho e shuffle (SQLite)

CI A05.1 45322168856 verde. SQLite quick_check ok, fingerprint db8fe7b7…b6de. 0044AD50 (carregador) lê 4 bytes assinatura, 8 ID, 0055D910 para DAT_005F3284 (offset 0C versão; versão do motor obtida por 0040F2E0), DAT_005F3288 (10, para >1000), DAT_005F328C (14), 0044B5E0 para DAT_005F3290 (18, 4 bytes). 0044C3E0 passa 3288/328C/3290 a 005BFEB0; este semeia 005C3BF5 e deriva bit3 de 00A54E5C do seletor 328C&1. 005B9E50 inicializa ambos decks via 00569380 e chama 00568D80 primeiro bit3, depois complemento. 00449EF0 desserializa grupo 0 em base, grupo 1 em +BE, grupo 2 em +A0; 00569380 carrega grupos 0 e 1 (A54F1E = base+BE; contagem A54F40 = base+E0) nas duas listas runtime; o nome da segunda/terceira lista permanece neutro no relatório até validar com DAT e estado nativo. A amostra contém seis na terceira lista, portanto o exportador de abertura ainda rejeita esse caso. 0044AD50 escreve as duas listas de decks em source index (3288!=0)/(3288!=1); 00569380 escolhe source index side==~3288&1, portanto ordem serializada coincide com lados do duelo para 3288=0 ou 1. 00568D80 high-mode >1000 usa 005BDDB0 (=rand*n/32767); RNG único entre lados. 005C40B7 gera seed baseado no relógio, mas campo é seed e não mero timestamp. Modo conservador apenas 1300 e seletores 0/1; erro no limite rand==32767. Reporta ordem de IDs (não words de ocorrência). Não requer DAT para relatório. Exemplo: python RE/scripts/reconstruct_joey_replay_opening.py scratch/replays/duel.ydr. --native-opening --start 2 --count 2 gera roteiro sem checkpoint independente apenas se as listas extras vazias; ordem candidata, não paridade runtime. Na amostra publicada (seed 1793458172, primeiro lado 1), primeiros seis: lado 0 [1142,1062,1071,1425,1351,1346]; lado 1 [730,1114,347,1068,730,1114]. CF #9 mão 3=1068 e CE #12 mão 4=1114 após retirada coincidem com o CSV. 004059C0/00405CB0 leem byte baixo do segundo argumento como posição de mão. O teste de prefixo é diagnóstico e para antes da segunda troca de turno/registro desconhecido; não prova todo estado. CI novo pendente.

## A05.3 — CE/CF: movimentação de mão para campo

CI A05.2 45322846862 aprovado. SQLite 004059C0 (CE) e 00405CB0 (CF) leem lado word0 bit15; word1 resource ID convertido por 00402460; word2 low byte índice da mão e high byte região/slot de destino; word3 flags. 00570790 região 0xB chama 0056CFC0 (zera índice) e 0056D190 (compacta mão preservando ordem). CE chama 00568610: byte alto de word3 &1 -> bit0 de registro+6 (defesa), byte baixo &1 -> bit1 (face aberta). Ver RE/docs/26-normal-summon-tributes.md e RE/docs/22-battle-core.md; 005ABD00 produz flags 0x0001 summon, 0x0100 set. CF chama 005686E0: low byte &1 -> bit1 face aberta; slots 5..9 convertidos para S/T 0..4, categoria Field Spell força região 10 e slot 0, high byte controla etapas visuais/flags adicionais; não assumir que todo CF é ativação. 005796C0 produtor CF. Não confundir resource ID, posição e identidade física. CE face-down ataque, flags extras e CF face-up/field/especiais não são projetados. O parser decodifica a face e slot dos casos conhecidos, mas exporta somente CE attack/defense/set e CF Set comum, como move-id ID SIDE hand INDEX monster|spell SLOT POSE. A04 #72 a45b274 verifica ID na origem antes da admissão e revalida ocorrência ao executar. Isso não repete summon/ativação, custos ou efeitos, nem reconstitui todos os flags do estado. Não skipar 0D, fases ou outros registros desconhecidos para fingir continuidade. O teste diagnóstico de abertura pode olhar CF face-up sem projetá-lo; não afirma ausência de efeitos. Amostra redigida: #9 CF 1068 mão 3 lado 1 -> S/T 0 set, #12 CE 1114 mão 4 lado 1 -> monstro 0 set, #35 CE 1351 mão 3 lado 0 -> monstro 0 attack. #21 CF 1071 face-up, não exportado. Testes histórico/sintético verificam flags, slots e rejeição de intervalos mistos. Sem runtime DAT; CI pendente. Próximos: 0D/50–55/01–03 e estado de turno (A07), 79/8E via identidade, CF face-up sem resolver efeitos duas vezes. Não inferir o estado intermediário de Relinquished a partir da abertura apenas.

## A05.4 — Identidade nativa e movimentos 8E/79

CI A05.3 45323104997 aprovado; A04 move-id corrigido (8d7984b), CI 45323159840 aprovado. SQLite privado quick_check ok. 00569380 atribui ordinal crescente a partir de 1 ANTES de 00568D80, no word bits24–30, owner bit12. 005687D0 procura (ordinal*2+owner) em campos 0..10, GY 14, banished 15, deck 13, lista 12, mão 11 e cópias temporárias; retorno low byte lado atual, byte seguinte região, high word índice. Não igualar chave a ID de recurso/índice DAT/ID do Core. Reconstructor preserva chaves junto ao shuffle dos IDs; main-deck keys, não geração de tokens/extra.

8E → 00408EE0: word1 bit0 lado atual, bits1–7 região, byte alto chave; word2 bit0 lado destino, bits1–7 região destino, byte alto argumento de posição; word3 flags. Resolve chave e verifica lado/região antes de mover. 00575AF0 produz mão→GY (word2 0x11c|owner), 00575A80 mão→banishment. 00570790 remove e compacta; 005708D0 despacha inserção: 0056CEF0 mão append; 0056C590 GY append do owner; 0056C640 banished append owner e metadado; deck 00568C00 topo/00568CA0 fundo (não projetado). 79 → 00404B40: word0 bit15 lado atual, word1 high byte região, low byte índice; 005700F0 usa região+índice para campo e índices de lista para 11..15; word2 ==0x10 banishment, senão GY no consumidor, mas exporta só 1/0x10. Word3 bit0 modifica flags, bit3 limpa flag adicional; não inferir motivo de descarte/destruição por inteiro. Destino owner extraído do word da ocorrência. 00576B30 confirma produção 79 e outras variantes 83/8F/95; 79 não é genericamente Destroy. Tokens 0x780..783 não entram nas listas. Flags/temporários, side transfer, deck destination, vínculos e lista 12 não cobertos.

`--movement-context contexto.json --checkpoint setup.txt` habilita projeção de 8E list→hand/grave/banished e 79 campo (região 0) ou mão (11)→grave/banished; flags conservadoras 8E 0/1, 79 2/3; somente mesmo owner/controlador. O JSON contém record_index igual ao --start, sides com chaves "0" e "1", cada uma com hand/deck/grave/banished (arrays de chaves), monster/spell (5 slots null ou chave), field (1). Todas as chaves são ordinais main-deck conhecidos do YDR e únicas; arrays de zonas devem representar estado observado anterior ao intervalo e corresponder ao setup.txt. Ledger acompanha draws, CE/CF e remoções dentro do intervalo; rejeita fonte ausente, ID divergente, slot ocupado, owner diferente ou variante desconhecida. Emite move-id (setup, sem efeitos); não restaura flags/custos/links nem prova equivalência do checkpoint. Guard do Core valida ID e ocorrência capturada; não mapeia diretamente chave nativa para ID C# (duplicatas requerem fidelidade da posição do checkpoint). Não introduz segundo executor de regras. Sem contexto, 8E/79 continuam rejeitados.

Amostra histórica: lado 1 primeiras seis chaves [37,23,67,65,39,21] e IDs [730,1114,347,1068,730,1114]. #27 8E chave39 (ordinal19 owner1, ID730), #28 chave23 (ordinal11 owner1, ID1114); hipótese de mão após #9/#12 é [37,23,67,39], as duas remoções por chave são coerentes com compactação. Não afirma checkpoint completo observado, nem pula registros #13..26 na projeção real. Testes fixture redigida e sintéticos verificam duas remoções, draw→CE→79→8E, chaves duplicadas/owner/flags e banishment. CI pendente. Próximo passo: correlacionar snapshot de execução nativa com chaves e posição, desenvolver comparador A05, e resolver fases/turnos A07. Sem YDR privado versionado.

## A05.5 — Comparador de operações executadas

CI A05.4 45323582994 verde. ActionTraceProjection lê somente Executed, conserva sequence/origin/outcome e registra não-aplicados/unmapped sem fabricar bytes. 61 ordinário (uma compra, detalhe vazio; deckout não mapeado), 42/43 magnitude solicitada dentro de uint16, não delta saturado. Não inventar correspondência para summon/ataque, orquestração, efeitos ainda não mapeados ou setup. ActionTraceExport gera JSON schema yugire-action-projection-v1, complete apenas quando fila não busy/fault; sem frames. Piloto independente de A04: `dotnet run --project src/Joey.Lab -- action-trace-pilot > scratch/action-trace.json` (fixture sintética, ativa Upstart e Sparks legalmente, invoca monstro; não injeta o log esperado como entrada). Exportador reaproveitável por A04 após integração. Não confundir com capture native produtor.

`python RE/scripts/compare_joey_action_trace.py replay.ydr scratch/action-trace.json --native-start N --native-count K --cs-start M --cs-count L` recebe janelas explícitas por índice zero-based (YDR record index ou ordinal de comandos do JSONL; C# ordinal das linhas Executed), preserva referências a record/seq. JSONL lê args 32-bit, preserva high words, rejeita gaps de seq/overwrites explícitos; não assume que captura de produtor prove execução. 61(0,5,0) normaliza em 5 unidades 61(1,1,0); 42/43 passam intactos. Ordenação compara por posição das unidades suportadas, não alinhamento heurístico. Gaps mantidos em nativeUnmapped/csharpUnmapped. Exit 0 projected_match (somente projeção da janela, sem gaps e complete C#), 1 mismatch, 2 inválido, 3 inconclusive (gaps, vazio comparável ou C# incompleto). Divergência na projeção pode coexistir com gaps; não localizar causa sem contexto. Nenhuma validação de equivalência do estado inicial ou de regras implícita. Testes C# produtor real, gate, deckout, valores fora de faixa; Python lote cinco, divergência, high words, captura histórica e gaps. CI pendente; próximo: trace arbitrário A04, snapshot pré-mutação de CE/CF sem repetir A03, mapeamento de combate e comparações reais.

## A05.6 — CE/CF produzidos pelo Core

CI A05.5 45324381241 aprovado. PlacementObservation é um fato de domínio no CommandResult (não relógio, evento de apresentação ou novo executor); PlaceMonster captura a carta resolvida e o índice físico antes de CommitNormalPlacement, inclusive quantidade de tributos, e SetSpellTrap captura origem/slot/face. Trace conserva ocorrência C# e metadado após mutação; sem consulta retrospectiva à mão. Projeção CE 0x0001/0x0100 somente summon/set normal sem tributo, CF 0x0000 Set S/T 5..9, não campo/face-up/tributo. Valida coerência com comando, source Hand e limites antes de mapear; comparador Python valida metadado e argumentos, preserva gaps. Testes dos dois lados, duplicatas, slot/índice não zero, Set, gate e ausência de metadata. Sem mapear setup como jogada, sem claim de paridade do estado. CI pendente. Próxima integração: expor ActionTraceExport no runner A04, coordenar dependências antes de merge; combate ainda pendente.

## A05.7 — ataque direto restrito

CI A05.6 45324763088 aprovado. SQLite cumulativo quick_check ok (mesmo EXE SHA256): 005A1580 stage4 emite 0x34 | side<<15, attacker slot,1,0 quando DAT_00A57840 bit2 direto; 005B8210 ramo bit2 grava ATK no dano do oponente e limita 65535; 00578540 emite 43 com magnitude,0,1. Não mapear 35 como declaração (também aparece em cancelamento). 30/31 preparam comparação/apresentação, 3C move cópias temporárias, 7C destina ao GY; ver RE/docs/22-battle-core.md. Declaração e dano são comandos distintos; gate impede dano antes da conclusão da declaração. TryQueueDirectAttack opt-in aceita Battle Phase legal, uma ocorrência face-up em ataque ainda não usada, nenhuma outra carta no campo, nenhum efeito de dano conhecido (BattleDamageEffectRules); revalida no executor, consome ataque, usa AttackValue limitado e enfileira Damage se positivo. Não substitui Attack legado, não implementa respostas, 0C/35/30/31/56/0D nem combate com alvo, não afirma cobertura de todas as cartas. `dotnet run --project src/Joey.Lab -- action-trace-battle-pilot` gera trace de draw/summon/direct/damage a partir de fixture sintética lado1 turno2, BeginBattle legado (A07 pendente). Trace DirectAttackObservation e 34; comparador preserva lacunas. Amostra Relinquished #956..961: 8034 slot0, 0043 dano1400; projeção igual à fixture de teste Python, quatro gaps => inconclusive, não paridade. Testes gate, fase, efeito, stale, zero e lethal; CI pendente. Reconciliado com main 8c64c6d preservando CARDS recrutamento/revival. #86 ainda precisa rebase/CI, não mergear. Próximo: integrar trace e ataque no console gráfico sem reimplementar fases, validar runtime; mapear combate com alvo e etapas 3C/7C.

## A05.8 — combate com alvo e registros temporários

CI A05.7 45325522858 aprovado. SQLite cumulativo v2 quick_check ok: 005A1580 emite 33 (slot atacante, slot alvo, lado alvo+1); 00405020 copia 0x90 bytes do campo para registro por papel e limpa campo; 005A2740 evidência em RE/docs/evidence/battle-comparison-caller.txt confirma 3C (slot, papel 0/1,0). 00577CF0/00405190 e 005A31A0 (evidência anterior) confirmam 7C (slot, destino 0 GY/1 banish, flag) e envio da cópia. 005A2740/005A31A0 ausentes na tabela decompilations v2; usamos exports históricos citados, não alegamos nova decompilação. 7C defensor (slot,0,1) observado #49–50 do Relinquished; atacante final fica unmapped por falta de confirmação dinâmica. 30/31 e 0C/35/56 continuam gaps.

TryQueueTargetedAttack piloto explícito IDs 24 e 1351 (sem callback rows no SQLite, não classificador geral de monstros normais); dois monstros face-up, sem outras cartas em campo/equipamento. Revalida ocorrência e fase, usa matriz comum (empate zero preserva ambos), reserva até dois registros por papel, enfileira SnapshotBattleRemovalCommand, DamageCommand positivo, FinishBattleRemovalCommand. Nenhuma fila auxiliar; os registros armazenam a mesma referência de Card, invisível nas zonas comuns durante o intervalo. Gate impede dano antes de concluir retirada; GY só recebe na etapa final. Evento MonsterDestroyed na retirada, não duplicado na chegada. Lethal cleanup é política sandbox, não conclusão de paridade. Sem FLIP, resposta, recrutamento, banimento, troca de controle, efeitos/links; legado não alterado. Testes matriz ambos lados, identidade, fase/gate, lethal, fixture #49/50 (projeção isolada, não execução do efeito real). CI pendente. Próximo: validar os 3C/7C dinâmicos e ligar ataque ao console/App; A07 e efeitos continuam pendentes.

## A05.9 — Trace de roteiros do console

A consulta `trace` do console de laboratório, disponível no App e no Lab, imprime um snapshot JSON da fila em stdout. O schema `yugire-action-projection-v1` inclui as operações executadas em ordem, com resultado, origem e dados observados quando disponíveis. Na consulta, `complete` indica que a fila está livre e saudável. Os dados de projeção são os mesmos dos pilotos anteriores.

O exemplo headless usa um arquivo de texto com `draw 1 0`, `summon 0 3` e `damage 200 1`, cada comando em uma linha.

```sh
dotnet run --project src/Joey.Lab -- duel-console --fixture scratch/trace-script.txt --trace-output=scratch/console-trace.json
```

O Lab grava um arquivo novo e conserva o prefixo executado com `complete: false` se o roteiro falhar. Com `--dat PATH` a exportação usa o mesmo schema e o catálogo indicado. Os testes C# cobrem a consulta durante o gate de apresentação, a igualdade após o gate, a origem de colocação, o prefixo após falha e a proteção de arquivos existentes. A integração do cue de combate e a comparação dinâmica permanecem pendentes.

## A05.10 — Integridade da entrada JSONL

O comparador exige sequência contínua a partir de 1, incluindo marcadores e sondas que ficam fora da janela de comandos. Capturas `live_duels` precisam de `capture_summary` final, com `complete: true`, `overwritten: 0` e `eventsWritten` igual ao total de eventos lidos. Snapshots históricos do buffer registram `seen`, `retained` e `overwritten` no cabeçalho e passam pela mesma conferência de contagem. Uma perda ou contagem incompatível encerra a leitura com código 2 antes da comparação. O relatório de uma entrada íntegra continua sendo uma comparação de projeções.

O comando de console `attack SLOT direct|TARGET_SLOT` admite os dois pilotos de
combate em Battle Phase. `action-trace-battle-pilot` exercita compra, invocação
e ataque direto com o mesmo produtor, a partir de uma fixture sem DAT.
`battle begin` e `battle end` enfileiram a transição de fase do sandbox.
Cada comando revalida o lado e o turno e aparece como `unmapped` no trace.
O ciclo completo e a associação de fases a registros nativos seguem em A07.

O trace C# v1 é exportado desde o primeiro comando executado. O comparador
rejeita lacunas de sequência em qualquer parte do documento, antes de
selecionar a janela. As exportações atuais incluem `rowCount` para detectar
um sufixo removido. Exportações v1 anteriores continuam legíveis, com a
limitação de que o sufixo ausente não pode ser identificado pela contagem.

## Aceitação do trace comparável

O CI executa o Lab e chama o comparador sobre os registros 281–301 do CSV
já versionado da amostra Relinquished. O Lab usa uma fixture sintética
com os parâmetros necessários para projetar compra, invocação, ataque
direto e dano. A comparação concorda nos registros 281, 290, 296 e 301.
O relatório informa 17 registros nativos e quatro comandos C# sem
mapeamento e retorna `inconclusive` (exit 3). A fixture padrão, com
entradas diferentes, retorna `mismatch` (exit 1) e quatro diferenças.

O CSV é aceito como fonte arquivada, com índices contíguos desde zero e
quatro palavras de 16 bits por registro. A fixture reproduz as operações
projetáveis da janela. O estado completo do turno, a execução pareada e
a apresentação do combate aguardam A09.

```bash
dotnet build YugiRE.sln
python3 RE/scripts/tests/check_action_trace_archive.py src/Joey.Lab/bin/Debug/net10.0/Joey.Lab.dll
```

## A06 — primeiro estágio de revelação durante o Damage Step

O piloto A05 (IDs 24 e 1351) também admite defensor em defesa oculta, com
as mesmas restrições de campo isolado e sem callbacks conhecidos.
A declaração ainda projeta 33; seu gate precede qualquer revelação.
`RevealBattleDefenderCommand` revela a ocorrência e conserva a posição de
defesa e o histórico de FLIP. Não é Flip Summon, não dispara evento de
invocação ou mudança manual de posição. `ResolveRevealedBattleCommand`
calcula o resultado após o gate de revelação, planeja os mesmos
snapshots/dano/chegada ao GY do piloto face-up. A reserva revalida turno,
ocorrências, slots, poses e ausência de outras cartas; substituição
indevida interrompe a fila sem atingir a nova carta.

Os dois novos comandos ficam explicitamente `unmapped` no trace. O
SQLite cumulativo v2 (SHA-256 80daa5c6563f4be5da0ed742517514a4eaada7ec7b70440bdc29f00ccea04da4,
quick_check ok) não tem linhas de callback para os dois IDs, o que
justifica conservar o piloto limitado, não inferir classificação geral.
A ordem de revelação/cálculo segue o fluxo legado C# como hipótese a
validar em captura nativa equivalente. Não há novo cue gráfico; o
renderer lê o estado revelado, e o gate é testado sinteticamente.
O contrato A09 de combate face-up e suas capturas permanece independente.

Próximo estágio previsto nesta primeira fatia: um FLIP real sem seleção de campo (Skelengel, entregue na seção seguinte).
A ordem do legado para um defensor oculto é revelar → calcular e aplicar
dano → FLIP/decisões → remover combatentes marcados ainda presentes.
Não reutilizar FinishManualPosition, que emite janelas de Flip Summon.
O futuro resolvedor de batalha deverá preservar a reserva de destruição
durante decisões; Penguin Soldier não pode devolver ocorrências marcadas.
Precisamos tratar finalização após vitória (inclusive Exodia por compra)
e separar dano de remoção antes de expandir para FLIPs com alvo e
recrutadores. Não chamar FinishDeferredBattle dentro de um executor
enfileirado: ele remove diretamente pelo fluxo legado.

## A06 — Skelengel P118 durante o Damage Step

Ampliação restrita: defensor Skelengel (resource 539), em defesa oculta,
atacante dos IDs 24/1351 e nenhum outro cartão em campo. O SQLite
cumulativo v2 confirma identidade 539/internal 440/class 17, perfil P118,
primary 005887C0 e target_preparation 00593CA0. Os dois endereços não
constam no índice de funções/decompilações desse snapshot; as linhas de
callback não demonstram a ordem dinâmica. A política de compra opcional
e a cronologia seguem o sandbox legado; sem novos opcodes presumidos.

Depois de revelar o defensor sem Flip Summon, ResolveRevealedBattleCommand
calcula ATK x DEF e reserva a eventual destruição sem retirar a carta.
Se DEF > ATK, DamageCommand conclui seu gate antes do novo
OpenBattleFlipDrawCommand. Ele reaproveita PendingEffectDecision e
RecordFlipDrawDecisionCommand existentes, com dono do defensor.
Não abre decisão se o deck está vazio ou o dano encerrou o duelo.
A continuação agenda FinishBattleFlipCommand só após a decisão e eventual
DrawCommand concluírem seus gates; finaliza a reserva e agenda os
snapshots e a chegada ao GY. Se a compra completar Exodia, apenas a
remoção reservada de Skelengel pode prosseguir após a vitória.
O status IsMarkedForBattleDestruction permanece verdadeiro durante
a escolha e a compra quando ATK > DEF; operação de FLIP não conta como
Flip Summon. Não chama FinishDeferredBattle nem TriggerFlip legado.

Testes: ATK menor/igual/maior que DEF, ambos lados, aceitação/recusa,
deck vazio, dano letal, Exodia e identidade de compra/defensor, decisão
duplicada/ID inválido, bloqueio de inputs e trace idêntico com gate imediato
ou atrasado. CI 45515196933 (49.931 checks C#; Python/Node verdes).
Sem generalizar para outros FLIPs, cartas extras, armadilhas ou efeitos
de chegada ao cemitério. OpenBattleFlipDrawCommand e FinishBattleFlipCommand
permanecem unmapped. Não introduz tempo nem novo cue gráfico. A aceitação
do Damage Step nativo ainda depende de uma captura equivalente.

## A06 — Penguin Soldier P087 durante o Damage Step

A extensão admite Penguin Soldier (601/internal 839/class 14) em defesa
oculta contra atacante 24/1351, ainda com campo isolado. A base cumulativa
v2 (SHA-256 80daa5c6563f4be5da0ed742517514a4eaada7ec7b70440bdc29f00ccea04da4,
quick_check ok) registra perfil P087/row 105, candidate 0057A930,
primary 005861F0 e target_preparation 00594200. Nenhuma das três VAs
consta em functions, decompilations ou visual_evidence_functions.
Isso identifica a família, não comprova a sequência nativa.

OpenBattleFlipTargetsCommand abre o PendingFlipTarget existente após
cálculo e gate de dano. O scheduler fica ocioso, mas o duelo/trace/roteiro
permanecem bloqueados pela escolha. Só TryQueueMonsterFlipAnswer admite
a resposta para a reserva ativa, inclusive fora da Main Phase;
ResolveFlipTarget/FinishFlipTargets legados recusam esse pedido.
A marca de destruição exclui Penguin se ATK > DEF. Se sobreviver,
ele pode voltar à mão. Zero, um ou dois alvos distintos usam o mesmo
ReturnToHandCommand e FinishFieldRemovalCommand do FLIP manual.
A continuação FinishBattleFlipCommand só executa depois dos respectivos
gates, verificando que as ocorrências selecionadas estão na mão e que
os demais combatentes permanecem nos slots originais. A remoção marcada
segue após o efeito; não se chama FinishDeferredBattle legado.

Dano letal antes da seleção encerra o piloto sem abrir prompt (política
terminal escolhida para não bloquear um duelo encerrado; não é claim
de paridade com o legado ou o binário). Novos comandos unmapped.
Não suporta outros monstros no campo, equipamento, resposta de armadilha,
Man-Eater Bug ou alvos que retornem à Fusion Deck. Sem alteração de UI
normal ou regra de CARDS. Testes usam o console e comparam ATK >, =, <
DEF, zero/um/dois retornos, dono e identidade, recusa de alvo marcado,
tentativa de resposta legada e gate imediato/atrasado.

## A06 — Man-Eater Bug P072 durante o Damage Step

O SQLite cumulativo v2 (quick_check ok) confirma resource 500, internal
753, class 10, perfil P072/row 91. Candidate 0057A930 está ausente dos
índices de funções; primary 00585C80 possui decompilação em
`decompilations` e target_preparation 005944D0 em
`visual_evidence_functions`. O primary testa máscara 0x04 do byte em +4, chama 00583470 para
resolver e revalidar a identidade codificada do alvo (slot, lado e bits
de ocorrência), testa os 12 bits baixos do registro de campo e encaminha
a 00577880 (com ramo especial para 0x3ff/0x4bb). Esse helper forma uma
máscara de alvo por lado/slot e chama 00576940 → 00576960 com 0xE,2.
A preparação bifurca por flags de 00A54E5C para 00593440 ou 005B3FA0
com resource 500. Isso sustenta o vínculo de alvo/resolução; não
demonstra a cronologia dinâmica do Damage Step ou a causa da remoção.

A extensão compartilha OpenBattleFlipTargetsCommand com Penguin, mas
exige exatamente um alvo (DestroyMonster). O defensor marcado continua
elegível para destruição por efeito, ao contrário de retorno à mão.
A reserva registra o destino esperado de cada combatente selecionado
(Hand ou Graveyard). O finalizador verifica ocorrência exata no destino
e slot vazio; se Man-Eater destruiu a si mesmo e estava marcado, cancela
somente a remoção por batalha dessa ocorrência já enviada ao GY. Se
destruiu o atacante, o defensor marcado ainda segue pelos comandos
SnapshotBattleRemoval e FinishBattleRemoval. Não duplica evento nem
usa FinishDeferredBattle. O DestroyCommand chama RemoveMonster sem
destroyedByBattle; não generalizar para recrutadores ainda não admitidos.

Testes espelhados, ATK maior/igual/menor que DEF, self/atacante, escolha
obrigatória, identidade, gates, ordem e contagem de comandos/eventos.
Compara legado não terminal; mantém política de não abrir prompt após
dano letal. Campo isolado, sem outros monstros/armadilhas/equipamentos.
Sem novo opcode, alteração do renderer ou confirmação dinâmica nativa.

## A06 — Recrutadores elementais P164 no combate enfileirado

SQLite cumulativo v2 (SHA-256 80daa5c6563f4be5da0ed742517514a4eaada7ec7b70440bdc29f00ccea04da4,
quick_check ok): Mystic Tomato 1123/row262, Giant Rat 1108/251,
Shining Angel 1117/258, UFO Turtle 1110/253, Mother Grizzly 1119/259,
Flying Kamakiri #1 1120/260 compartilham availability 00581770 e
primary 0058AC10. A implementação inicial usou CardSelectionRules e o
fluxo legado C# para filtro, posição e causalidade. O roteiro 31
recuperou esses dois corpos e cinco callbacks dos FLIPs anteriores.

O piloto isolado admite os seis como atacante/defensor, inclusive
defesa oculta. A chegada FinishBattleRemovalCommand registra o gatilho
P164 apenas após a ocorrência entrar no GY e se o duelo não terminou.
OpenBattleRecruitmentCommand, em continuação após o último gate de
chegada, reutiliza BeginNextQueuedDeckSearch para publicar o pedido.
Empates com dois recrutadores esperam ambas as chegadas e processam
atacante antes de defensor, como o legado C#; não é ordem nativa provada.
A resposta pelo console reutiliza o produtor Deck → Field já existente,
com uma invocação em ataque face-up, seguida de um shuffle só se houve
movimento. O pedido seguinte só abre após conclusão da transferência.
Recusa não move/embaralha. Guardas bloqueiam o accept/skip legado
para pedidos produzidos por esse caminho; pedidos de batalha legada
continuam compatíveis. Man-Eater Bug destruindo o atacante recrutador
por efeito não ativa P164. Sem outras cartas em campo, recrutadores
P168 ou efeitos de LP adicionais.

A01/A05 projeções existentes não são estendidas por inferência: a
chegada final de P164 e o novo opener permanecem unmapped (variante
7C ordinária não comprova callback). CI inicial 45523672687:
51.135 checks C#, Python/Node verdes. Matriz de 48 combinações
(seis IDs, dois donos, dois papéis, aceitar/recusar), dois empates
espelhados, pose oculta, ausência de elegíveis, lethal, causalidade
por efeito. A integração #132 passou no CI 45523940840 e em 51.183
checagens C# locais.

### Roteiro 31 — callback P164 e shuffle no trace

A coleta estática usou o EXE com SHA-256
`db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de`.
O relatório `retry-004-0058AC10.txt` foi extraído do ZIP privado
`ghidra-actions-battle-callbacks.zip` (SHA-256
`abe6876a5e42e42dd55585ce7c847ae220538436fea1e1e8f7f38a1d00dc291e`).

- `00581770–00581789` extrai o lado de `callback[+2]&1` e testa
  `00570B40(lado)`. `0058AC10–0058AC3A` testa `callback[+4]&4`
  e despacha a partir de `00A55C8A` nos estados `7B..80`.
- `0058AD5A–0058AD83` chama `0040CAB0` com região `0D`, passa seu
  retorno e o lado a `005ADA20` e retorna a continuação `7B`.
  `0058AD54` retorna `7C` como estado do callback. A instrução
  é um retorno local, separado do opcode `7C` no trace da fila.
- `0058AD84–0058ADA2` emite `005B9170((lado<<15)|60h,0,0,0)`.
  O produtor substitui os dois primeiros operandos pelas metades
  do resultado de `_rand()` (`005B9231–005B923B`). O byte `38h`
  em `005B9B4B` seleciona o stub `005B95F5`, que salta para
  `00408B90`. O handler reconstrói a seed, chama `005C3BF5(seed)`
  e chama `00568D80(lado,3)` no caminho de embaralhamento.

O shuffle C# usa `effectRandom` e mantém a transferência e o shuffle
visíveis como comandos da fila. O comparador deixa `ShuffleDeckCommand`
como `unmapped` porque a seed gravada no replay nativo tem origem própria.
O assembly abre a investigação da ordem entre seleção, invocação e shuffle.
A ordem entre dois donos e a projeção do envio final de P164 ainda exigem
um trace nativo da situação correspondente.

## A09.1 — gate da declaração de combate

A declaração direta e com alvo tem descritor lógico somente leitura antes da mutação, com slot físico de origem e destino (-1 direto), resolvendo as ocorrências existentes. O App reaproveita BeginAttackCue/NativeAttackFrame e o relógio existentes; o console não tem mira manual, então usa alreadyAimed=false. Gate da declaração aguarda o cue antes de SnapshotBattleRemoval/Damage. Nenhum parâmetro de sprite, duração ou layout foi alterado. A animação só começa se a declaração foi Applied. Regressão no --check-console-startup: ataques diretos/com alvo no lado 1, Classic/Instant, LP/defensor intactos durante cue, repetição do gate não reinicia cue, destino lógico e trace idênticos, estado final correto. CI pendente; sem DAT/display, não é validação visual nem captura nativa equivalente. Combatentes limitados ao piloto A05; demais regras de combate e VISUALS continuam independentes.

## A09.2 — ambos os lados e smoke DAT

CI A09.1 45400089826 e primeira regressão espelhada A09.2 45402454877 aprovados.
O teste real do gate App agora cobre os dois lados (turno 2 para o lado 1,
avanço legal ao turno 3 para o lado 0), ataque direto/com alvo, Classic/Instant,
destino lógico espelhado, nenhuma alteração de LP/defensor durante o cue e
mesmo trace final. Não altera parâmetros de LookAndFeel.

O roteiro privado executável `RE/scripts/regression/actions-a09-combat-smoke.py`
roda o mesmo checkpoint de laboratório no Lab, App Classic e App Instant.
A fixture usa o ID 1351 já observado em CE na amostra arquivada, com hipótese
explícita de monstro jogável de ATK positivo no DAT local: falha cedo se a
hipótese não vale; não modifica o catálogo nem contorna a legalidade.
O ataque direto é do lado 1; depois da troca de turno, duas ocorrências
iguais face-up em ataque combatem no lado 0, com duas remoções e sem dano
adicional. Os decks mantêm uma carta cada. Spawn é setup, não summon.
O verificador exige completion, comandos Applied sem lacunas, as duas
declarações, dano direto, duas remoções em cada etapa, fila final vazia,
ausência de waits e ordem Started/Completed serial. Compara todas as linhas
de trace/state entre os três perfis. A duração medida é wall-clock do App,
não update nativo nem teste de pixels.

```powershell
python RE/scripts/regression/actions-a09-combat-smoke.py --dat ../passion/data.dat
```

Fechar cada janela somente após Script completed. Logs ficam em
`scratch/actions-combat/smoke-*/`; a opção `--logs DIR` repete a comparação
sem abrir o App. Enviar a pasta de logs e relatar se o cue precede
dano/destruição. Smoke com DAT ainda não executado; captura de estado e
comandos equivalentes no joey_pc.exe continua uma obrigação independente.
Nenhuma elevação da badge ou alegação de paridade nativa.
