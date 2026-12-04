# ACTIONS — detalhes dos itens

Histórico e contratos movidos de PLANS.md na revisão de 24/11/2026 (base `42f7813`). [Plano vivo e status atuais](../../PLANS.md). Registrar novos relatos (PR, CI, evidência, limitações) no bloco do item; não duplicar relatos no plano. Os relatos anteriores são históricos, não certificam o estado atual de uma branch.

> **Política vigente (26/11/2026):** A08 imediatamente; C12 elimina toda execução legada (flags, fallback, resolvedores). A05/A09 evoluem para equivalência de duelos com mesmas decisões e estado/RNG inicial. Comparar argumentos e estado além da ordem; gaps são inconclusivos. Critérios históricos de C12/A08 abaixo não bloqueiam a nova política.

Primeira fatia A08/C12 (26/11): definições fixas de LP/compra extraídas em Joey.Cards, adaptadores no Core. App gráfico e Alpha headless sempre criam a fila tipada; opção --legacy-actions rejeitada. Fallbacks por operação e chamadas diretas ainda existem, portanto C12 permanece aberto. CI necessário. Decisão adicional: perda temporária de cobertura é aceitável; retirar fallback sem exigir migração de cada carta. Ataques em duelo com fila agora rejeitam configuração não suportada, sem execução direta. O modo sem fila da CPU ainda precisa ser retirado.

## Contexto: espinha dorsal da fila

### Por que importa

No Joey original, **os comandos examinados de mudanças visíveis do duelo passam por uma fila**, com um comando ativo por vez e gates de apresentação. Generalizar esse modelo para as mudanças observáveis é a proposta do C#; a cobertura de todos os caminhos nativos ainda não foi demonstrada. É isso que garante que comprar uma carta, mandar mão → cemitério ou destruir três monstros aconteçam de forma visível e sequencial, na ordem certa e com a cadência do original.

O estado atual do C# **não segue esse modelo**:

- `DemoDuel` (`Demo.cs`, mais de 2.000 linhas) resolve as regras diretamente e bloqueia ações com vários campos de estado pendente (`ActionsBlocked` combina nove condições: sete campos `Pending*`, `GameOver` e um flag de remoção adiada). Existe uma fila apenas para decisões de efeito (`queuedEffectDecisions`), não para ações.
- A apresentação vive em outra fila independente (`PresentationSequence` no `Joey.LookAndFeel`), que "o Core nunca espera".
- Consequência: a ordem e a granularidade das ações podem divergir do original, e cada carta nova implementada fora da fila aumenta a **dívida de migração** (ver `C12`).

### O que a evidência já mostra

Fonte: [`docs/research/native-action-scheduler.md`](../../docs/research/native-action-scheduler.md) (análise estática; `joey_pc.exe`, base `00400000`). Itens marcados como *hipótese* **não** estão confirmados.

- **A engine de regras roda antes de Update/Draw dos objetos visuais** em cada frame da cena (`0044DD00` → `005C0000` → `005BC700`; Update `0045D040`, Draw `0045D170`). A cena continua atualizando e desenhando enquanto os gates impedem o avanço das regras.
- **Dois gates:** um de apresentação **antes** da fila (`005BC740` → `005BDC40` → `0040CF20`) e outro **dentro** de cada comando ativo (bit `0x4000` do estado do handler, mantido até os objetos visuais ficarem livres — consulta `vtable[+4]` dos objetos da cena, p.ex. `004188B0` enquanto a carta se move).
- **Fila:** buffer de 256 registros de 8 bytes (`00A550A8`). Cada registro: opcode nos 12 bits baixos, lado no bit 15 e três argumentos de 16 bits. Produtor `005B9170`; consumidor `005B9CA0` retira da frente; handler pelas tabelas `005B9AEC`/`005B9838`.
- **No máximo um comando novo por chamada do consumidor**, que roda no máximo uma vez por `005BC700`. Alguns comandos exigem vários ticks.
- **Produção por continuação**, sem recursão: resolução de efeito (`005BC620` → `005BBE40` → `005BB720`) e janelas de decisão (`005BC9B0`) deixam trabalho na fila para outra passagem. Vários registros podem sair de uma mesma jogada.
- **Opcodes já observados:** `CE` invocação normal, `CF` magia colocada, `72`/`1E` brilho de ativação, `43` dano/LP, `57` tributo, `8E` descarte como custo, `B1` (ver o documento para argumentos).
- **Em aberto:** a chamada indireta superior que liga o laço da aplicação (`00410B50`) à instância da cena; o índice da fase exibida ligado às tabelas de turno (`005EFB78/005EFB94`); o momento exato da mutação de estado dentro de cada subestado de comando.

### Invariantes que o C# deve preservar (contrato proposto)

Estes pontos são o contrato de ACTIONS. Itens que dependem de hipótese estão marcados para confirmação em `A01`.

1. Toda mudança de estado **observável** (comprar, invocar, setar, destruir, mão/campo → cemitério, dano/cura, virar, mudar posição) é um **comando tipado** na fila. Regras não movem cartas entre zonas fora da execução de um comando.
2. **Um comando ativo por vez.** O próximo só é retirado depois que o ativo termina (incluindo o gate visual).
3. **Efeito com vários eventos enfileira um comando por evento**, cada um executado isoladamente (ex.: destruir 3 monstros = 3 comandos de destruição em sequência, cada um visível).
4. **Nenhuma ação é invisível.** Não existe "teletransporte" de estado só para economizar animação; perfis Fast/Instant (`Joey.LookAndFeel`) encurtam a duração, mas **não** mudam a ordem nem a quantidade de comandos.
5. **Continuações:** efeitos que dependem do resultado de um comando, ou de uma escolha do jogador, retomam depois, via nova passagem — sem recursão e sem resolver tudo em um passo.
6. **O gate de apresentação é injetável.** O `Joey.Core` define comandos e espera uma liberação; o `Joey.App` libera quando a animação termina; modo headless/IA vs IA libera na hora. **A mesma sequência de comandos nos dois casos.**
7. **Log de comandos comparável com o trace nativo** (opcode, lado, argumentos), para comparar duelos entre C# e Joey.
8. O estado de jogo muda **na execução** do comando, não no enfileiramento (confirmado para CE/CF/8E; LP pode mudar durante o Update nativo, com comando ainda ativo). A generalização é contrato C#, não prova de todos os handlers; granularidade maior exige justificar que nenhum intermediário observável desaparece. Ver [A01](../../docs/architecture/action-queue.md).

## A01 — Consolidar o contrato do scheduler

<a id="a01"></a>

Transformar `native-action-scheduler.md` em `docs/architecture/action-queue.md`: máquina de estados do comando (estágios 0/1/2), gates, formato do registro, tabela opcode → comando C# (começar por `CE`, `CF`, `72/1E`, `43`, `57`, `8E`, `B1`), lista de invariantes com grau de certeza (`assembly confirmado`/`observado`/`hipótese`). Fechar ou registrar como aberta cada hipótese acima. Sem implementar ainda.
  *Entregue:* [contrato da fila](../../docs/architecture/action-queue.md), evidência anterior conferida com o SQLite de 22/11, casos de aceitação para A02, mapa inicial de opcodes e lacunas explícitas. Sem implementação; fases seguem em A07 (roteiro 11).

## A02 — `ActionQueue` e comandos tipados no `Joey.Core`

<a id="a02"></a>

Fila FIFO, comando ativo único, subestados, continuações e gate de conclusão injetável (`IPresentationGate`). Comandos iniciais: `Draw`, `Summon`, `Set`, `SendToGraveyard`, `Discard`, `Destroy`, `Damage`, `Heal`, `Flip`, `ChangePosition`. Reaproveitar `queuedEffectDecisions` como caso de continuação por decisão.
  *Pronto quando:* testes de sequência reproduzem as invariantes 1–6 (ordem, um por vez, destruir 3 = 3 comandos, headless x com gate resultam na **mesma** lista de comandos).
  *Entregue:* PR #67 integrado à main (93846a7), CI integral 45318593622 verde. A02.1–A02.5: FIFO/gates/trace, identidade por ocorrência, dez tipos iniciais com adaptadores experimentais, Raigeki e consequências vinculadas, Summon/Set com tributos, Flip/ChangePosition, Morphing Jar e decisão real Skelengel. Critérios 1–6 cobertos por testes de sequência, alvo obsoleto, gate imediato/retardado e decisão. A02 encerra infraestrutura e pilotos; não significa migração integral de cartas, App/CPU, escolhas concorrentes, fases ou paridade nativa. Ver [handoff A02](../../docs/architecture/action-queue-implementation.md). Migração restante em A03–A08/C12.

## A03 — Eventos de apresentação tipados ligados à fila

<a id="a03"></a>

O comando ativo expõe a apresentação que precisa terminar; `Joey.LookAndFeel` consome o comando (não uma lista paralela) e sinaliza o gate. Substituir `PresentationSequence` paralela pela leitura dos comandos. Perfis Classic/Fast/Silent/Instant mantêm ordem e contagem.
  *Pronto quando:* a prévia de ativação e uma invocação normal rodam guiadas pela fila, sem tempo no Core.
  *Entregue:* PR #77, gate por comando, prévia de ativação, invocação e efeitos vinculados. Smoke Windows A04 (eceef63, CI 45328386043) executou 29/29 Applied, compras de ambos lados 265–267 ms, summon 1362 ms, Sparks/Raigeki 832/830 ms, dano 2117 ms, destruições 864/867 ms, fila vazia; operador confirmou animações de compra do Joey. Correção de abertura lab permanece em A04. Fecha piloto, não migração de toda apresentação/CPU nem fidelidade de timing nativo. [Contrato](../../docs/architecture/action-presentation.md).

## A04 — Console de duelo no `Joey.App`

<a id="a04"></a>

*Entregue:* PR #72, parser/runner compartilhado App/Lab, comandos legais e setup explicitamente privilegiado, state/diff, move-id, F10, scripts DAT. Smoke Windows: 18 comandos e 106 linhas idênticas entre gráfico e headless; correção de compra automática fff5e6e; eceef63 29/29 Applied, sem wait >=5s, decks 2/2, LP 8000/7800, operador confirmou animações dos dois lados e spawn instantâneo intencional. CI 45328386043 aprovado. Fecha critério de piloto; fase/lado, ataques e trace JSON arbitrário seguem A07/A05, sem alegar cobertura geral. [Contrato](../../docs/architecture/duel-console.md).
  Modo console que **enfileira os mesmos comandos que as cartas usarão**: spawnar carta (mão/campo/deck/cemitério), mover entre zonas, comprar, invocar/setar, destruir, mudar LP, avançar fase, forçar lado. Os nomes devem espelhar o console nativo de `native_hooks` (`draw N [lado]`, `damage N [lado]`, `state`, `diff`) para rodar o **mesmo roteiro** nos dois lados e comparar. Uso principal: implementar e depurar cartas do zero apenas por essas interfaces, com feedback visual imediato.
  **Contrato do console:** jogador, CPU, cartas, testes, scripts e console são produtores da mesma API de comandos tipados do Core. A origem pode mudar a autorização/admissão (jogadas legais vs. operações privilegiadas de laboratório), nunca o executor, os gatilhos, a ordem ou a apresentação de um comando equivalente. `draw`, `destroy`, `damage`, `heal`, `move` etc. são propostas de interface textual; não presumir que todos já existem no console nativo. Resolver a identidade da ocorrência e revalidar na execução; distinguir destruir, descartar e enviar ao cemitério, mesmo quando o destino coincide. `spawn`/forçar fase/lado são comandos explícitos de laboratório, não mutações ocultas nem jogadas legais. Consultas `state`/`diff` são somente leitura. O parser/runner deve ser reutilizável sem raylib (scripts/testes/headless); o App é um frontend opcional. Nunca contornar a fila nem conceder privilégios de debug ao jogador/CPU.
  *Incremento (28/11):* give por nome/ID, give-to por lado e reset-summon para testes visuais no duelo ativo; LabSpawn existente e LabResetSummonCommand privilegiado, sem alteração das demais regras. CI e validação gráfica pendentes.
  *Pronto quando:* um roteiro de compra, destruição e LP é executável interativamente e headless, gera os mesmos comandos/eventos/estado final sob as mesmas condições, e cada ação é animada no App. `state`/`diff` comparáveis ao nativo para operações suportadas; testar admissões inválidas e gatilhos normais de destruição.

## A05 — Trace de comandos comparável

<a id="a05"></a>

*A05.1–A05.7:* YDR, shuffle, identidade, movimentos, trace, CE/CF e ataque direto; CI 45325522858 aprovado. *A05.8:* batalha com alvo em piloto restrito, snapshots por papel 3C antes do dano e 7C destino final, matriz de combate e identidade, comparação 33/3C/7C parcial. CI 45326231602 aprovado; integração com A04 em curso, App, efeitos/FLIP/respostas e paridade dinâmica pendentes. [Contrato](../../docs/architecture/native-replay-scenarios.md).
  *A05.9:* consulta `trace` compartilhada pelo console App/Lab e exportação headless de roteiros com `--trace-output=path`. O documento conserva a ordem dos comandos executados e distingue prefixos incompletos.
  *A05.10:* o comparador valida a sequência desde o primeiro evento e confere as contagens do cabeçalho ou do rodapé antes de comparar qualquer janela JSONL.
  *A05.11:* o console admite os ataques direto e com alvo dos pilotos. O Lab gera o trace compra → invocação → ataque → dano pelo mesmo console. A preparação da fase no piloto usa o setup existente até A07; captura dinâmica equivalente e cue de combate ainda pendentes.
  *A05.12:* os traces C# novos declaram a contagem de linhas executadas. O comparador valida a contagem disponível e a sequência desde 1 antes de aceitar qualquer janela, inclusive quando a lacuna fica fora dela.
  *A05.13:* o roteiro headless executa compra, invocação, entrada em batalha, ataque e saída pelo console e pela fila. O comando revalida lado e turno e mantém as regras de fase do sandbox. A projeção preserva essas linhas como `unmapped`. A07 segue aberto para o ciclo completo e a comparação nativa.
  *Aceitação A05.14:* o CI executa o Lab e compara sua saída com a janela arquivada 281–301. Compra, invocação, ataque direto e dano concordam nos quatro registros projetáveis. O relatório mantém 17 registros do arquivo e quatro comandos C# sem mapeamento e classifica a janela como inconclusiva. Outro roteiro produz quatro divergências no relatório. O PR #81 fecha geração e comparação de traces no escopo do piloto. Estado equivalente no executável e apresentação do combate seguem em A09.

## A06 — Quebrar `DemoDuel` em motor + fila

<a id="a06"></a>

Mover as regras de `Demo.cs` para comandos e resolvedores pequenos; eliminar o OU de `Pending*` em favor do estado do comando ativo. Fazer **incremental**, uma família por vez, sem regressão nos testes existentes.
  *Pronto quando:* `Demo.cs` não decide ordem de ação; testes atuais passam.
  *Fatia de isolamento:* durante `Tick`, só o executor emite pelo sink. Continuações devolvem comandos no passo e callbacks de apresentação observam o comando e liberam o gate. `ActionQueueChecks` exercita tentativas nos três callbacks e na continuação, além do caminho autorizado de follow-up. O executor recebe um sink próprio, disponível durante a execução. Callbacks que recebem a fila pública não podem inserir comandos durante o tick. A migração das famílias e dos estados pendentes continua aberta.
  *Fatia de ativação com alvo:* o console App/Lab admite ativações direcionadas já migradas. A localização textual resolve para a ocorrência física antes de entrar na fila, com revalidação na execução. A admissão segue distinta de uma seleção interativa no tabuleiro.
  *Fatia de respostas para a mão:* o console lista e responde as seleções Deck/Cemitério → Mão já migradas. O script espera resposta explícita e sinaliza trace incompleto enquanto a escolha estiver pendente.
  *Fatia de respostas FLIP:* console App/Lab lista alvos de monstros e pares S/T (incluindo FIELD) e responde pelo produtor existente, por ocorrência, sem resolução duplicada. Bloqueia operações alheias enquanto a escolha está pendente; trace incompleto até resposta. Testes ambos lados, gates, duplicatas, recusa e identidade. PR #115, CI 45404987816 aprovado; FLIP em batalha e demais seleções ainda abertas.
  *Fatia de respostas para o campo:* console lista dono, origem, posição e slots livres e admite recrutamento individual, múltiplas cópias e ressurreição por ocorrência pelos produtores C12 existentes. Testes de escolha, gate, shuffle e donos consecutivos; combate legado é pré-condição para pedidos de recrutadores de batalha. PR #115, CI 45405582157 aprovado. A06 permanece parcial.
  *Fatia Damage Step:* ataque contra defesa oculta dos IDs restritos A05 usa revelação e cálculo em comandos distintos, sem Flip Summon. Gates, revalidação da reserva e comparação com legado nos dois lados; novos comandos unmapped. PR #119, CI 45429034187 aprovado antes da reconciliação; paridade nativa e cue gráfico ainda pendentes.
  *Fatia FLIP em batalha:* Skelengel (539/P118) em defesa oculta usa reserva de destruição, dano com gate, decisão opcional da fila, compra e finalização após o efeito (inclusive Exodia). CI 45515196933 aprovado; ambos lados, matriz ATK/DEF, aceitação/recusa, deck vazio, dano letal e trace independente do gate. PR #119. Continua restrito ao campo isolado; FLIPs com alvo e demais gatilhos de batalha seguem abertos.
  *Fatia FLIP com alvos em batalha:* Penguin Soldier (601/P087) reutiliza PendingFlipTarget e retorno por ocorrência; seleção bloqueia trace/roteiro, exclui destruição marcada e retoma combate após FinishFieldRemoval e gate. Testes de ambos lados, zero/um/dois alvos e paridade com legado não terminal. PR #129, CI pendente; campo isolado e ausência de novos opcodes preservadas.
  *Fatia destruição por efeito no Damage Step:* Man-Eater Bug (500/P072) exige alvo único, admite destruir defensor marcado e registra destino da ocorrência; cancela remoção de batalha duplicada quando a mesma carta já chegou ao GY por efeito. Testes espelhados, gates, identidade e contagem de eventos. PR #131, CI pendente. Recrutadores e campo ampliado seguem abertos.
  *Fatia recrutamento elemental P164:* seis IDs em combate isolado, gatilho só após chegada ao GY por batalha, ambas chegadas antes da primeira escolha, invocação/embaralhamento pela fila e próximo dono serializado. CI 45523672687 verde (51.135 checks); PR #132, projeção 7C de P164 unmapped, coleta 31 pendente. P168 e demais gatilhos não ampliados.

  *Consolidação:* PR #98, CI 45393879231 aprovado no head 4419fe2; dois roteiros Lab/DAT relatados no PR. Integrar fatia sem marcar A06 concluído; reconciliada com evidência de fases da main 15b54a0.

  *Resposta após Normal Summon (C12.1):* a janela que `FinishNormalPlacement` abre depois do gate conserva as opções e a prioridade existentes. App, CPU e console admitem o passe ou P196/P038 pelo mesmo comando, com revalidação da ocorrência e do Set. Ativação projeta a origem no gate A03. O gasto e cada destruição/vínculo têm um comando, e as buscas P006/P165 esperam a finalização. Regressões verificam ambos os lados, rejeição de substituição, passe, Trap Hole e a ordem de Torrential. O smoke sem janela usa o produtor normal do App em Classic e Instant. O SQLite v6 identifica P196/P038 e seus slots; decompilação e assembly no snapshot não cobrem os callbacks de ativação. A ordem demonstrada é do sandbox. `Demo.cs` 2618 → 2612 linhas. As respostas após Flip Summon e declaração de ataque continuam legadas.

*Evidência do P164 (PR #138):* o roteiro 31 recuperou o callback e confirmou o opcode de embaralhamento `60`, com seed produzida pelo RNG nativo. O trace C# conserva `ShuffleDeckCommand` como `unmapped`. [Contrato](../architecture/native-replay-scenarios.md#roteiro-31--callback-p164-e-shuffle-no-trace).

*Produtores de ataque (C12.1):* o App, a CPU e o console admitem ataques diretos ou contra um slot por `TryQueueAttack`, que reusa os dois pilotos existentes. Quando o alvo já foi mirado pelo jogador, o gate preserva a etapa inicial da animação que a interface já aplicava. O executor, as restrições de campo e as regras de combate permanecem as mesmas. Testes do App exercitam ataque com alvo humano e CPU em Classic/Instant, comparando fila e estado final ao headless. Sem carta nova, sem alteração de `Demo.cs` e sem ampliar a cobertura nativa. A admissão fora do piloto conserva o caminho anterior até a migração dos casos restantes.

*Campo ampliado (C12.1):* os monstros normais dos IDs 24 e 1351 também podem ocupar slots fora de um ataque com alvo enfileirado. S/T, FIELD, equipamentos e espectadores de outros IDs continuam fora deste piloto. A finalização de FLIP verifica todas as ocorrências no destino escolhido, incluindo alvos fora do combate. Os testes cobrem retorno de duas cópias de Penguin Soldier em ambos os lados, recrutamento P164 com slots ocupados, rejeição de espectador não suportado e produtores jogador/console/CPU no smoke sem janela em Classic e Instant. O SQLite v6 contém `0057A930`, `005861F0` e `00594200` para P087. A preparação e o primário tratam slots e lados de múltiplos alvos. A ordem dinâmica desta fatia permanece validada no sandbox. `Demo.cs` tem 2618 linhas antes e depois. O ataque direto conserva suas restrições. Próxima lacuna de A06/C12.1: resposta a armadilhas e ampliação da classificação de campo.


*Resposta a ataque direto (C12.1):* o piloto de um atacante admite somente
Magic Cylinder elegível nos slots de S/T adversários. O App, a CPU e
o console compartilham o passe ou a ativação. A janela abre depois
da declaração. A espada usa o gate do passe e o brilho usa o gate
da ativação. A fila gasta a ocorrência Set antes de emitir o dano ao
atacante e mantém a Battle Phase. Os testes exercitam ambos os lados,
cópias do mesmo ID, revalidação e a sequência dos gates. O ramo mantém
o trace da declaração sem projeção nativa. A apresentação reaproveita
os cues existentes e ainda não foi comparada em captura pareada.
Demo.cs 2614 → 2614. Respostas a ataques com alvo, Mirror Force, Negate
Attack, outros S/T e campos fora do piloto continuam no fluxo legado.

*Negate Attack no piloto direto (C12.1):* o Set elegível entra na mesma
janela do App, CPU e console. A fila gasta a ocorrência antes de emitir
a saída da Battle Phase pelo comando de fase existente. A fase não pode
ser reaberta nesse turno. Os testes cobrem os dois lados, passe,
substituição de ocorrência, ausência de dano e a fase final. Ataques com
alvo e Mirror Force continuam legados. Demo.cs 2614 → 2614.

*Mirror Force no piloto direto (C12.1):* o mesmo produtor admite as três
armadilhas de declaração. Com uma resposta elegível, os normais 24 e
1351 também podem ocupar slots aliados. A fila reutiliza o lote de
destruição, gasta a armadilha Set, destrói uma ocorrência por comando e
registra o resultado ao terminar. Regressões dos dois lados verificam
dois monstros em ataque, defesa aberta e oculta, gates e LP intactos.
Ataques com alvo que abrem respostas e campos fora do piloto ficam no
legado. Demo.cs 2614 → 2614, cobertura preservada.

*Respostas a ataques com alvo (C12.1):* os combatentes já admitidos pelo
piloto podem enfrentar as três armadilhas Set elegíveis. O produtor
guarda ocorrência e posição do alvo no momento da declaração. O passe
usa a origem da declaração para a espada e retoma a mesma resolução
antes da revelação. Qualquer das três ativações cancela o ataque sem
revelar o defensor. Os testes cobrem os dois lados, a espera no gate,
passe, dano refletido, fim da fase e destruição. Não há novo
mapeamento de opcode; contexto fora do piloto permanece legado.
Demo.cs 2614 → 2614 e cobertura preservada.

*Respostas a Flip Summon (C12.1):* o App, a CPU e o console reutilizam
o passe e a ativação enfileirados para P196/P038 quando o FLIP não
abre outra seleção simultânea. O gate de revelação precede a resposta.
Skelengel toma a decisão na fila depois do passe ou da finalização da
armadilha, inclusive quando a carta já foi para o cemitério. Os lotes
FLIP já migrados preservam seus comandos antes da abertura da janela.
O recorte preserva a ordem C# do sandbox. A coleta 31 descreve o callback
P118, mas a ordem dinâmica no original ainda precisa de comparação.
Demo.cs preservado em 2614 linhas. Seleções de cartas ou alvos que
coexistem com a resposta permanecem legadas.

*Recuperação P018 após resposta de Flip Summon (C12.1):* Magician of
Faith e Mask of Darkness conservam a seleção original enquanto o
respondente passa ou ativa a armadilha. Após o último gate, a
recuperação volta a ficar disponível mesmo se Torrential destruir a
fonte e resolve antes das buscas de cemitério geradas na destruição.
Os testes cobrem ambos os lados, passe, destruição, escolha entre
cópias do mesmo ID e ordem com Sangan. A supressão é reavaliada antes
de retomar a seleção. Demo.cs 2614 → 2614. Seleções de alvos no campo
ainda usam o fluxo legado. Ordem verificada em C#, sem comparação
nativa equivalente.

*Recrutamento após resposta de Flip Summon (C12.1):* Bubonic Vermin
retoma a seleção opcional Deck → campo após o passe ou o gate final de
Torrential Tribute. Os testes C# cobrem ambos os lados, recusa sem
embaralhamento e escolha da ocorrência exata em defesa oculta depois
que Torrential destrói a fonte. Demo.cs permanece com 2614 linhas.
A ordem ainda aguarda comparação nativa.

*Pares de Magias/Armadilhas após resposta de Flip Summon (C12.1):*
Greenkappa e Tornado Bird guardam a ocorrência da fonte durante a
resposta e reapresentam os alvos originais ainda válidos. Se restar menos
que o par obrigatório, o sandbox encerra a escolha sem efeito. Os testes
C# cobrem os dois lados, passe, ativação de Torrential com e sem par
restante e o gate de destruição. Demo.cs permanece com 2614 linhas.
A precedência entre armadilha e FLIP aguarda comparação nativa.

*Alvo monstro após resposta de Flip Summon (C12.1):* Man-Eater
Bug, Hane-Hane e Penguin Soldier retomam o produtor compartilhado de
seleção com a ocorrência original da fonte. Escolhas obrigatórias
sem candidatos terminam após o último gate de Torrential. Penguin
Soldier pode recusar, inclusive pela CPU com campo vazio. Os testes C#
cobrem ambos os lados, passe, Torrential e Trap Hole em fixture com
ATK suficiente. A ordem dinâmica entre FLIP e armadilha segue pendente
de comparação nativa. Demo.cs permanece com 2614 linhas.

*Combate com Magias e Armadilhas baixadas (C12.1):* o produtor
compartilhado admite ataques diretos e com alvo quando as zonas
comuns contêm apenas Magias/Armadilhas baixadas com ocorrência
rastreável. Somente as armadilhas oponentes já elegíveis abrem resposta.
Os testes C# cobrem os dois lados, conservação das cartas baixadas,
dano e os três tipos de resposta em combate com alvo. Modificadores
ativos e vínculos de equipamento continuam fora deste recorte.
Demo.cs permanece com 2614 linhas.

*Magias de Campo no combate enfileirado (C12.1):* ataques diretos
e com alvo admitem Magias de Campo já suportadas, baixadas ou ativas,
com ocorrência rastreável. Ambos reutilizam os atributos efetivos
do Core. As regressões cobrem os dois lados, o bônus de ATK de Yami
no dano direto e a diferença entre Chorus of Sanctuary ativo e
baixado depois da revelação do defensor. Equipamentos e contínuas
nas zonas comuns seguem fora do piloto. Demo.cs permanece com
2614 linhas. Validação em C#.

*Equipamentos no ataque direto (C12.1):* o produtor admite
equipamentos fixos e dinâmicos que tenham fonte e alvo rastreáveis.
Dano direto e Magic Cylinder usam o ATK efetivo. Mirror Force
remove o equipamento ligado em um comando separado. Os testes C#
cobrem os dois lados e a limpeza no cemitério do dono do
equipamento quando o alvo pertence ao outro jogador. O combate
com alvo ainda requer migração da limpeza por destruição de
batalha. Demo.cs permanece com 2614 linhas.

*Equipamentos no combate com alvo (C12.1):* o combate comum
reserva a limpeza de cada Equip rastreável após o envio do monstro
ao cemitério. O comando de destruição do Equip reservado completa
mesmo após dano letal. As regressões C# cobrem dois lados, empate,
dano letal e equipamentos cruzados, com duas cópias do mesmo ID.
O recorte de FLIP em batalha ainda usa campo sem equipamento.
Demo.cs permanece com 2614 linhas.

*FLIP em batalha com equipamento (C12.1):* o piloto de Skelengel,
Man-Eater Bug e Penguin Soldier usa o ATK efetivo do atacante equipado.
Se o FLIP remove o atacante, a fila limpa o equipamento antes de
finalizar a destruição de batalha do defensor. Os testes C# cobrem
os dois lados, a compra, a destruição e o retorno à mão com um
equipamento controlado pelo defensor. Demo.cs permanece com 2614
linhas. A ordem nativa com equipamento ainda aguarda comparação.

*Normais do catálogo no combate (C12.1):* o Core incorpora o
inventário versionado de subtipos como recurso do assembly. Os
264 normais de C13 entram no combate com alvo e são admitidos
como aliados em ataque direto. O teste, sintético e com DAT
local, compara LP, revelação e movimentação com o legado nos
dois lados. Os IDs históricos do piloto continuam aceitos.
Demo.cs permanece com 2614 linhas. Sem alteração de catálogo ou
validação contra o processo nativo.

*Hane-Hane em batalha (C12.1):* a revelação em defesa usa o
produtor enfileirado de retorno obrigatório de um monstro. O
gate de dano precede a escolha. O defensor marcado não é um
alvo válido, enquanto Hane-Hane não marcado pode retornar a
si mesmo. Os testes cobrem ambos os lados, recusa inválida,
retorno do atacante equipado e retorno do próprio defensor.
Demo.cs permanece com 2614 linhas. Comparação em C#.

*Compra por dano de batalha (C12.1):* Masked Sorcerer e Bistro
Butcher usam a mesma intenção do sandbox legado. A fila aplica
o dano e suas esperas antes das compras individuais e conclui a
remoção de batalha depois do lote. Dano letal ou ataque cancelado
não inicia as compras. Exodia mantém a precedência sobre deck-out,
e o lote obrigatório termina de comprar as cartas disponíveis.
Regressões C# cobrem os dois lados, defesa revelada, passe de
armadilha, dano zero, remoção, deck-out e Exodia. Demo.cs
2614 → 2609 linhas. Ainda falta comparação com o executável.

*P168 em batalha (C12.1):* Nimble Momonga e Giant Germ
chegam ao cemitério pela fila e recebem, respectivamente, cura
de 1000 e dano de 500 ao oponente por comando. Somente após as
remoções, alterações de LP e respectivos gates o produtor oferece
as cópias; os dois donos escolhem na ordem das remoções. Os testes
cobrem os dois lados, empate, dano letal, recusa, duas cópias e
posição de invocação. Dano letal preserva a alteração de LP do
sandbox e impede a oferta. Demo.cs 2609 → 2607 linhas. A ordem
nativa segue pendente de comparação.

*P006 em batalha (C12.1):* Sangan e Witch of the Black
Forest agora podem combater pela fila e abrem buscas obrigatórias
Deck → mão pelo produtor existente quando chegam ao cemitério.
No empate, a busca do atacante precede a do defensor e a segunda
aguarda a transferência, o embaralhamento e o gate da primeira.
Testes C# cobrem os dois lados, filtros distintos, console, CPU
e proteção contra resposta legada. Demo.cs permanece com 2607
linhas. Comparação nativa pendente.

*P169 em batalha (C12):* Spear Cretin (1116) entra na fila de
combate. O snapshot guarda o histórico de revelação antes de limpar
o slot. Após a chegada ao cemitério e o gate, o mesmo produtor de
ressurreição oferece a escolha do controlador e depois a adversária.
A segunda espera a invocação da primeira. Testes espelhados cobrem
revelação em batalha, cópia distinta, ausência de disparo sem FLIP,
gates, console e CPU. Demo.cs 2607 → 2600 linhas pela reutilização
do registro do gatilho. A resolução de combate legada ainda atende
configurações fora do piloto. A comparação de P169 no Joey segue
pendente. [Contrato](../cards/c12-queued-graveyard-revival.md).
[PR #212](https://github.com/ffdiego/YugiRE/pull/212) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45831426885).

*P018 em batalha (C12):* Magician of Faith e Mask of Darkness
abrem o seletor de recuperação por ocorrência quando reveladas no
combate. O App e a CPU aguardam o mesmo comando de movimento.
Uma carta marcada permanece até o fim do gate da recuperação.
Sem candidato, a fila conclui o combate sem abrir escolha.
Demo.cs 2600 → 2600 linhas. O despacho foi ligado à regra de seleção
e ao executor existentes. A batalha legada fica disponível fora
do piloto. SQLite v7 registra `00593530` para preparação de alvo.
Comparação dinâmica pendente.
[Contrato](../cards/c12-queued-graveyard-recovery.md).
[PR #217](https://github.com/ffdiego/YugiRE/pull/217) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45874884888).

*P082/P088 em batalha (C12):* Needle Worm e Hiro's Shadow Scout
usam o mesmo lote do Flip Summon manual. Cada carta é movimentada
por comando e o defensor marcado aguarda a conclusão do lote.
A limpeza ocorre mesmo se a compra do Scout encerrar o duelo.
Demo.cs 2600 → 2600 linhas. A fatia liga o produtor de batalha
ao executor existente e preserva os caminhos de revelação fora dele.
Casos C# nos dois lados, incluindo deck insuficiente e gate.
[Contrato](../cards/c12-queued-flip-deck-flow.md).
[PR #219](https://github.com/ffdiego/YugiRE/pull/219) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45876461293).

*P086 em batalha (C12):* Morphing Jar usa o mesmo lote do Flip
Summon para reservar os descartes e emitir as compras dos dois
lados. A finalização adjudica a insuficiência de deck antes da
remoção do defensor. Exodia e o empate por dois decks insuficientes
mantêm as políticas do sandbox. Testes C# cobrem gates, ambos os
lados, decks vazios e finalização após Exodia. Demo.cs 2608 →
2608 linhas. O produtor passa pelo executor já migrado e os
caminhos de revelação fora do recorte ainda usam o resolvedor
legado. O catálogo aponta `005860E0` para P086, sem corpo nas
tabelas consultadas do SQLite v7. Comparação dinâmica pendente.
[Contrato de FLIPs de deck](../cards/c12-queued-flip-deck-flow.md).
[PR #225](https://github.com/ffdiego/YugiRE/pull/225) ·
[CI aprovado](https://github.com/ffdiego/YugiRE/actions/runs/45880054620).


### A06 — Piloto de batalha: neutralidade por texto e CPU sem travar (28/11/2026)

Relato no Alpha: CPU travava ao entrar na Battle Phase e o jogador não
conseguia atacar. Causa: após a retirada do combate legado (PR #271), o
piloto exige que todo monstro, retaguarda e campo estejam na lista de
suporte; um único monstro fora dela recusava qualquer ataque. A CPU
devolvia `Blocked` em vez de seguir para `EndBattle`, repetindo o mesmo
ataque. Correções:

- CPU pula candidato recusado e encerra a Battle Phase quando nenhum é
  admitido (sem execução de compatibilidade nem consumo do ataque).
- `Joey.Cards.BattleNeutralEffects` pelo texto do DAT local: Fusão com
  texto só de materiais (30/34) e FLIP de efeito único sem redação
  persistente (28/39) são neutros face-up como atacante, defensor ou
  espectador; os 6 de ataque direto (`DirectAttackRules`) também.
  Monstros face-down fora do combate são espectadores neutros. FLIP
  face-down como defensor continua exigindo `IsBattleFlipPilot`.
- Revalidação da revelação aceita atacante neutro (antes abortava com
  "Reserved battle reveal changed").
- Recusa nomeia o primeiro elemento fora do piloto (`UnsupportedBattleBlocker`).

Validação local: suíte ativa 51587 checks, 0 falhas. Headless Alpha
(`YUGIRE_ALPHA_SEED=1..60 Joey.App --alpha-headless`, DAT local): antes,
seed 1979 parava no turno 3; recusas de ataque da CPU 20889 → 106 e
ataques admitidos → 1464, 60/60 duelos concluídos. Restante: 4-Starred
Ladybug of Doom face-down como defensor (FLIP de batalha sem piloto).
Sem comparação nativa; hipótese conservadora pelo texto. CI pendente.


### A06 — Batalha por lista de bloqueio (28/11/2026)

Decisão do mantenedor: todas as cartas atacam e são atacadas. O piloto
por lista de permissões e a regra provisória por texto (`BattleNeutralEffects`)
foram retirados. `IsConsistentBattleField` verifica apenas consistência da
fila (ocorrências rastreadas e equipamentos rastreados). Único bloqueio de
regra: defensor face-down cujo FLIP tem resolvedor de Invocação-Flip mas não
rota de batalha (`HasFlipWithoutBattleRoute`: Morphing Jar #2, Greenkappa,
Tornado Bird, Lady Assailant of Flames, Fire Sorcerer, Immortal of Thunder,
Bubonic Vermin), porque revelar sem o efeito deixaria o histórico de FLIP
inconsistente. Efeito de batalha não implementado simplesmente não ocorre;
conhecidos: efeitos após dano de Drill Bug (1328) e Kycoo (1511).

4-Starred Ladybug of Doom revelada em batalha usa `ResolveBattleLadybugFlipCommand`
após o dano: um `DestroyCommand` por alvo com vínculos planejados, movimentos
esperados e o encerramento normal do FLIP de batalha.

Validação local: suíte ativa 51587 checks, 0 falhas; testes que fixavam a
restrição antiga foram invertidos. Headless Alpha seeds 1..60: 60/60
concluídos, 1479 ataques admitidos, 0 recusas da CPU. CI pendente.

## A07 — Turno e fases como comandos/estágios da fila

<a id="a07"></a>

A05 enfileira entrada e saída de batalha no sandbox. O roteiro 11 já foi recebido e importado no SQLite cumulativo v2, com dez funções e duas tabelas verificadas. Continuam abertos o ciclo completo de turnos na fila e a correlação entre índice do dispatcher, bits de fase e rótulo exibido. [Evidência e lacuna](../../docs/20-turn-scheduling.md#reprodução-e-evidências).
  *Encerramento no sandbox:* `turn end` admite entrada na End Phase e agenda a troca de jogador em outro comando. Acima do limite, `discard-end INDEX` responde por ocorrência; a troca espera o gate do último descarte. O efeito de encerramento existente também usa um comando por ocorrência após o gate de descarte e pode encerrar o duelo antes da troca. O trace projeta a troca aplicada como `03`, com lado que está encerrando e operandos zero. A entrada em End Phase, o descarte e a limpeza `02` seguem sem projeção. [Evidência](../20-turn-scheduling.md#projeção-da-troca-de-turno-em-a07).
  *Compra no sandbox:* `turn draw` reserva a compra legal do jogador ativo e revalida o turno na execução. A compra comum projeta `0x61`. A fila honra o gate da compra antes do processamento dos retornos atrasados de Standby e invoca a ocorrência do cemitério com `SpecialSummonCommand`. O modo experimental `--queued-actions` do App usa essa compra na abertura do turno e liga os botões de Battle, Main2 e End, mais o descarte obrigatório, aos mesmos produtores da fila. A CPU experimental admite as mesmas operações de fase, inclusive o descarte obrigatório. As oportunidades de fase e a correlação de sua cronologia nativa continuam abertas.
  *Reconciliação com A06:* PR #108 integra draw/Standby/end/discard/CPU em fatia incremental, mantendo seleções do console, trace incompleto e admissão isolada. CI anterior 45398551966 verde, novo CI pendente. A07 não concluído: ciclo/cronologia nativa e visual restantes.
  *Curas de Standby (C03.4):* o produtor de compra agenda a continuação de cura após a compra e os gates dos retornos atrasados. A compra pulada também entrega a fase e deck-out encerra antes das curas. Os testes cobrem CPU, ambos os lados, pose, duplicatas e um comando por ocorrência. [Cartas e limites](CARDS.md#c034--ganhos-de-lp-na-standby).
  *Retornos de End Phase (C03.6):* o produtor serializa as ocorrências de The Wicked Worm Beast, deixa a limpeza vinculada passar pelo gate e só então consulta o limite de mão. O descarte obrigatório e a troca de turno continuam tipados. [Cartas e limites](CARDS.md#c036--retorno-de-the-wicked-worm-beast-no-fim-do-turno).

  *A07.1 — correlação estática das fases (28/11):* SQLite v14 (quick_check ok) e replay de 1062 registros. Produtores 50/51/52/54/55 conferidos em assembly, 53 por decompilação; stubs do consumidor recebem 0..5 e o Draw de nomes usa fase + 6 * seletor de lado, coerente com a ordem dos manifestos DAT. Em 38 turnos concluídos, 26 sem Battle, 9 com Battle/Main2, 3 com Battle diretamente para End. Compra 61 é separada de 50; guardas nativas permitem pular etapas. Ainda faltam bytes da tabela comprimida 005B9AEC para validar o vínculo exato opcode/stub e observação pareada dos bits e rótulos; nenhuma mudança C# ou promoção de status. [Evidência](../20-turn-scheduling.md#a07--fases-seletores-e-replay-sqlite-v14-28112026).

  *A07.2 — supressão de fases:* assembly v14 confirma flags de Draw (bit 1), Standby (bit 2) e supressão mais ampla (bit 23) no DWORD A56430 + side*D44h. Draw suprimida termina sem compra; Standby suprimida ainda executa subestado 200; End com bit 23 ainda passa pelo trabalho de encerramento. Distinguir estágio e fase publicada. Roteiro 57 de VISUALS já coleta ambas as tabelas necessárias ao dispatcher; reutilizar a saída, sem nova coleta. [Evidência e critérios](../20-turn-scheduling.md#a072--supressão-de-fases-não-equivale-a-suprimir-trabalho). Sem mudança no motor; A07 continua parcial.

## A08 — Extrair `Joey.Cards` e definir `EffectContext`

<a id="a08"></a>

Novo assembly com as definições de cartas por resource ID e as famílias de efeito. Dependências: `Joey.Cards` → `Joey.Core`, nunca o contrário; `Joey.App` monta Core + Cards + LookAndFeel. O Core fica com o que vale para qualquer duelo (fases, batalha, invocação, a fila e `EffectContext`); o catálogo e o console (`A04`) criam cartas por resource ID a partir de `Joey.Cards`.
  **`EffectContext`** expõe primitivos pequenos e combináveis (`Destroy(filtro)`, `Draw`, `Damage`, `Heal`, `Choose`, `Move`...), cada um **enfileirando comandos**; não muta o estado diretamente (invariante 1).
  **Açúcar para cartas triviais:** helpers como `DestroyMonsters(Side)` são só açúcar sobre `Destroy(filtro)`. Eles tiram uma foto dos alvos na resolução e enfileiram **um comando `Destroy` por monstro**; um comando cujo alvo já saiu do campo quando chega a vez é descartado. Ex.: Raigeki = `DestroyMonsters(Opponent)`; Dark Hole = `DestroyMonsters(Opponent)` + `DestroyMonsters(Own)`. A **ordem** entre lados e zonas é observável e deve ser conferida no original antes de ser fixada (hipótese até medir).
  **Efeitos com continuação** (escolha de alvo, gatilhos após a destruição, janelas de resposta) se expressam como passos esperados (`IEnumerable<Step>`; **sem snapshots por ora** — o replay vem de `seed + log de entradas`) e retomam em nova passagem da fila, sem recursão.
  Migrar para `Joey.Cards` as regras declarativas existentes (`DirectDamageRules`, equipamentos, campo etc.) junto com `C12`.
  *A08.1–A08.2:* `EffectContext` compõe compra, LP, envio do custo ao cemitério e destruições de ocorrências verificadas. A limpeza vinculada segue imediatamente após a destruição que a dispara. O executor continua dono da admissão, das reservas e dos gatilhos. A extração do assembly e as decisões pendentes seguem abertas no [PR #101](https://github.com/ffdiego/YugiRE/pull/101).
  *A08.3:* a continuação de compra opcional admite primeiro a resposta. O executor revalida supressão, turno e disponibilidade antes de emitir a compra dependente.
  *Pronto quando:* Raigeki, Dark Hole e uma carta com continuação (ex.: escolha + destruição) vivem em `Joey.Cards`, passam pelo console (`A04`) e produzem a mesma lista de comandos com e sem gate visual.

  *Reconciliação:* PR #101 preserva A06/A07; CI anterior 45392730663 verde, extração de Joey.Cards ainda pendente.

### A08 — Definições puras de efeitos de fase (28/11)

`Joey.Cards/TurnPhaseEffects.cs` concentra a tabela ordenada de
curas de Standby, cura de Marie no GY, classificação dos monstros
com cura de Standby, IDs de Dark Zebra/Wicked Worm Beast/Goblin
Attack Force e deslocamento de turnos do bloqueio de posição de
Goblin. Os produtores em Core continuam responsáveis por zonas,
ocorrências, pose, ordem, admissão, comandos, gates e execução.
Conservar a ordem da tabela anterior (1437, 1438, 1441, depois GY)
e a política de retomada atual; nenhum efeito novo nem promoção
de carta. O projeto Core já referencia Cards; esta fatia segue a
direção real do grafo de referências, sem criar dependência circular.

**Limite:** revisão estática, sem SDK .NET neste ambiente; CI obrigatório
antes de integrar. Não é encerramento de A08/C12.

**Inventário C12 (base 08db55c):** o App/CPU/Lab já usam os
produtores de fila; Core ainda tem `ActionQueue?` anexável e
`LegacyActionsBlocked` compartilhado com admissões de respostas
tipadas. Não apagar todos os `Pending*` por nome: alguns são
estado observado pelos produtores da fila. Em Demo.cs permanecem
entradas legadas internas (Draw, Play, Summon, Attack, EndTurn,
DiscardForEndTurn, ResolveEffectDecision e demais respostas).
Separar chamadas de testes históricos das pontes usadas pelo
executor; `AdvanceTurn`, `TakeTurnDraw`, `CommitManualPosition`
e `PlaceEndPhaseMessage` são helpers efetivamente usados por
comandos da fila, não candidatos a remoção indiscriminada.
Próxima fatia: tornar a posse da fila intrínseca sem perder a
configuração de gate/lab, retirar entradas legadas e estados que
não têm produtor atual; verificar cobertura e manter as regras
de supressão A07 separadas. Nenhuma remoção nesta fatia.


### A08 — Modifiers genéricos por instância (28/11/2026)

Diretriz do mantenedor: a engine não compara ID de carta; consulta
propriedades genéricas. O ID aparece só nas tabelas de dados de
`Joey.Cards`. Primeira fatia: `TargetModifierEffects` (gatilho, tipo,
duração, só-oponente) e `CardModifier(Kind, Source, Lifetime)` no Core,
armazenado por instância. `ClearModifiers` no ponto único de saída de
campo remove o que a carta carrega e o que ela aplicou; uma nova
designação da mesma fonte substitui a anterior; `WhileSourceFaceUp`
fica inativo com a fonte face-down. Dark-Eyes Illusionist e Invitation
to a Dark Sleep viraram dados; `restrictedAttackTargets`,
`AttackRestrictedByMonster` e `BindMonsterAttackCommand` foram retirados
(`ApplyCardModifierCommand`). Sem mudança de comportamento pretendida.

Validação: `CardModifierChecks` (infraestrutura, 10 checks) e suíte ativa
51597 checks, 0 falhas; `scripts/alpha_smoke.sh 1 60` (local, DAT
necessário): 60/60 duelos, 1479 ataques, igual ao estado anterior.
Próximo: migrar para modifiers a trava de posição, o retorno de
controle e os bônus temporários/persistentes de ATK/DEF.

Segunda fatia (28/11/2026): `CardModifier` virou tipo base com um subtipo
por mecânica (`CannotAttackModifier`, `StatModifier`, `PositionLockModifier`,
`ControlReturnModifier`). Retirados `temporaryStats`, `persistentMonsterStats`,
`positionLockedThroughTurn` e `controlReturns`; a saída de campo limpa tudo
em `ClearModifiers` e a virada de turno expira só `StatModifier` temporário.
Modifiers acompanham a instância na troca de controle. Validação: suíte
ativa 51602 checks, 0 falhas (CardModifierChecks com estatísticas e trava);
`scripts/alpha_smoke.sh 1 60`: 60/60, 1479 ataques, sem mudança.

## A09 — Comparar combate em condição equivalente e apresentar o trace no App

<a id="a09"></a>

Obter um cenário nativo com estado inicial e comandos comparáveis ao piloto A05, preservar as lacunas do trace e validar a apresentação dos comandos de combate no gate do App. A05 entrega a projeção e o relatório headless. A07 cobre fases nativas. A reprodução visual do combate permanece na trilha VISUALS.
  *A09.1:* projeção somente leitura da declaração de ataque direto/com alvo; App usa o cue de espada existente no gate da declaração, antes de remoção/dano, sem novo relógio ou fila. Roteiro sem mira manual usa alreadyAimed=false. Regressão App sem DAT/display Classic/Instant, CI 45400089826 aprovado; smoke gráfico e captura nativa equivalente ainda necessários.
  *A09.2:* regressão App Classic/Instant espelhada para ambos os lados, CI 45402454877 aprovado. Roteiro DAT e comparador de trace/state/ordem dos gates com testes negativos; execução real no desktop e captura equivalente do original ainda pendentes. Ver [roteiro](../../docs/architecture/native-replay-scenarios.md#a092--ambos-os-lados-e-smoke-dat).
  *A09.3 (PR #137):* o clique de ataque direto reutiliza a admissão tipada no campo isolado. A regressão de startup exercita o manipulador nos dois lados em Classic/Instant e exige a origem Player. O smoke gráfico e o cenário nativo continuam pendentes.
  *A09.4 (PR #140):* a CPU admite o ataque direto isolado pela mesma fila. A declaração origina um único cue e antecede o dano. Regressões de App e Core comparam CPU headless, Classic, Instant e o resultado legado.

### Fronteira VISUALS / ACTIONS A03 (decisão do mantenedor)

ACTIONS é responsável por conectar ActionQueue / IPresentationGate à apresentação.
VISUALS preserva Joey.LookAndFeel independente do Core/raylib, entrega
componentes reutilizáveis de um efeito e Draws; não cria novo FIFO de ações
ou efeitos nem implementa uma ponte paralela. A03 deve migrar os adaptadores
legados PresentationSequence no App, sem duplicar mutações ou enfileiramento.

**Pontos de atenção arquitetural para A03:** (1) visível/ativo não significa
bloqueante: V23 aguarda em 128 visível e não bloqueia; V24 é contextual e não
deve bloquear; (2) CanComplete é uma consulta, não um Update/Draw: V11 tem
mutação no Draw, V26 Update vazio e 24 Draws; V30 Draw incrementa +4 e flag final diverge do predicado inclusivo; não avançar
efeitos ao consultar gates nem inventar timeout; (3) remoções/transferências
precisam de snapshot visível por ocorrência e geometria antes da execução
(ActionQueue executa antes de CanComplete); (4) ao migrar, impedir emissão
dupla pelos eventos DemoDuel e pelo comando ativo. A03 define a política de
cancelamento/Instant e identidade por Sequence, inclusive comandos Skipped/
Rejected, sem obrigar LookAndFeel a conhecer tipos do Core. Não bloquear
comando por objeto que ainda não tem Draw/contrato de conclusão.

### C12/A09 — Sandbox headless usa o mesmo executor

O runner de política restrita não resolve mais diretamente ações. JSONL conserva snapshots e acrescenta comandos executados; resultado Unsupported não significa derrota, empate ou validação do original. Para A09 ainda são necessários estados/decisões equivalentes e comparação com o executável. Não confundir esse smoke sintético com duelo diferencial.

### A09.5 — Checkpoints do roteiro headless

O Lab exporta o estado inicial e os estados após as linhas
admitidas, com o número da linha, a decisão pendente e a última
sequência executada. As observações usam o estado do Core no
limite em que o roteiro pode avançar. Uma falha conserva o
prefixo observado e marca a saída como incompleta. A validação
usa roteiro sintético. A correlação com checkpoints nativos
equivalentes, incluindo associação de ocorrências e RNG,
permanece pendente.
[Contrato de checkpoints](../architecture/duel-differential-policy.md#checkpoints-do-laboratório).

### A09.6 — Comparação explícita de checkpoints

O comparador reaproveita a validação de integridade e a reconstrução do
estado da captura nativa na entrada do produtor. Recebe pares ordenados
de sequência nativa e linha C#, incluindo o estado inicial. Compara LP,
ordem da mão por índice interno e contagens de deck e cemitério por lado.
Relata o prefixo concordante, a primeira diferença observada e as lacunas.
Fixtures sintéticas exercitam concordância, divergência e resultado
inconclusivo. Ainda falta parear uma captura real com decisões e estado
equivalentes. A comparação de campo, fase e ocorrências segue pendente.
[Uso e limites](../architecture/duel-differential-policy.md#comparação-de-checkpoints-pareados).

### A09.7 — Campo nos checkpoints pareados

O comparador passa a apontar o lado e o slot da primeira diferença de
ocupação, índice interno, face ou posição de defesa. O SQLite cumulativo
v7 foi conferido com o fingerprint do EXE. `0056C537` testa os 12 bits
do índice e zero indica slot vazio. As decompilações de `00568610` e
`005686E0` confirmam o bit 0 de defesa de monstro e o bit 1 de face
aberta em registro +6. `00405CB0` e o decodificador CE/CF documentam
os slots 5–9 de magia/armadilha e 10 de magia de campo. Testes
sintéticos cobrem divergência de postura, remoção e face, além de bit
alto irrelevante e slot vazio com flags residuais. Atributos
efetivos, associações e identidade de ocorrências seguem em aberto.

### A09.8 — Inventário para pareamento de checkpoints

O comparador disponibiliza `--inventory` e uma janela nativa opcional.
Lista argumentos do produtor, sequência, duelo, projeções de estado e
lacunas de leitura, além dos limites C# com contexto e escolha pendente.
Não escolhe pares por igualdade de estado nem atribui causalidade a comandos.
A validação integral do JSONL continua obrigatória. Fixture sintética cobre
lacuna, restauração por baseline, janela, limites C# e rodapé inválido.
CI pendente; primeiro pareamento real e atributos/decisões equivalentes
continuam em aberto. [Uso](../architecture/duel-differential-policy.md#inspeção-antes-de-parear).

### A09.9 — Identidade dos blocos de atributos de combate

SQLite cumulativo v7, SHA256 a210880f69a0997492d81dd00e405e1e306d6cc4201f4948d7b8855e4236d379,
quick_check ok, fingerprint db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de.
Assembly 005B7C50–005B7CCD escolhe bloco atacante pelo bit 0 do seletor,
lado alvo pelo bit 1 e slots por shifts 8/11 &7. 005B7CFF–005B7D53
codifica lado e slot nos quatro bits baixos do descritor, defesa em bit 5,
e índice em 12 bits. 005B7D7A–005B7D9C zera índice do bloco alvo em ataque
direto (bit 2). 005B81D3–005B8206 grava ATK/DEF com clamp zero.
O inventário A09.8 usa essa projeção para correlacionar cada ator com o slot
físico observado, inclusive cartas de mesmo índice; não inferir ocorrência
quando índice/pose/descritor discordam ou falta sample. O campo occurrenceWord
é uma leitura nativa, não identidade C# mapeada. Testes sintéticos novos;
CI pendente. A captura Sogen anterior comprova utilidade dos valores, não
valida a nova correlação. Atributos de confronto não são necessariamente
atributos gerais do campo; comparação diferencial de atributos aguarda
checkpoint C# no estágio de cálculo equivalente. Nenhuma coleta nova pedida.

### A09.10 — Atributos efetivos na execução C#

Resultados de comando incluem `BattleCalculationObservation`, projetado na
exportação existente App/Lab. Reutiliza os mesmos valores de EquipmentStats
com bônus específico de confronto e guarda ambas as dimensões antes da
remoção; ataque direto reutiliza o cálculo que produz dano. Com resposta
pendente ou defensor oculto, o registro só aparece no comando que calcula
após passe/revelação; cancelamentos não criam amostra. Preserva a ordem e
os mapeamentos existentes, sem adicionar 0x31 hipotético. Testes de
infraestrutura cobrem identidade/slot, gate imediato/atrasado, direto,
alvo revelado e oculto, resposta e cancelamento. CI pendente; falta
comparador de atributos com pareamento explícito e primeiro cenário real.
[Contrato](../architecture/duel-differential-policy.md#observações-c-no-cálculo-de-batalha).

<a id="a10"></a>

## A10 — API de cartas por classes e passos genéricos

Decisão do mantenedor (28/11/2026): deve ser simples criar uma carta nova,
inclusive pelo próprio mantenedor, sem acrescentar casos em `if` por toda a
engine. Cada carta com efeito é uma classe em `Joey.Cards/Cards/<Tipo>/`
marcada com `[CardId]`; ganchos virtuais devolvem `EffectStep`s genéricos
(sequência lida como o texto do DAT) que o Core executa como comandos da
fila. Carta sem efeito usa a classe base. Escolhas do jogador pausam no
passo e retomam depois (sem estados `Pending*` novos). Família repetida vira
base com parâmetro. Guia: [card-api.md](../architecture/card-api.md).

### A10.1 — Piloto: buscadores ao ir para o cemitério (28/11/2026)

`Joey.Cards` organizado em `Api/`, `Cards/Monsters/` e `Data/`. API mínima:
`CardBehavior`/`MonsterCard`/`EffectMonster`, `EffectContext`, `EffectStep`
(`SearchDeckToHand`), `CardInfo` e `CardRegistry` por `[CardId]`. Sangan e
Witch of the Black Forest viraram classes; `CardSelectionRules.OnFieldToGraveyardFilter`
(switch por ID) foi removido. A seleção pendente recebe o predicado da carta
(`PendingCardSelection.Predicate`/`Accepts`, filtro `CardEffect`) e segue pelo
mesmo produtor de UI/CPU. Passo não suportado falha explicitamente.

Validação: suíte ativa 51606 checks, 0 falhas (busca do Sangan exercitada em
`ActionQueueRemovalChecks`); `scripts/alpha_smoke.sh 1 60`: 60/60, 1479 ataques
(o deck do Alpha não contém as duas cartas). Próximo: fechar C12 e iniciar
armadilhas (C06) com ganchos `OnActivate` e passos `Destroy`/`ApplyModifier`.

### A10.2 — Armadilhas normais por classe (28/11/2026)

Ganchos `CanActivate`/`OnActivate`, base `TrapCard`, `BoardView` somente
leitura no contexto e passos `Draw`, `GainLifePoints`, `SkipNextDrawPhase`,
`ChangePosition`. No Core, `ActivateCardCommand` paga a carta (`SendToGraveyard`)
e só depois traduz os passos em comandos (`CommandPlan`, ex-`EffectContext`
do Core, renomeado para não colidir com a API). Jar of Greed e Gift of the
Mystical Elf saíram dos caminhos de magia com ID; Time Seal e Windstorm of
Etaqua são novas. App e CPU usam o produtor de magia fixa existente. As
quatro entraram no deck do Alpha no lugar de quatro cópias de monstros
normais. Manifesto: as quatro Partial (tempo restrito à própria Main Phase).

Validação: `CardActivationChecks` (infraestrutura: turno do Set, pagamento
antes do efeito, um caso por passo); suíte ativa 51612 checks, 0 falhas;
`scripts/alpha_smoke.sh 1 60`: 60/60, 1322 ataques (deck mudou), 259
ativações por classe em 58 duelos. Próximo: respostas no turno do oponente
(janela de resposta genérica) e passos `Destroy`/`Damage` com escolha.

### A10.3 — Respostas a ataque por classe (28/11/2026)

Base `AttackResponseTrap` (só em resposta à declaração de ataque do oponente),
`AttackView` com ATK/DEF atuais, `FieldMonster` com valores efetivos e passo
`ChangeStats` (`ApplyStatChangeCommand` → `StatModifier`). A janela de ataque
existente passa a listar armadilhas de classe; a resposta reaproveita o
pagamento das armadilhas de ataque e, em vez de anular, roda os passos e
emite `ContinueAttackCommand`, que replaneja e resolve o combate com os
valores do momento. Enchanted Javelin e Mask of Weakness (Done) entraram no
Alpha no lugar de Hinotama e Sparks.

Validação: `CardActivationChecks` (resposta após pagamento e ataque direto
continua; combate usa o ATK reduzido; passar mantém a armadilha setada);
suíte ativa 51615 checks, 0 falhas; `scripts/alpha_smoke.sh 1 60`: 60/60,
1456 ataques. Próximo: respostas a invocação e a dano, e passos com escolha.

### A10.4 — Janela genérica de resposta a eventos (28/11/2026)

Contrato a partir da lista nativa dos 35 eventos do prompt de ativação
([evidência](../research/native-activation-prompt-events-2026-11-28.md)).
API: `DuelEventKind` (por ora `DamageTaken`), `DuelEventView`, base
`EventResponseTrap` (`RespondsTo`/`OnEvent`), passo `Damage`, cemitérios no
`BoardView`. Core: `OfferEventResponses` após cada `DamageCommand` (exceto dano
conjunto adiado) pergunta, pela decisão da fila (`EffectDecisionKind.ActivateCard`),
a cada dono de armadilha elegível, em ordem de lado e slot; no sim paga
(`SendToGraveyard`, aceito por `IsRespondingCard`) e roda os passos, e segue para
a próxima. App mostra o texto do dlg 0xCC; CPU aceita. Attack and Receive e
Numinous Healer (Done) entraram no Alpha no lugar de Red Medicine e Dian Keto.

Validação: `CardActivationChecks` (dano pergunta, sim paga e aplica, não mantém
setada, cópia adicional no cemitério soma); suíte ativa 51618 checks, 0 falhas;
`scripts/alpha_smoke.sh 1 60`: 60/60, 1442 ataques; log temporário em 20 seeds:
48 respostas, dos dois lados. Limitações: sem correntes; ordem de pergunta e
supressão do prompt não comparadas com o original (próxima coleta: Frida em
`FUN_0040BE00` sob Proton). Próximo: eventos de invocação e cemitério e passos
com escolha.

### A10.5 — Escolhas com pausa e evento monstro → cemitério (28/11/2026)

Passos `ChooseMonster` (pausa) e `Destroy`; evento `MonsterSentToGraveyard`
(0xCB). `RunSteps` executa os passos da carta mantendo o enumerador: uma
escolha abre `PendingCardChoice` (bloqueia outras ações) e a resposta
(`TrySubmitCardChoice` → `ResolveCardChoiceCommand`) retoma o mesmo efeito;
`Destroy` roda isolado para que os vínculos sigam o monstro. Eventos agora são
registrados pelo estado (`RaiseEvent`) e oferecidos pelo executor depois de cada
comando (`OfferRaisedEvents`), incluindo o dano. App: destaque azul e clique da
seleção de alvo existente, legenda com o nome da carta. CPU: maior preferência
dada pela carta. Michizure (Done) entrou no Alpha no lugar de um Mystical Elf.

Validação: `CardActivationChecks` (pausa com opções e bloqueio, só opção listada
admitida, retomada destrói o escolhido); suíte ativa 51621 checks, 0 falhas;
`scripts/alpha_smoke.sh 1 60`: 60/60, 1277 ataques; log temporário em 20 seeds:
23 respostas da Michizure, 23 escolhas. Próximo: absorver `queuedDeckSearches`
e `queuedEffectDecisions` pelos passos com pausa; eventos de invocação.

### A10.6 — Eventos de invocação e Set (28/11/2026)

Eventos `MonsterSummoned` (Normal, Flip e Special; 0xA9–0xAE) e `MonsterSet`
(0xAF/0xB0), registrados nos pontos de conclusão já existentes. `DuelEventView`
passou a usar propriedades nomeadas (`Amount`, `ByBattle`, `SpecialSummon`,
`Card`, `Monster`). Passos `FlipFaceUpAttack` (`RevealFaceUpAttackCommand`, sem
FLIP) e `DestroyInHandAndDeck` (envios do maior índice para o menor e
embaralhamento); o envio Deck → cemitério aceita qualquer ocorrência fora das
reservas de moer e de Jar #2. Shadow of Eyes (Done) e Chain Destruction
(Partial: só invocações do oponente) entraram no Alpha no lugar de Upstart
Goblin e um Axe Raider.

Decisão: `queuedDeckSearches`/`queuedEffectDecisions` serão esvaziadas ao migrar
cada monstro com efeito ao ir para o cemitério para classes (política de migrar
ao tocar), em vez de uma refatoração única dos 16 pontos de retomada.

Validação: `CardActivationChecks` (Set e invocação perguntam; revelação em
ataque; cópias vão ao cemitério e a invocada fica); suíte ativa 51625 checks,
0 falhas; `scripts/alpha_smoke.sh 1 60`: 60/60, 1159 ataques; log temporário em
20 seeds: 20 Shadow of Eyes, 25 Chain Destruction, além das demais respostas.

### A10.7 — Recrutadores de batalha como classes (28/11/2026)

`CardInfo.Attribute` (`CardAttribute`), passo `RecruitFromDeck` e base
`BattleRecruiter(atributo)` com seis classes de uma linha (Mystic Tomato, Giant
Rat, Shining Angel, UFO Turtle, Mother Grizzly, Flying Kamakiri #1). Removido o
`switch` por ID `CardSelectionRules.BattleRecruitAttribute`; a seleção Deck → campo
recebe o predicado da carta pelo mesmo produtor de UI/CPU. Todas as revalidações
de seleção usam `PendingCardSelection.Accepts` (igual ao filtro antigo quando o
pedido não vem de classe). A fumaça pegou uma revalidação esquecida no produtor
de seleção de campo (17 duelos travados); o caso `A10 recruit` em
`CardActivationChecks` cobre esse caminho no CI. Mystic Tomato entrou no Alpha no
lugar de Hoshiningen.

Validação: suíte ativa 51628 checks, 0 falhas; `scripts/alpha_smoke.sh 1 60`:
60/60. As filas auxiliares continuam: esta fatia trocou a origem das regras
(classe em vez de ID), não a coreografia das retomadas.

### A10.8 — Tipo de monstro e revelação no lugar (29/11/2026)

`CardInfo.Kind` (`MonsterKind`) lido de `monster-subtypes.json` por
`MonsterSubtypeCatalog` (o antigo catálogo de Normais virou atalho). Passo
`RevealFaceUp` (face-up mantendo a posição, sem FLIP, com o evento de mudança
de posição para a apresentação). Ceasefire e Kunai with Chain (Partial)
entraram no Alpha no lugar de Pot of Greed e de um Magician of Faith.

Validação: `CardActivationChecks` (revelação no lugar e contagem por tipo; duas
escolhas em sequência); suíte ativa 51632 checks, 0 falhas;
`scripts/alpha_smoke.sh 1 60`: 60/60, 960 ataques, 92 escolhas da CPU admitidas.

### A10.9 — Armadilhas normais no turno do oponente (29/11/2026)

A janela de eventos também oferece `TrapCard` comuns (`OffersOnEvent`): só ao
jogador que não está no turno e quando `CanActivate` é verdadeiro; no sim roda
`OnActivate`. No próprio turno continuam ativadas por clique. Jar of Greed,
Gift of the Mystical Elf, Time Seal, Windstorm of Etaqua e Ceasefire passaram
a Done; Kunai with Chain segue Partial (interpretação do texto).

Validação: `CardActivationChecks` (oferecida no turno do oponente e roda os
passos; não oferecida nas próprias ações); suíte ativa 51634 checks, 0 falhas;
`scripts/alpha_smoke.sh 1 60`: 60/60; log temporário em 15 seeds: todas as 11
armadilhas de classe ativadas no turno do oponente. Limitações: sem oferta na
declaração de ataque nem correntes; quem é perguntado primeiro não foi
comparado com o original.

### A10.10 — Armadilhas normais na declaração de ataque (29/11/2026)

A janela de ataque lista também `TrapCard` comuns cujo `CanActivate` vale; no
sim pagam, rodam `OnActivate` e o ataque é replanejado (pode parar, como com o
Windstorm). CPU prefere armadilhas que param o ataque, depois respostas de
ataque, depois as demais. Evidência estática nova: eventos do prompt são
entradas da fila nativa (`FUN_005B9170`); hipóteses de quem é perguntado,
ordem e supressão listadas em [native-activation-prompt-events](../research/native-activation-prompt-events-2026-11-28.md).

Validação: `CardActivationChecks` (oferecida na janela de ataque; passos e
replanejamento); suíte ativa 51636 checks, 0 falhas; `scripts/alpha_smoke.sh 1 60`: 60/60.

### A10.11 — Armadilhas antes da troca de fase do oponente (29/11/2026)

Textos nativos 0xFB ("Your opponent is about to end his turn.") e 0x110 ("Your
opponent's Battle Phase will soon end."), achados por busca de texto constante
na tabela de diálogos. `OfferPhaseTrapsCommand(lado, comando)` pergunta ao outro
jogador antes de `EndTurnCommand` e do fim da Battle Phase e só então enfileira
a mudança. Os fixtures de turno respondem "não" a esses prompts. Produtor no
assembly ainda não identificado (coleta de memória).

Validação: `CardActivationChecks` (perguntado antes do fim do turno e da Battle
Phase do oponente; efeito antes da troca); suíte ativa 51641 checks, 0 falhas;
`scripts/alpha_smoke.sh 1 60`: 60/60.

### A10.12 — Escolha genérica no deck e no cemitério (29/11/2026)

Passo `ChooseFromZone` (mín./máx., preferência da CPU) e passos `AddToHand` e
`Banish` sobre `ZoneCard`. A escolha abre a janela de seleção existente com
destino `Effect`; o App reaproveita cliques múltiplos, Done e Skip e envia por
`TrySubmitZoneChoice` (`ResolveZoneChoiceCommand`), que retoma o efeito da carta.
Antes de uma escolha por índice, comandos já planejados são executados para não
deslocar a zona. Backup Soldier e Skull Lair (Done) entraram no Alpha no lugar
de um Battle Ox e do La Jinn.

Validação: `CardActivationChecks` (filtro da lista, picks à mão, duas escolhas
com banimento e destruição); suíte ativa 51649 checks, 0 falhas;
`scripts/alpha_smoke.sh 1 60`: 60/60, 1028 ataques; log temporário: 27 escolhas
do Backup Soldier e 63 do Skull Lair pela CPU. Próximo: migrar Spear Cretin,
recrutador de mesmo nome e buscador de ritual para esse passo e retirar as
filas auxiliares do C12.

### A10.13 — Gatilhos de cemitério pelo evento; fila antiga sem buscas/recrutamentos (29/11/2026)

O evento `MonsterSentToGraveyard` agora roda o `OnSentToGraveyard` da própria
carta (antes das respostas de armadilha) pelos passos genéricos. Sangan e Witch
(`DeckSearcher`), os recrutadores por atributo e os de mesmo nome (classes novas
Nimble Momonga e Giant Germ, `SameNameRecruiter`) usam `ChooseFromDeck`,
`AddToHand`, `SpecialSummon` e `ShuffleDeck`. Removidos do Core: os passos
`SearchDeckToHand`/`RecruitFromDeck`, `BattleSameNameRecruiter`/`BattleSameNameLifeChange`
(LP alterado direto na remoção), a abertura de buscas/recrutamentos pela
`queuedDeckSearches`, o efeito de LP planejado no combate e todo o caminho
`TryQueueDeckRecruitment`/`ResolveDeckRecruitmentCommand`. O console responde
escolhas de zona por `select-hand INDEX...|decline`.

Mudança de comportamento: o monstro recrutado vai para o primeiro slot livre (o
fluxo antigo permitia escolher o slot). Validação: suíte ativa 51649 checks,
0 falhas (testes de console e fila adaptados à escolha de zona);
`scripts/alpha_smoke.sh 1 60`: 60/60, 1028 ataques (igual ao estado anterior).
Restam na fila antiga: Spear Cretin, busca de ritual, Revival Jam e a compra do
Skelengel com a fila bloqueada.

### A10.14 — Spear Cretin e buscadores de ritual; fila de buscas apagada (29/11/2026)

Gancho `OnSummoned` (evento `MonsterSummoned`), `ctx.WasFlipped`, opções
`ExcludeSource`/`OffersFaceDownDefense` na escolha de zona e `CardInfo`
`IsRitualSpell`/`IsRitualMonster` (catálogo de vínculos do EXE) e
`CanBeSpecialSummoned`. Spear Cretin, Sonic Bird e Senju viraram classes.
Apagados: `queuedDeckSearches` e seu abridor, os produtores
`QueueSpearCretinRevival`/`QueueRitualSummonSearch`, `OnNormalOrFlipSummon`,
o reconhecimento de revivência do Spear Cretin e toda a seleção pós-remoção em
batalha (`OpenBattleRecruitmentCommand` e estados). Console: `select-hand ... set`.

Validação: suíte ativa 51655 checks, 0 falhas (teste de console do Spear Cretin
reescrito; caso novo de gatilho de invocação); `scripts/alpha_smoke.sh 1 60`:
60/60, 1028 ataques. Resta `queuedEffectDecisions` (Revival Jam e compra do
Skelengel com a fila bloqueada).

### A10.15 — Revival Jam como classe; fila de decisões apagada; C12 fecha (29/11/2026)

Passos `OfferToPayLifePoints` (pausa com decisão da fila; não oferecido se o
pagamento zera os LP; aceitar paga) e `ReviveAtNextStandby` (agenda a revivência
do Standby existente). Revival Jam (1405) virou classe; a CPU aceita o pagamento.
O pedido antigo era enfileirado sem respondedor (a CPU ficava bloqueada) e foi
apagado com `queuedEffectDecisions`, `PendingEffectDecision`, `BeginNextEffectDecision`
e o abridor `BeginNextQueuedDeckSearch` com todas as chamadas. Skelengel sempre
usa a decisão de compra da fila (o ramo "fila bloqueada" foi removido).

Validação: suíte ativa 51659 checks, 0 falhas (caso novo: pagar agenda a
revivência, recusar não paga); `scripts/alpha_smoke.sh 1 60`: 60/60, 1028 ataques.
Limitação: a trava "não muda de posição no turno da revivência" não está modelada.

### A10.16 — Gancho `OnFlip`: 11 FLIPs como classes (29/11/2026)

Base `FlipMonster` (`OnFlip` + dica `CpuWantsToFlip`). Caminho único: na Flip
Summon, a janela de resposta à invocação vem primeiro e depois os passos; no
ataque, `RunBattleFlipCommand` roda os passos depois do dano e só então a
remoção de batalha termina (o defensor movido pelo próprio efeito não é removido
de novo). Passos novos: `Confirm` (decisão "Activate the effect of %s?", dlg
0xFA, tipo `OptionalEffect`), `ReturnToHand`, `LoseLifePoints`; `BoardView`
ganhou Spell/Traps, LP e tamanho das mãos; `CardInfo.IsSpell/IsTrap`. O console
responde escolhas de monstro por `select-flip SIDE SLOT`.

Classes: Man-Eater Bug, Hane-Hane, Bite Shoes, 4-Starred Ladybug of Doom,
Magician of Faith, Mask of Darkness (`GraveyardRecoverer`), Skelengel, Princess
of Tsurugi, Slate Warrior (o −500 de quem o destrói continua no Core),
The Immortal of Thunder (incluindo a perda de 5000 LP no cemitério) e Bubonic
Vermin. Saíram do despacho por ID, da heurística da CPU e da perda de LP do Core.

Validação: suíte ativa 51635 checks (testes de console de FLIP reescritos para o
comportamento observável; retirado o caso que injetava Royal Command no meio da
resolução; caso novo de FLIP por ataque); `scripts/alpha_smoke.sh 1 60`: 60/60,
1043 ataques. Os ramos antigos desses IDs ficaram inalcançáveis e saem na fatia
seguinte, junto com os 10 FLIPs restantes.

### A10.17 — Todos os FLIPs como classes; maquinário antigo de FLIP apagado (29/11/2026)

Os 10 FLIPs restantes (Penguin Soldier, Morphing Jar, Morphing Jar #2, Needle
Worm, Hiro's Shadow Scout, Greenkappa, Tornado Bird, Lady Assailant of Flames,
Fire Sorcerer, Dark-Eyes Illusionist), Invitation to a Dark Sleep, Dream Clown
(`OnChangedToDefense`, evento 0xB2) e as propriedades de ataque direto e de
penalidade em batalha (Mystic Lamp e família, Alligator's Sword Dragon, Zombyra,
Slate Warrior) viraram classes. A escolha de carta ficou genérica: monstro ou
Magia/Armadilha do campo, opcional ("Done"/`select-flip decline`). Passos novos
de zona planejados na hora de rodar: `MillDeck`, `DiscardHand`, `BanishTopOfDeck`,
`BanishRandomFromHand`, `DrawAndDiscard`, `ReturnToDeck`, `ExcavateUntilMonsters`,
e `PreventAttack` (modifier com duração explícita).

Apagados: `FlipEffectRules`/`DemoFlipEffect`, `PendingFlipTarget`,
`PendingFlipSpellTrapTargets`, `DemoQueuedMonsterFlipTargets`,
`DemoQueuedFlipSpellTrapPair`, `FlipSpellTrapSelectionRules`, `FlipBanishBurnRules`,
`ImmortalThunderRules`, `MonsterPositionEffectRules`, `TargetModifierEffects`,
`DirectAttackRules`, o recrutamento de mesmo nome e a recuperação do cemitério
antigos, os fluxos de baralho/Jar/Jar #2/banish-burn, 15 comandos de FLIP, o
tipo de decisão `DrawOneOnFlip`, a UI e a CPU antigas de FLIP e o
`select-st-pair`/`select-recruit` do console. Todo FLIP agora tem rota de batalha.

Validação: suíte ativa 51447 checks, 0 falhas (testes de console reescritos;
aposentados 3 arquivos históricos por carta: `ActionQueueFlipChecks`,
`QueuedFlipDeckFlowChecks`, `QueuedFlipBanishBurnChecks`; casos novos de passos
de zona); `scripts/alpha_smoke.sh 1 60`: 60/60, 1039 ataques.

Limitações: empate por baralho vazio simultâneo do Morphing Jar não é mais
detectado (quem compra primeiro perde); destruir/devolver uma Magia isolada não
faz a cascata do Destiny Board; um Royal Command ativado no meio de uma escolha
já aberta não a cancela; banish face-down da Lady Assailant não é modelado.


### A10.18 — Base `SpellCard`; magias de compra e LP como classes (29/11/2026)

Magia normal por classe: ativada da mão (com zona livre) ou Setada na Main Phase
do dono, vai ao cemitério e roda `OnActivate`; dica `CpuWantsToActivate`. Passo
`SimultaneousDamage` (empate se os dois chegam a 0). Classes: Pot of Greed,
Upstart Goblin, Sparks, Raimei, Hinotama, Final Flame, Ookazi, Blue/Red Medicine,
Goblin's Secret Remedy, Soul of the Pure, Dian Keto, Rain of Mercy, Tremendous
Fire. Validação: suíte 51447 checks; fumaça 60/60. Pendente: apagar
`LifePointSpellRules`/`FixedSpellEffects` e o executor antigo (agora
inalcançáveis para esses IDs); Card Destruction segue no caminho antigo.

## A11 — Replays `.ydr` do original como gabarito

Proposta do mantenedor (29/11/2026). O `.ydr` ([estrutura](../29-replay-ydr.md))
guarda os decks e uma lista de registros de 8 bytes. É o mesmo formato que a
fila nativa grava em `005B9170` (opcode + 3 argumentos). Nos sorteios (opcode
0x60) o registro já leva o resultado do `rand()`. Um replay do original
contém, então, decks, decisões e aleatoriedade.

Objetivo: um importador headless, sem tocador visual, que:
1. lê o `.ydr`;
2. monta o estado inicial com os mesmos decks;
3. traduz cada opcode num comando tipado;
4. executa no Core e compara o estado a cada passo, apontando a primeira
   divergência, como em [duelos diferenciais](../architecture/duel-differential-policy.md).

O custo principal é mapear os opcodes nativos, o que dá para fazer aos poucos:
invocar, atacar, trocar de fase, ativar e responder. Dependência: as janelas
de resposta no formato final (C06), para que as decisões do replay tenham
onde entrar. Status: `Planejado`, depois da unificação das janelas.

### Primeira fatia: `ydr-replay` (02/12/2026)

`Joey.Lab` ganhou `YdrFile` (leitor C#; cabeçalho, 2 decks de 3 grupos, registros de 8 bytes, tamanho fechando
exato) e `YdrReplayRunner`. Comando: `dotnet run --project src/Joey.Lab -- ydr-replay replay.ydr --dat ../passion/data.dat [--json out] [--max-records N]`;
saída 0 coincide, 1 diverge, 2 entrada inválida, 3 inconclusivo.

- **Abertura:** a ordem dos decks vem da reconstrução estática (seed do cabeçalho, `NativeRng.ShuffleHighMode`, lado inicial primeiro), igual
  a `reconstruct_joey_replay_opening.py`. `DemoDuel.FromOrderedDecks` distribui as 5 primeiras cartas sem embaralhar. O relatório traz `openingSha256`; as duas ordens completas coincidem com a saída do script Python. Antes de cada
  colocação (mesmo fora do escopo mapeado), o executor confere que a carta na mão do C# é o resource ID gravado: primeira verificação em execução da reconstrução, já nos dois lados (lado 0 no #12/#15, lado 1 no #25).
- **Decisões (alimentadas pelo console):** 0x01 (compra do turno), CE (`summon`/`set`), CF Set de S/T, 0x33/0x34 (`attack`),
  0x53/0x54 (`battle begin/end`, hipótese: marcadores de fase), 0x55 (`turn end`, duas vezes se a End Phase ficar pendente).
- **Resultados (só comparados):** 0x61, 0x03, 0x42/0x43, 0x3C, 0x7C e as próprias CE/CF/33/34, contra `ActionTraceProjection`. Desvio,
  decisão rejeitada pelo motor, pergunta sem resposta no replay ou opcode sem mapa encerram a execução.
- **Ignorados (hipóteses, listados em todo relatório):** 0x0D, 0x50–0x52, 0x02, 0xE6, 0x6F, 0x92. Qualquer outro opcode para a execução.
- **Chainlink (`scratch/replays/chainlink-replay.ydr`, 694 registros):** turno 1 inteiro (compra, invocar 756, setar 1141, fim de turno)
  e a compra do turno 2 batem (5 linhas comparadas). Para no #25: CF com flag 1 (ativação face-up
  de Card of Safe Return). Próximo: ativação de Spell, 0x72 e correntes (0x0A/0x0B/0x0E); a trilha de ataque (0x32/0x33/0x30/0x31/0x3C/0x7C)
  só será exercitada em outro replay ou depois da ativação.
- Limites: o replay grava resultados do original, então a concordância cobre apenas o prefixo comparado e não prova a regra
  (ver [duelos diferenciais](../architecture/duel-differential-policy.md)). Teste sintético em `YdrReplayChecks`. Playback visual fica para a fatia seguinte, reaproveitando o tradutor de decisões. **Tempo:** o `.ydr` não guarda
  tempo nenhum. Comparar timing exige rodar o mesmo replay no original (Proton, `scripts/proton_capture.sh` + GDB) com carimbo por comando
  no despacho da fila e medir contra a duração de cada gate no App; dependência da fatia de playback.

### `ydr-replay`: 8 replays, o que mudou no Core e os bloqueios (02/12/2026)

Mantenedor copiou 7 replays para `scratch/replays/`. O executor aceita agora replays em que o primeiro lado é o nativo 1 (lado do motor =
nativo ^ primeiro; o último argumento do 033 também inverte), ativação face-up de Spell da mão (`activate hand`), entrada na Battle Phase
(0x32 → `battle begin`; 0x53 é só o marcador), Flip Summon (0xAD com B=0 e C=0 na Main Phase → `flip SLOT`) e ataque. Perguntas do motor são respondidas pelo replay: janela de ativação (aceita se o
registro 0x72 daquela carta vem logo depois, recusa se não vem), escolha de carta da mão/deck/cemitério (id em E6/DF, ou a chave de 8E:
byte alto = 2×posição no deck serializado+lado nativo, o que distingue cópias), posição de invocação especial (0x70, argumento 3: 1 ataque,
0x100 defesa) e alvo no campo (a única opção, ou o 0x79 que registra a carta removida). Dentro de um bloco de efeito/batalha os opcodes sem
mapa são pulados e contados (`skippedInEffects`); fora dele continuam parando a execução. Ignorados (hipóteses, listados no relatório):
0x0D, 0x50–0x52, 0x02, 0x7F, 0x91, 0x0E, 0xE6, 0x6F, 0x92. `YDR_TRACE=1` mostra cada comando emitido, linhas do motor e efeitos nativos
pulados; `YDR_CARD=id,id` imprime nome e texto. A mão é conferida contra o replay antes de toda colocação (abertura reconstruída bate nos 8).

**Mudanças no Core achadas por replay (evidência: registros):**
- Efeito FLIP de Flip Summon é o elo 1 da corrente e resolve mesmo se a resposta (Torrential Tribute, elo 2) destruiu o monstro antes (esgota-cartas-2 53–65: depois do Torrential, 0x62 manda 5 cartas ao cemitério). O motor descartava o efeito se o monstro saísse do campo; corrigido em `ResolvePosition`.
- Ordem da batalha: o replay tem 031 → 03C → 043 → 07C (chainlink 70–74). O código fazia 043 antes de 03C, contra o contrato A05.8 ("3C antes do
  dano"); corrigido em `QueuePlainBattleOutcome` e o teste A05.8 agora exige o snapshot antes do LP e o LP antes do 07C final. **A apresentação
  do App depende dessa ordem e não foi revista: conferir visualmente um ataque com dano e destruição.**
- O defensor recrutador (Mystic Tomato) também recebe 3C e 07C (chainlink 57–58): a projeção não o exclui mais.
- 043 com argumento 3 = 0 é Life Points pagos (custo); dano continua 1 (exodia 28, esgota-cartas 12). `DamageCommand.Paid`.
- Cartas novas: **Wall of Illusion** (1049; gancho `EffectMonster.OnAttacked`, depois do dano e antes da retirada; `EffectContext.BattleAttacker`;
  exodia 49–59) e **Gravekeeper's Servant** (1063; `CardBehavior.AttackDeckCost`, custo de ataque de descartar do topo do deck).

| Replay | Chegou em (linhas comparadas) | Parou por |
| --- | --- | --- |
| chainlink | **Match 694/694** (143 linhas) | o Appropriate compra 2 do deck vazio: as duas compras `061` são gravadas antes do duelo acabar |
| exodia2 | **Match 1065/1065** (193 linhas) | quarto replay completo; o Kuriboh da mão cancela o dano de batalha |
| esgota-cartas | **Match 951/951** (161 linhas) | sétimo replay completo |
| perdi-por-cartas | **Match 1179/1179** (221 linhas) | segundo replay completo (o fim é o `004` da compra com deck vazio) |
| replaycomrelinquishe | #987 de 1062 (155), inconclusivo | depois do Morphing Jar #2 (#862–927) o motor invoca outros monstros do deck do lado 0 (47 e 1901) e o original invoca 1049 e 1123 (mostra 730, 1049, 1123): a ordem do deck depois da embaralhada com semente (21074) difere; a causa provável é a ordem em que os monstros devolvidos entram no topo antes de embaralhar. As variantes testadas (inverter, ativo primeiro, por slot) não mudaram o resultado |
| esgota-cartas-2 | **Match 601/601** (106 linhas) | sexto replay completo |
| exodia | **Match 1062/1062** (196 linhas) | terceiro replay completo: vitória por Exodia `005` seguida do `004` |
| jam | **Match 1358/1358** (266 linhas) | primeiro replay completo: termina na compra com deck vazio (`061` + `004`) |

**Jam, de #364 a #842 (2026-12-02).** O playback nativo mostrou a ficha no slot 0: o Morphing Jar do slot 0 tinha sido destruído pela Torrential Tribute, mas o motor rejeitava a `DestroyCommand` de um monstro com Equip ligado quando já havia `finishScheduled` (a regra de "ação isolada" agora exige só fila vazia). Achados do original: (1) Jam Breeding Machine não impede o Set de monstro, só invocações (Set não é Summon; `SummonsLocked(lado, fonte, forSet)`); (2) Torrential Tribute responde também a Special Summon (Monster Reborn, #582); (3) a janela de resposta ao dano (Numinous Healer) abre entre `043` e `07C` (`ContinueAfterResponsesCommand`); (4) com efeito de dano depois da batalha (Drill Bug) a ordem é `031`, `03C`, `043`, `072`, `07C`; (5) trocar o Field Spell grava `079(10,1,2)` + `011` antes da nova ativação (ignorados no executor).

**Parasite Paracide e Drill Bug (jam, #842 a #1092).** A carta entra no topo do deck do oponente antes da embaralhada com a semente gravada (só assim o jam a compra em #841); só age quando quem a compra não é o dono original (Drill Bug a coloca no próprio deck e a compra em #680 não dispara nada); sem zona livre ou com invocações travadas (Jam Breeding Machine) ela vai da mão ao cemitério (`072`, `04D`, `079`) e o dano de 1000 não gera `043` (`Damage.Unlogged`). A compra da fase de compra agora oferece o efeito (`OfferDrawnCardEffect` em `TurnDrawCommand`). Drill Bug embaralha o deck inteiro com a Paracide dentro e só depois a leva ao topo.

**Jam fecha em Match.** Cold Wave (1312) entrou (`LockSpellTrapsUntilNextDrawPhase`: trava Set e ativação de Spell/Trap até a próxima Draw Phase de quem a jogou; o original grava `086` dos dois lados e `087` ao levantar), o seletor de alvo de campo passou a preferir o primeiro 079 do replay e não a primeira opção, e a compra com deck vazio mantém a palavra `061` (o replay a grava seguida de `004`).

**Chainlink no original (playback com screenshots, 2026-12-02).** A contagem do deck aparece sob a pilha no canto superior esquerdo (oponente) e inferior direito (jogador). No fim do chainlink a pilha do lado 0 já sumiu antes das compras do Appropriate: o deck dele estava vazio no original também, e a "carta faltando" era só o motor pular a compra. O Appropriate agora compra 2 mesmo com deck vazio (e perde o duelo), como o original.

**Perdi-por-cartas, de #115 a #458 (2026-12-03).** Bait Doll volta ao deck do dono e embaralha depois de resolver (`0060` com semente; entra no topo antes do embaralhar, como a Parasite Paracide). Royal Decree e outros Traps simples agora são oferecidos ao outro jogador depois da compra da Draw Phase (#164–166). Big Shield Gardna (1201) troca de posição depois de atacado. Ordem de batalha com efeito do defensor: `03C`, `043`, efeito, `07C`. Sangan: a carta buscada é nomeada pelo `075` seguinte quando nenhum `0E6/0DF/08E` a nomeia.

**Perdi-por-cartas fecha em Match.** Além do acima: as Effects de End Phase de cartas viradas (Swords of Revealing Light se destrói no fim do 3º turno do oponente) rodam antes do descarte de mão cheia (`079` e depois `08E`), Nimble Momonga faz uma pergunta por cópia (uma `072` e uma `070` por cópia), The Shallow Grave: cada `0DF` vale para o lado do seletor, Equip Spell virada (Magical Labyrinth) ativa-se com `equip set`, o `079` de um Equip ligado ao Tributo é ignorado e a ordem `03C`, `043`, efeito, `07C` vale também para o defensor com efeito `OnAttacked`.

**Exodia fecha em Match.** Reaper of the Cards (83) e Rocket Warrior (1231) entram; Reaper escolhe uma carta Set, destrói a Trap e só mostra e devolve a Spell (o original grava `075` e depois volta a face para baixo). Spellbinding Circle: o jogador escolhe qualquer monstro do oponente (a ativação não nega o ataque se ele não for o atacante) e a carta se destrói junto com o monstro escolhido (vínculo de Equip). Graceful Charity escolhe duas cartas pelas `08E`.

**Exodia2 fecha em Match.** Kuriboh (57) da mão: depois do `03C` o jogador pode descartá-lo (`072`, `0EA`, `08E`) e o dano `043` some; o `07C` segue.

**Esgota-cartas-2 fecha em Match.** Morphing Jar #2 não devolve a si mesma ao deck (ela é destruída pela batalha: `07C` do seu slot, uma invocação por lado) e todo monstro devolvido a um deck entra no topo antes da embaralhada com semente.

**Relinquished, de #598 a #783.** The Fiend Megacyber sem tributo é uma invocação especial inerente: não gera `0CE` e não gasta a Normal Summon do turno (`PlacementObservation.TributeWaived`). Um Equip Spell destruído enquanto espera na corrente não faz nada (Mystical Space Typhoon responde ao Snatch Steal e o controle não muda).

**Graverobber (1091) é um Trap na DAT** (classe 21), ativado do campo Set na Main Phase: pega uma Spell do cemitério do oponente para a mão (`0DF`), ela é jogada (`0CF`+`072`) e depois vem o dano de 2000 (`073`, `043`). Morphing Jar #2 só conta os monstros de Level 4 ou menos devolvidos, e a retirada continua até achar essa quantidade de monstros invocáveis (os de Level alto são descartados e não contam).

**Esgota-cartas fecha em Match.** Três regras do original: (1) um FLIP escolhe seus alvos na declaração, antes da janela de resposta (Tornado Bird: dois `008`, depois a Chain Destruction tira um deles e só o outro volta); a janela só abre depois das escolhas (`OfferRaisedEventsCommand` segura os eventos levantados); (2) os monstros de um mesmo wipe vão ao cemitério juntos e seus gatilhos formam uma corrente, oferecida quando o wipe termina, com o último resolvendo primeiro (Witch é o link 1 e Sangan o link 2, que escolhe antes); (3) um gatilho termina por inteiro, escolha incluída, antes de o próximo começar (a escolha de carta é legada e não segura a fila).

DNA Surgery: o mantenedor informa que o jogo tem um seletor de Tipo real, com ícones de Tipo; fica para depois.

**Crush Card no original (screenshots do playback, relinquished 268 e 282):** cada carta checada da mão do oponente aparece face-up, ampliada e com moldura, uma por vez, com o texto no painel esquerdo (a Change of Heart na ativação; a Witch of the Black Forest na compra). O motor agora emite `RevealHandCardCommand` por carta (a de ativação, na ordem da mão, e a de cada compra vigiada) e o evento `HandCardRevealed(lado, índice, carta)`; **o App ainda não anima a revelação**.

Crush Card (660), Solemn Judgment (1028) e Gryphon Wing (1062) saíram do relinquished (#282 → #598); uma ativação de carta Set gravada como `0x91`+`0E`+`0x72` que o motor não perguntou vira `activate set SLOT`. Cartas desta rodada: Solemn Wishes passou a ser oferecida depois da compra do oponente na Draw Phase (pagamento de 500 a cada compra própria depois de virada), Bait Doll (parcial), Giant Germ/Nimble Momonga com perguntas por cópia. Faltam nomeadas pelos replays: Crush Card (660), Parasite Paracide (762) e Drill Bug (1328), DNA Surgery (1145). O alvo `0x08` é `(lado, slot×256 + tipo)` com tipo 0 monstro, 5 Spell/Trap, 10 campo.

**Revival Jam: declaração e pagamento são duas perguntas (correção do mantenedor).** Em #601 o jogador declarou (072) e não pagou: deck de Time Machine, a ideia é a carta devolver o Jam sem custo, mas pagar antes também é possível. O motor agora pergunta a declaração na destruição (`Confirm`) e o pagamento só quando a declaração resolve, depois da janela de resposta e se o Jam ainda está no cemitério (`PayLifePointsForRevival`). O chainlink foi de #605 a #691 de 694 com isso.

**Revival Jam: pagamento na resolução, não na declaração.** No chainlink o pagamento `043 1000 (última palavra 0)` vem logo depois do `072` quando ninguém responde (#415–416), e não vem quando a Time Machine devolve o Jam primeiro (#377–393, #510–526, #564–579): a declaração resolve depois da janela e o efeito falha se o monstro já saiu do cemitério. O motor pagava ao aceitar; agora a pergunta continua na destruição, mas o pagamento e o agendamento do revival rodam depois da janela de resposta (`ResolveDeclaredRevivals`). O executor também escolhe, numa janela com várias armadilhas, a que o replay ativa (0x72) e cada ativação responde uma pergunta só.

**Ground Collapse (1320).** Correção do mantenedor: o jogador não escolhe as zonas; elas saem na mesma ordem de prioridade das invocações (chainlink 444–451: zonas 0 e 1 do oponente). `BlockFreeMonsterZones(lado, 2)` bloqueia as duas primeiras zonas livres do oponente enquanto a carta estiver face-up; `DemoDuel.ZoneBlocked/ZoneFree` entram em todas as buscas de zona livre (invocações, tokens, controle, revival, ritual). Desconhecido: o comportamento com 4 ou 5 monstros do oponente (aqui exige 2 zonas livres para ativar). O seletor de zonas e o `UseZoneChooser` foram removidos.

**Embaralhar o campo (0xAE).** Depois do Cyber Jar o original grava `0xAE (semente, 0, máscara)` para o lado que ficou com 2 ou mais monstros virados: a máscara tem um bit por zona (3 = zonas 0 e 1, 5, 7, 15) e a semente alimenta o mesmo embaralhamento do gerador MSVC. Conferido no chainlink 189: o Jar (zona 0) e o Jam (zona 1) trocam, e o Jam fica na zona 0 como no screenshot. O mantenedor observou que o jogo embaralha os monstros em Set depois de Special Summon virado para baixo. Core: `ShuffleFieldCommand` (só com 2 ou mais monstros virados), usado pelo Cyber Jar e pelo Morphing Jar #2 (esse sem AE nos replays, onde só havia um monstro virado por lado). O pagamento de PV do Revival Jam e das magias de mão passa a sair como `043` com última palavra 0.

**Mudança de posição está gravada: é o `0x7F (slot, 0, 1)` (correção do relato anterior, 02/12).** O original só reproduz o que está no replay, então a mudança tinha que estar lá. Screenshots do playback (chainlink) mostram o Alpha do oponente (slot 0) deitado até #297 e em pé a partir de #303, e o Morphing Jar do mantenedor (slot 1) em pé em #283 e deitado em #320; os registros no meio são `0x7F 0 0 1` (lado 0, #297) e `0x7F 1 0 1` (lado 1, #308). Ou seja, `0x7F (A, 0, 1)` troca a posição do monstro do slot A do dono (Ataque ↔ Defesa), seguido de `0E (A, 17, 1)`; o `0x7F (A, 1, 1)` que segue um `E6` é o Flip Summon. Eu tinha tratado os `0x7F` como marcadores de espera e depois inferido a mudança pelos ataques seguintes; o executor agora mapeia o `0x7F` para `position SLOT attack|defense` (alterna). Nada é inferido; a tentativa de inferência foi removida.

Cartas feitas por pedido dos replays (02/12): Cyber Jar, Lightforce Sword (volta no Standby do 4º turno do oponente contando o da ativação: ativada em #171, volta em #305) e Spellbinding Circle (parcial). Novos mapeamentos: posição de Special Summon por decisão (0x70, 1 Ataque / 0x100 Defesa virada), pagamento de Revival Jam (043 com palavra final 0), descarte do End Phase (08E com a chave), Special Summon da mão banindo do cemitério (E6 carta,0,5 + 08E ×2 + 070), efeitos do End Phase (08B/079 depois do 055). As três paradas de posição acima não são regra: o monstro em Defesa que ataca é pulado como comportamento do original.

Novos mapeamentos do executor (02/12): tributo (0x57 slot → `summon … tributos`, 0x95 ignorado), Flip Summon por `E6 (carta,0,3)` ou `AD (carta,0,0)`, Spell de campo da mão (CF slot 10), alvo de troca de controle (0x83: slot×256+lado), posição de Special Summon ligada ao 0x70 pela segunda palavra do DF, tributos no CE da projeção (as palavras do CE são as mesmas). Core: um monstro FLIP atacado registra 03C antes do dano e do FLIP (`SnapshotBattleRemovalCommand.RecordOnly`) e sai do campo depois (`DetachBattleRemovalCommand`), e o 07C ainda é registrado quando o próprio FLIP o tirou do campo (Morphing Jar #2).

**Embaralhadas (decifradas):** o 0xC6 é o embaralhamento da mão e o 0x60 o do deck; o primeiro argumento de cada um é a semente (15 bits) do gerador MSVC (`NativeRng`, passada para trás: a mesma do embaralhamento da abertura). Conferido nos dois casos de mão (Sinister Serpent, Wall of Illusion) e confirmado pelos replays avançarem (exodia2 de #151 a #452). O jogador observou: toda carta que volta à mão embaralha a mão (com efeito visual), e cartas que viram Set embaralham as Set do campo (Morphing Jar; ainda não implementado). Core: `ShuffleHandCommand` depois de `ReturnToHand` (campo→mão) e de `MoveToHand` (cemitério→mão; do deck, depois do embaralhamento do deck) e `DemoDuel.ShuffleLikeNative`; o evento `HandShuffled` existe, **o App ainda não anima o embaralhamento da mão**. O executor entrega as sementes gravadas ao motor.

Sorteios: o executor injeta no motor o descarte aleatório gravado (Delinquent Duo: a chave 8E do primeiro registro vira o índice da mão, via `DemoDuel.UseEffectRandom`); isso fez o relinquished passar do #76 ao #119. Embaralhadas de efeito (recrutadores) ainda usam o RNG do motor: o 0x60 que as segue (`17226`) não está decodificado, e uma diferença de mão depois delas sai como inconclusiva, não como divergência. Swords of Revealing Light (347) foi implementada por causa do relinquished (#76).

Resumo: até 164 registros e 30 linhas comparadas por replay. A concordância cobre só o que foi comparado; opcodes pulados dentro de blocos
aparecem como `skippedInEffects` e o resumo imprime o total. Validação: build, 51367 checks, 60/60 duelos do `alpha_smoke.sh` (964 ataques,
linha de base 962), testes Python de replay/trace.

**Replay no original (02/12/2026):** `scripts/native_replay_play.py` toca um `.ydr` no Replay Mode do jogo original (Proton) e grava, por comando, o instante em que ele chega à cabeça da fila; `scripts/native_replay_timing.py` resume por opcode. Primeiro resultado: ordem idêntica à do `.ydr` e medianas por opcode (compra 400 ms, início de turno 2134 ms, fase 566 ms, ataque 1099 ms…), em [native-replay-playback-timing.md](../research/native-replay-playback-timing.md). É a base para comparar o tempo do App; falta cruzar com as durações dos gates.

Próximos passos: (1) decodificar o 0x60 e reproduzir as embaralhadas do original (hoje só o descarte aleatório é injetado); (2) Cyber Jar e demais cartas que o replay nomeia
(`YDR_TRACE=1` lista os 0x72 pulados); (3) janela de armadilha contínua após compra; (4) 0xC6/ordem da mão; (5) playback no App e tempo
(o `.ydr` não guarda tempo; exige captura do original com carimbo por comando).

### Battle Phase só com atacante (02/12/2026)

`DemoDuel.CanBeginBattle` exige ao menos um monstro do jogador da vez que possa declarar ataque
(face-up, em Ataque, sem trava de carta, custo pagável: `MayAttackInBattle`). A Main Phase 2 só se alcança
saindo da Battle Phase, então sem atacante nenhuma das duas é oferecida (botões, CPU e console). Regra
pedida pelo mantenedor; a evidência nativa do gate do botão ainda não foi extraída (conferir no replay).
O teste do CPU passou a dar um atacante ao lado 1 e o de equipamento em batalha usa um defensor que
não é Gearfried (1351 destrói o equipamento).

Relato 03/12/2026 (tempo × original): o harness `scripts/app_replay_timing.sh` toca as fases ao vivo
(banners, giro) sem a apresentação produzir comandos; a compra de turno vem do replay. O gate deixa terminar a
continuação do lote do turno anterior (descarte de End Phase travava fila e fase). Evidência `004812B0`: o aviso de
fase retém a fila até o contador chegar a `0x80` (16/24 atualizações) e o fade segue sem reter; o App adotou a
retenção e enfileira a compra após o aviso de Draw. Chainlink: turno −1, fim −3,5, compra→colocação −7 atualizações.
[Detalhes](../research/replay-timing-comparison.md).

Relato 03/12/2026 (LP): o comando nativo de LP `00408470` pede a mudança com retenção, espera a rampa, pausa 11
atualizações, libera e espera o consumo; o flash não retém (`0047C4B0`). O App adotou o modelo (curas 54/55 e 50/51
atualizações no chainlink). Em aberto: a rampa do dano de batalha começa no estado 7 do combate (`00414110`), que o App
não apresenta; e a explosão de batalha está no snapshot (antes do dano) e não no `0x7C`: mudar a ordem no Core é
decisão do mantenedor. [Detalhes](../research/replay-timing-comparison.md).

Relato 03/12/2026 (resultado de batalha): o `0x31` nativo é o estado 7 do objeto de batalha (32 atualizações, busy
`00413F10`), que já pede o LP com retenção. O Core expõe o dano planejado na resolução (`PlannedDamage`); o gate do App
segura 32 depois da espada e prepara a rampa. Chainlink: ataque −35 → −3,4 e LP de batalha +32 → 0. Replays inalterados
(7 Match). Visual do objeto de carta do estado 7 não portado; cancelamento do pedido (Kuriboh) é hipótese.

Relato 03/12/2026 (ordem da destruição, decisão do mantenedor): o `0x3C` só registra; o monstro sai do campo com a
explosão no `0x7C`, depois do dano e da janela de resposta. Replays inalterados (7 Match); `0x3C` +22,5 → −3,5 no
chainlink e no jam. A taxa de quadros não faz parte da fidelidade (não copiar o fps baixo nativo); suavização depois.

Relato 03/12/2026 (uso do efeito e Standby): o comparador junta âncoras idênticas e seguidas, como a sonda 92. Gatilhos
de cartas viradas e efeitos de Standby mostram o uso (`ShowCardEffectCommand`, nativo `0x72`, 20 atualizações).
`BeginStandbyPhaseCommand` (nativo `0x51`) abre a Standby depois dos gatilhos da compra. Replays inalterados (7 Match).
Total chainlink −1192 → −936 e jam −2917 → −2575 atualizações. Aberto: FLIP/devolução ao deck do jam antes da Battle
Phase. Ver [comparação de tempo](../research/replay-timing-comparison.md).

Relato 03/12/2026 (revelação de carta baixada): o FLIP do jam era erro de pareamento; o comparador agora pareia por
turno (1c6df04). `0x91` (`00408030`) = virada de 9–10 atualizações + reação do Joey (`00402BE0` no lado dele, antes
da virada; `004030F0` no outro, depois). A reação segura a fila por max(32, WAV) + ~3 (probe 93, 12 casos no jam).
App: 29 sem reação. Portar depende dos bustos reaction02/04/10 e dos seletores (V18/V31). Ver
[comparação de tempo](../research/replay-timing-comparison.md#ativação-de-carta-baixada-0x91-e-reações-do-joey-6ª-rodada).

Relato 03/12/2026 (passagens do handler): compra 12, descarte (`0x8E`) 11, destruição (`0x79`) 7 e Magia/Armadilha
resolvida → GY (`0x8F`) 11 viram o mínimo de cada comando no App (`NativeCommandPacing`). Toda carta resolvida da zona
de Magia/Armadilha viaja ao GY, não só a Magia da mão. Chainlink −1891 → −1490, jam −3758 → −3481. Replays
inalterados.

Relato 03/12/2026 (reações do Joey): o App toca a reação nativa nas ativações da mão e de carta baixada de classe
21/22. `NativeReactionBank` implementa o Draw `00416BC0` para qualquer `reactionNN.txt`; `NativeReactionSelector`
implementa `00402BE0`/`004030F0`. O lado do Joey reage antes da viagem ou da virada; o outro lado reage depois, antes
do brilho. A fila espera o contador ≥ 256 e a fala pelo comprimento do WAV (cabeçalho do `Voice.dat`, também com
`--no-audio`). O harness passou a ver do lado 1, como o Replay Mode.

Totais: jam (probe 93, 220 lacunas) −2932 → −2422; chainlink −1490 → −1214. As lacunas com `0x91` ficam a ±4, salvo
as escolhas do sorteio, porque o RNG de apresentação do App não é o nativo. Falta: modo de seis escolhas, reaction10
(códigos 1001/13), IDs especiais, `0xE6` e comparação de pixels dos bustos. Ver
[comparação de tempo](../research/replay-timing-comparison.md#reações-do-joey-no-app-8ª-rodada).

Relato 03/12/2026 (Set do Joey e seis escolhas): o `0xCF` de −207 eram Sets do Joey com a reaction05 e a fala `0x41`
(`00405CB0` → `00403C50` → `00403700`, no máximo uma vez a cada 8 turnos, `005EB558` começa em −8). O App toca essa
reação antes do voo da carta. `00A577FA` = jogador do turno (bit 0) + fase (bits 1–3), e as seis escolhas valem para
Armadilha do Joey no Battle Phase do oponente. Jam −2422 → −1511, chainlink −1214 → −806. A reaction10 segue sem
busto (máscara do código 13). Ver
[comparação de tempo](../research/replay-timing-comparison.md#reação-do-joey-ao-baixar-carta-e-modo-de-seis-escolhas-9ª-rodada).
