# ACTIONS — detalhes dos itens

Estado atual de cada item, com mais detalhe que o [PLANS.md](../../PLANS.md). Os relatos (PR, CI, evidência, limitações) ficam em [history/ACTIONS.md](history/ACTIONS.md), sob o mesmo ID; novos relatos vão para lá, e este arquivo só muda quando o estado do item muda. Compactado em 04/12/2026 sem apagar texto: tudo o que saiu daqui está no histórico.

> **Política vigente (26/11/2026):** A08 imediatamente; C12 elimina toda execução legada (flags, fallback, resolvedores). A05/A09 evoluem para equivalência de duelos com mesmas decisões e estado/RNG inicial. Comparar argumentos e estado além da ordem; gaps são inconclusivos. Critérios históricos de C12/A08 abaixo não bloqueiam a nova política.

Primeira fatia A08/C12 (26/11): definições fixas de LP/compra extraídas em Joey.Cards, adaptadores no Core. App gráfico e Alpha headless sempre criam a fila tipada; opção --legacy-actions rejeitada. Fallbacks por operação e chamadas diretas ainda existem, portanto C12 permanece aberto. CI necessário. Decisão adicional: perda temporária de cobertura é aceitável; retirar fallback sem exigir migração de cada carta. Ataques em duelo com fila agora rejeitam configuração não suportada, sem execução direta. O modo sem fila da CPU ainda precisa ser retirado.

## Contexto: espinha dorsal da fila

### Por que importa

No Joey original, **os comandos examinados de mudanças visíveis do duelo passam por uma fila**, com um comando ativo por vez e gates de apresentação. Generalizar esse modelo para as mudanças observáveis é a proposta do C#; a cobertura de todos os caminhos nativos ainda não foi demonstrada. É isso que garante que comprar uma carta, mandar mão → cemitério ou destruir três monstros aconteçam de forma visível e sequencial, na ordem certa e com a cadência do original.

O estado atual do C# **não segue esse modelo**:

- `Duel` (`Demo.cs`, mais de 2.000 linhas) resolve as regras diretamente e bloqueia ações com vários campos de estado pendente (`ActionsBlocked` combina nove condições: sete campos `Pending*`, `GameOver` e um flag de remoção adiada). Existe uma fila apenas para decisões de efeito (`queuedEffectDecisions`), não para ações.
- A apresentação vive em outra fila independente (`PresentationSequence` no `Joey.LookAndFeel`), que "o Core nunca espera".
- Consequência: a ordem e a granularidade das ações podem divergir do original, e cada carta nova implementada fora da fila aumenta a **dívida de migração** (ver `C12`).

### O que a evidência já mostra

Fonte: [`RE/docs/research/native-action-scheduler.md`](../../RE/docs/research/native-action-scheduler.md) (análise estática; `joey_pc.exe`, base `00400000`). Itens marcados como *hipótese* **não** estão confirmados.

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

Status: `Concluído`. Contrato publicado em [action-queue.md](../../docs/architecture/action-queue.md).

[Histórico](history/ACTIONS.md#a01--consolidar-o-contrato-do-scheduler)

## A02 — `ActionQueue` e comandos tipados no `Joey.Core`

<a id="a02"></a>

Status: `Concluído`. ActionQueue, dez comandos tipados e identidade por ocorrência; migração restante A06/C12.

[Histórico](history/ACTIONS.md#a02--actionqueue-e-comandos-tipados-no-joeycore)

## A03 — Eventos de apresentação tipados ligados à fila

<a id="a03"></a>

Status: `Concluído`. Gate por comando e prévia de ativação/invocação; [contrato](../../docs/architecture/action-presentation.md).

[Histórico](history/ACTIONS.md#a03--eventos-de-apresentação-tipados-ligados-à-fila)

## A04 — Console de duelo no `Joey.App`

<a id="a04"></a>

Status: `Concluído`. Console App/Lab compartilhado; [contrato](../../docs/architecture/duel-console.md).

[Histórico](history/ACTIONS.md#a04--console-de-duelo-no-joeyapp)

## A05 — Trace de comandos comparável

<a id="a05"></a>

Status: `Concluído`. Trace comparável compra → invocação → ataque → dano; [contrato](../../docs/architecture/native-replay-scenarios.md).

[Histórico](history/ACTIONS.md#a05--trace-de-comandos-comparável)

## A06 — Quebrar `Duel` em motor + fila

<a id="a06"></a>

Status: `Parcial`. Batalha por lista de bloqueio (todas as cartas atacam); Ladybug em batalha pela fila. Próximo: rota de batalha dos 7 FLIPs restantes e efeitos após dano (Drill Bug, Kycoo); coordenar C12.

[Histórico](history/ACTIONS.md#a06--quebrar-duel-em-motor--fila)

## A07 — Turno e fases como comandos/estágios da fila

<a id="a07"></a>

Status: `Parcial`. Completar turno/fases na fila e correlacionar dispatcher, bits de fase e rótulos.

[Histórico](history/ACTIONS.md#a07--turno-e-fases-como-comandosestágios-da-fila)

## A08 — Extrair `Joey.Cards` e definir `EffectContext`

<a id="a08"></a>

Status: `Parcial`. Modifiers genéricos por instância (ataque, ATK/DEF, trava de posição, retorno de controle); cartas como dados em Joey.Cards. Próximo: seguir C12 e converter famílias por ID em tabelas de propriedades.

[Histórico](history/ACTIONS.md#a08--extrair-joeycards-e-definir-effectcontext)

## A09 — Comparar combate em condição equivalente e apresentar o trace no App

<a id="a09"></a>

Status: `Parcial`. Trace C# registra cálculo de batalha por ocorrência. Comparar atributos nativos e C# em pares explícitos e validar um duelo real equivalente. O original roda no Linux via Proton (mantenedor, 28/11/2026); adaptar o roteiro de captura antes de exigir Windows.

[Histórico](history/ACTIONS.md#a09--comparar-combate-em-condição-equivalente-e-apresentar-o-trace-no-app)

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
dupla pelos eventos Duel e pelo comando ativo. A03 define a política de
cancelamento/Instant e identidade por Sequence, inclusive comandos Skipped/
Rejected, sem obrigar LookAndFeel a conhecer tipos do Core. Não bloquear
comando por objeto que ainda não tem Draw/contrato de conclusão.

## A10 — API de cartas por classes e passos genéricos

Status: `Em andamento`. Buscadores (Sangan, Witch) e quatro armadilhas normais como classes; guia em card-api.md.

[Histórico](history/ACTIONS.md#a10--api-de-cartas-por-classes-e-passos-genéricos)

## A11 — Replays `.ydr` do original como gabarito

Status: `Em andamento`. `ydr-replay` (Joey.Lab) alimenta só as decisões e compara os resultados; responde as perguntas do motor pelo replay e relata a primeira divergência. 8 replays em `scratch/replays/` (jam (1358/1358), chainlink (694/694), perdi-por-cartas (1179/1179), exodia (1062/1062), exodia2 (1065/1065), esgota-cartas-2 (601/601) e esgota-cartas (951/951) fecham em Match); os replays corrigiram ordem de batalha, janelas de resposta, Set sob Jam Breeding Machine e vários efeitos de carta. Tempo App × original no mesmo replay: [RE/docs/research/replay-timing-comparison.md](../../RE/docs/research/replay-timing-comparison.md) (Classic é o padrão do App); fases ao vivo no harness, retenção nativa do aviso de fase (`004812B0`), comando de LP (`00408470`) e resultado de batalha (`00414110` estado 7) deixam turno, fases, ataque e LP a ~3 atualizações do original no chainlink; a explosão de batalha passou ao `0x7C` como no original (decisão do mantenedor); validado fora da amostra no jam; uso de efeito (`0x72`) em gatilhos de cartas viradas e na Standby e a Standby como comando (`0x51`) depois dos gatilhos da compra (chainlink −1192 → −936, jam −2917 → −2575 atualizações); restam os efeitos. Pedidos de evidência (jogar no original e gravar .ydr): [RE/docs/evidence-requests](../../RE/docs/evidence-requests/README.md). `0x91` = virada (10) + reação do Joey, que segura a fila por max(32, duração do WAV) (probe 93); a reação depende dos bustos reaction02/04/10 (V18/V31). Compra/descarte/destruição/resolvida → GY com as passagens nativas (12/11/7/11; chainlink −1490, jam −3481). Reações do Joey no App (seletores 00402BE0/004030F0 com seis escolhas no Battle Phase do oponente, reação ao baixar carta 00403700, Draw 00416BC0, voz pelo WAV; chainlink −806, jam −1511 no trecho da probe 93). Próximo: `0xE6`; busto da reaction10 (código 13, precisa de quadros nativos); IDs especiais; animação de revelar no App (embaralhar: composição e som nativos em V36.5, tempo igual); tempo segue o playback original.

[Histórico](history/ACTIONS.md#a11--replays-ydr-do-original-como-gabarito)
