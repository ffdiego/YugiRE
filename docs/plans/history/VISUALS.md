# VISUALS — histórico dos itens

Relatos movidos sem alteração de [VISUALS.md](../VISUALS.md) em 04/12/2026. O estado atual de cada item fica lá.

## V01 — Instrumentação Frida: tabela de cosseno e log de Draw

<a id="v01"></a>

O snapshot privado v3 contém os 512 valores x16.16 de `00A52EE8`, capturados após a inicialização em `0055DCF0`. A geração por truncamento reproduz todos os valores e é o padrão do cliente. O loader `--native-cosine=` continua disponível para comparação, e F12 registra a origem usada. [Evidência e teste](../../../RE/docs/research/native-cosine-runtime-2026-11-24.md).
  Falta registrar o primitivo de blit comum por frame de duelo (rotina Draw, recurso, x, y, alpha/blend, ângulo/escala, quadro) para comparar as rotinas do inventário com o original.

V01.1 (27/11/2026). A coleta 34 observa as entradas de Update e Draw da espada e quatro chamadas de blit rotacionado, agrupadas por chamada da cena. O traço guarda coordenadas e parâmetros brutos, além da chave de manifesto confirmada pelos chamadores. A captura no Windows permanece pendente. [Roteiro e critério](../../../RE/scripts/pending/README.md#v01v04--34-attack-draw-runtimepy-aguardando-windows).

## V02 — Contrato nativo de renderização da carta

<a id="v02"></a>

Ambos os lados, rotação (ataque/defesa e face-up/down), dimensões/pivô, e posição legível do ATK/DEF **acima no adversário e abaixo no próprio**.

## V03 — Sprites originais no lugar de placeholders

<a id="v03"></a>

Substituir remanescentes do fluxo visual padrão por sprites carregados do DAT local, usando manifests e seleção de variantes por estado; não versionar os assets. Aviso explícito de asset faltante; nada de substituição silenciosa.
  V03.1: preflight de mappings grandes/mini para cartas jogáveis, validação de mini BMPs e verso original, sem substituição geométrica/nome no duelo; diagnóstico de registro não jogável só com --include-unused fora do duelo. Tema explícito preservado. Controles transitórios de seleção/descarte e validação DAT real ainda pendentes. [Evidência](../../../RE/docs/24-dat-graphics.md#v031-assets-obrigatórios-e-fallback-explícito).

V03.2 (27/11/2026). Com o DAT original, a validação parava ao atingir o BMP indexado do painel de detalhes. O leitor aceita agora BMPs BI_RGB de 1 e 8 bits com validação de paleta e dos índices dos pixels. `--check-graphics` decodificou 1.690 recursos BMP/YGA no App e `--inspect-visual-dat` validou 1.078 registros de imagem. Os controles de seleção e descarte continuam pendentes. [Formatos constatados no DAT](../../../RE/docs/24-dat-graphics.md#v032--bmps-indexados-do-dat).

Movido do fim do PLANS.md em 04/12/2026: V02/V03 complemento de integração Set/Summon: NativePlacementTravel usa centro cosseno, escala linear, pose e face interpoladas (00418B60; largura candidata 00418EF0). Duelo local também usa voo. Manifestos v3 set/summon/sacrifice validados; Set monster amarelo, S/T azul; summon segundo passe usa rainbow, não miniatura rolando. Recorte horizontal/blend/raster ainda candidatos, scratch +AC não portado. Sem alteração de regra/gate. Desktop pendente.

## V04 — Troca de sprite da espada de ataque

<a id="v04"></a>

Roteiro 21 recebido: Draw 004142C0 confirma chaves 0/2/1 e ângulo recalculado no voo; sampler ajustado. V04.2: NativeRotatedQuad porta geometria inteira e pivô de 00422840/00422C00 confirmados pelo assembly no SQLite v3 (bundle de fusão); âncora de ataque direto 525,64/536 confirmada. Testes de vértices adicionados; renderer normal preservado, faltam x87, compositor final e comparação. V04.3: NativeSwordAngle porta operandos FPATAN, perspectiva e truncamento da interpolação (sete checks); constantes e __ftol não constam no v3, roteiro 32 direcionado. CI do PR #151 verde. Pivô/compositor e constantes x87 pendentes; [contrato](../../../RE/docs/research/native-attack-life-routing-2026-11-24.md).
  Reconstituir estaticamente e validar a troca ao atingir a carta (`j\duel\effect\atk_icon.bmp` e `atk_icon2.bmp`): frame/estado de transição, clipping, pivô e camada. Preservar a ilusão de penetração observada no vídeo, sem declarar seus detalhes como comprovados antes da análise. Rotina Draw `004142C0` (Partial).

V04.4 (27/11/2026). A coleta 32 em Ghidra local obteve a função `005C3E40` e os dois blocos de constantes. O assembly confirma truncamento x87 e restauração da palavra de controle, e os bytes do PE confirmam os três doubles. A evidência foi integrada ao snapshot privado v8. O formato de superfície, a chave de transparência e os frames pareados continuam pendentes. [Achados e proveniência](../../../RE/docs/research/native-attack-life-routing-2026-11-24.md#v044--constantes-e-conversão-x87-2711).

V04.5. O roteiro 54 capturou um ataque adversário a monstro e um
ataque direto do lado próprio em Proton. Os dois confirmaram a lâmina
parcial no contador 256, o primeiro despacho do impacto em 272 e
a mudança de compositor no contador 400.
As espadas chegaram em RGB565 com chave `0x07E0`, e o impacto usou
o formato 10 com destino RGB565. A comparação em Python conferiu
os 80 pedidos dos dois ataques. Faltam vértices do compositor e
quadros pareados. [Evidência e roteiro](../../../RE/docs/research/native-attack-life-routing-2026-11-24.md#v045--despacho-da-espada-observado-em-proton).

V04.6. O roteiro 54 agora inclui os quadriláteros da origem e
do destino. Em dois ataques a monstros, um de cada lado,
`NativeRotatedQuad.Project` reproduziu os oito pontos de cada
uma das 78 chamadas aos compositores, com dimensões do DAT e
coeficientes lidos no processo. Ainda faltam a comparação de
pixels, o clipping final e o ataque direto nesse recorte.
[Validação dos vértices](../../../RE/docs/research/native-attack-life-routing-2026-11-24.md#v046--vértices-entregues-aos-compositores).

V04.7. Em um ataque direto do lado próprio, o roteiro 54
confirmou a âncora (525,64) e a projeção C# coincidiu nas 39
chamadas aos compositores. Os dois últimos quadriláteros de
impacto chegaram com dois vértices acima da área de 800×600.
A aplicação do recorte dentro do rasterizador segue pendente.
[Validação do ataque direto](../../../RE/docs/research/native-attack-life-routing-2026-11-24.md#v047--vértices-do-ataque-direto).

O roteiro 59 observou a escrita do impacto na borda inferior.
O quadrilátero terminou em Y=610 e as faixas de saída pararam
em Y=599. A borda superior e os pixels compostos seguem
pendentes de comparação. [Recorte em Proton](../../../RE/docs/research/native-quad-raster-contract-2026-11-24.md#recorte-vertical-do-impacto-em-proton).

O perfil battle reúne Update/Draw da espada, LP, explosão, viagem e
subestado/busy dos comandos. A primeira aceitação de input depois
da resolução e a sobreposição entre estágios aguardam a coleta
pareada. [Auditoria](../../../RE/docs/research/native-card-transfer-and-battle-handoff.md#batalha).

V04.8 (09/12/2026). Espada de prontidão na Battle Phase, pelo assembly de `004142C0`: com o estado da batalha
ativo (`+0x10 != 0`), a Draw percorre as 5 zonas do lado atacante (`+0x18`) e, para cada monstro que
`0056B730(lado, zona, 1)` aprova, desenha `atk_icon` com intensidade 0xA0, escala 0x10000 e giro 0x100
(meia volta) quando o lado é o de cima. Só a zona do atacante em voo (estados 3..5) fica de fora. O App
desenhava só para o humano e escondia com o input bloqueado; agora usa `Duel.ShowsAttackReady` para os dois
lados. Replay `jam.ydr` em Xvfb: espadas sobre os monstros que ainda podem atacar, ausente no que já atacou.
Falta comparação de pixels com o original.

## V05 — ATK/DEF em monstros no campo

<a id="v05"></a>

Já ligados: BMPs originais, separador, variantes normal/aumentado/reduzido, `0xA0/0x100`, tween 7/8, gate nativo de `00418EF0 → 004194D0` (movimento `0x100`, saída estado 5, zona, lado, face-up `0x8000`, identidade do ocupante `0056DD30`); renderer e JSON F12 compartilham a visibilidade, evitando revelar atributos da CPU antes do contato da espada. V05.1: gate distingue preservar/resetar/avançar; DuelScreen mantém tween durante slot ocupado em movimento. DAT confirma glifos 7x10, roteiro 33 recebido e importado no v4-visuals: confirma todos os centros e Y 398/202, sem deslocamento novo; 50 checks extras. CI do PR #152 verde. Faltam blending, comparação gráfica/cadência e sprites dos indicadores adicionais (overlays `00419B70/0041A3B0/0041A070` não são números). **Partial, não Verified.** Ver [pesquisa](../../../RE/docs/research/native-field-attributes-2026-11-22.md) ; bundle 03 recebido e absorvido em 23/11, não repetir coleta. Ver [handoff dos bundles](../../../RE/docs/research/visual-contract-bundles-2026-11-23.md).

V05.3. Em dois recortes da demonstração em Proton, a comparação
em Python conferiu as posições, intensidades e ordem de 4.557
grupos de ATK/DEF. Também confirmou 474 chamadas referentes a
defensores adversários ocultos sem os passes numéricos.
A captura confirmou a chave RGB565 `0x8D85` para o atlas normal.
Na comparação com o DAT, todos os 431 pixels de primeiro plano
dos dois números em intensidade 256 coincidiram após a conversão
para RGB565. O cliente filtra verde puro nesses atlas. Faltam a
reconciliação da chave, a mistura a 160 e a coleta das variantes
de valor. [Evidência e roteiros](../../../RE/docs/research/native-field-attributes-2026-11-22.md#v053--argumentos-e-chave-do-atlas-em-proton).

V05.4. Em Proton, os três passes de intensidade 160 chegaram
ao compositor retangular RGB565 com peso de origem 160 e peso
de destino zero. Em duas capturas, a escala inteira por canal
conferiu nos 1.067 pixels dos glifos e a cor-chave preservou o
fundo nos outros 333 pixels. O cliente ainda usa o alpha da
raylib nesse caminho. As variantes de valores modificados e a
cadência do tween seguem pendentes.
[Evidência e roteiro](../../../RE/docs/research/native-field-attributes-2026-11-22.md#v054--composição-em-intensidade-160).

V05.5. O roteiro 53 observou o ATK e a DEF de Tiger Axe subirem
de 1300/1100 a 1700/1500 em 34 Draws consecutivos no original.
O ATK de Zombyra the Dark desceu de 2100 a 1900 em 29 Draws.
O contador do laço avançou uma vez entre amostras, e a
comparação em Python conferiu a fórmula e a escolha dos atlas
2 e 3 com os valores de base do DAT.
[Evidência e roteiro](../../../RE/docs/research/native-field-attributes-2026-11-22.md#v055--aumento-e-redução-observados-em-proton).

## V06 — LP flutuante por origem do dano/cura

<a id="v06"></a>

NativeLifeDeltaRequest seleciona slot do lado afetado ou -1 (direto/flags 8 e 10h); entrada opt-in RequestNativeChange preserva hold de consumo, segundo pedido libera sem substituir delta e slot. Roteiro 21 recebido: Draw confirma slot -1 → S/T central e centralização do número; renderer atualizado. V06.1: coleta 33 confirma centros absolutos; assembly integral de 004806F0 recuperado das janelas existentes, corrige entrada phase=0 por glifo e despacho estático >=256, com rampa completa 0..512 e 50 checks adicionais. CI do PR #153 verde. [Contrato](../../../RE/docs/research/native-attack-life-routing-2026-11-24.md).

V06.2 usa o slot reservado do combatente atingido no comando de dano do combate comum, inclusive contra defensor revelado. O App lê o comando aplicado enquanto o gate aguarda a apresentação de LP. Dano direto, cura e efeitos gerais usam a fileira central de magias/armadilhas. Dano perfurante mantém essa âncora provisória até recuperar a origem das flags. A matriz C# cobre os dois lados, defensor em ataque/defesa e oculto. O smoke headless do App verifica a seleção de âncora no perfil clássico e a ausência de animação no Instant. Faltam integrar o hold ao agendador e comparar composição, frames e cadência com o original.
  Remover a escolha universal de ponto médio entre as fileiras. Rastrear `00414110` (combate), `00408470` (caso geral), `0047C4F0` (registro do delta/identificador), `0047C660` (Draw) e `004806F0` (números) até a passagem real de X/Y/slot. Comparar dano de batalha sobre monstro, dano direto/cura sobre a região de magias, ambos os lados, ataque direto e alvo face-down. **Nada de ajustar pela captura sem entender a seleção nativa de âncora.**

## V07 — Aviso de mudança de jogador/turno

<a id="v07"></a>

NativeTurnNoticePlan: aviso tipo 6 inicia junto ao giro dos botões; fase posterior começa ao atingir 512/64 updates, exceto fase -1. Preloads relativos à perspectiva e parser NativePhaseNoticeResources. Roteiro 23 recebido: Draw/Update e chaves/ângulo confirmados, DrawAtCounter implementado; NativeNoticeProjection recupera geometria candidata de 004223F0 (decompilação, ABI EBX/EBP pendente); rasterizador 0051EBD0 ainda não fechado. V07.1: predicado virtual +4 (004812B0) confirmado nas janelas da coleta 23: +150<512 ou +14C<128; NativePhasePanelState porta contadores e início de fase, gates 16/24 updates após virada de 64. Integração do predicado permanece com A03/A07; sem alterar PhaseBusy. Roteiro 25. Texto integrado ao cliente: manifest v3 validado (46 registros), sampler DrawAtCounter sobre turnFlipElapsed existente, 48/64 updates concorrentes. Projeção candidata renderizada por colunas raylib, compositor ainda não nativo; sem novo gate ou crédito Verified, smoke desktop pendente. [Contrato](../../../RE/docs/research/native-turn-notice-contract-2026-11-24.md).
  Investigar `j/duel/phase_name/nex_e_b*.yga` / `nex_e_r*.yga`, transição e ordem relativas aos banners de fase. Seguir `00480B40`/`00480BC0`, `00480C20`, `00480C60` e seus chamadores antes de implementar texto e timeline no cliente.

V07.3 (03/12). Alpha do "Next player's turn": os `nex_e_*.yga` têm alpha de 256 níveis com contorno escuro e halo, visíveis na captura Proton (`scratch/proton-capture.Xki90N`, quadro 1796354630.481). O App aplicava a chave preta dos sprites de efeito e apagava ~2.900 pixels escuros com alpha; agora usa o alpha da fonte (`NativePhaseNoticeResources.UsesSourceAlpha`). A cor segue o lado de quem olha: no Replay Mode (perspectiva do lado 1) a virada 1→2 vai de vermelho a azul, como no original (`PanelPerspective`). Modo de foto `YUGIRE_TIMING_SHOT=TurnNotice:u1,u2`. Limite: o original quantiza em RGB565 + alpha de 4 bits, o que não é reproduzido.

V07.2: NativePhaseBannerDraw recupera os passes +10/+8/+B0 dos tipos 0..5 e chaves dos sete frames Battle; +B0 conserva apenas AX confirmado, sem inventar blend. Roteiro 24 já abrange offset +B0 da vtable candidata; confirmar receptor. Renderer e gate legado preservados. CI do PR #154 verde após corrigir a asserção de exceção.

## V08 — Ícones e indicadores sobre cartas (`00419B70`, `0041A070`, `0041A3B0`)

<a id="v08"></a>

Bundle 04 recebido: 17/17 funções e 12/12 janelas; `NativeStatusDrawLayout` implementa a geometria de sprites 4..9 (miniatura, quadros do atlas, âncoras A/B, espelhamento tipo/atributo e flashes 10..13); `NativeCardStatusDigits` usa atlas amarelo original. Preservar seletores, comandos `0x5F/0x60/0x69` e countdown 512→0 em 32 updates já isolados. Compositor ordenado e modo `--review-card-status=` usam os divisores do `card.txt` local e os contratos existentes; os dados sintéticos são exclusivos da revisão. V08.1: v4-visuals confirma card.txt 14 registros e dimensões 4..13, A=ampulheta/B=caveira (ícones, não semântica completa). Review valida banco/atlas; gate de região+slot<=10 e identidade ordinária região<5 corrigidos. CI do PR #156 verde. **Pending no duelo:** faltam smoke DAT em runtime, semântica A/B, compositor nativo e integração normal. São subpasses da Draw 004194D0 já contabilizada; não somar três novas Draws. [Contrato](../../../RE/docs/research/native-card-status-digits-2026-11-22.md); [pesquisa](../../../RE/docs/research/native-card-status-overlays-2026-11-22.md). Não repetir coleta 04.

## V09 — Cursor `Attack` na Battle Phase

<a id="v09"></a>

A nuvem de ataque aparece no hover quando `Joey.Core.CanAttack(zone)` autoriza (testes negativos, sem segundo cursor). **Resta validar no dispatcher original** a precedência, o hotspot e os casos de seleção de alvo. Não confundir o cursor com a espada no campo.

V09/V10 (27/11/2026). Smoke Linux com DAT original, debug desligado e Alpha no compositor isolado. Na Battle Phase, a captura F12 registrou `Attack` ao passar pelo monstro próprio em ataque e o ponteiro padrão sobre o monstro próprio em defesa e sobre o adversário. O smoke valida a seleção do recurso do cliente. O PNG do canvas F12 exclui o cursor desenhado na janela. Capturas privadas `yugire-20261127-052637` a `yugire-20261127-052639`.

## V10 — Cursores `SetAttack`/`SetDefense`

<a id="v10"></a>

Recuperar condições/alternância nativas de mudança de posição e as variantes `cursor_e_setatk.yga`/`cursor_e_setdef.yga`; não exibir ação ilegal nem assumir que os nomes do DAT provam o fluxo.
  NativeCursorActionSelector isola ciclo de 005B8910 (máscara, ordem injetada, pedido raw 005BF490/4B0). Roteiro 26 citado como recebido, porém ausente no v4-visuals consultado; localizar coleta antes de repetir. V09/V10.1: manifesto inglês e 16 dimensões confirmados; Flip/SetAttack/SetDefense no hover do duelo pelo gate CanChangePosition do Core. Parser de manifesto isolado; prioridade code→asset/hotspot, smoke e integração do preflight pendentes. [Contrato](../../../RE/docs/research/native-cursor-dispatch-2026-11-24.md).

No mesmo smoke, a Main Phase registrou `SetDefense`, `SetAttack` e `Flip` respectivamente sobre ataque próprio revelado, defesa própria revelada e carta própria oculta. Sobre o adversário, registrou o ponteiro padrão. Antes da correção, a Alpha ainda anunciava `SetDefense` sobre o campo atrás do console. A seleção do cursor passou a consultar o mesmo bloqueio de entrada `ConsoleCapturesInput` que já controla os cliques. Repetindo o cenário na mesma zona, o console aberto produziu o ponteiro padrão e os demais resultados se mantiveram. Capturas privadas `yugire-20261127-052630` a `yugire-20261127-052633`. A branch histórica `origin/visuals/V10-cursor-hotspots-followup` ainda não está integrada. A auditoria usou a implementação presente na main e deixa em aberto a comparação de hotspot e precedência nativos.

V09/V10.2 (28/11). Manifesto v14 confirma cursor00 OFF, cursor01 ON e cursor_pow (onda de choque). Branch histórica documenta 0047FEF3..0047FF15: pedido explícito tem prioridade, sem pedido usa variante de input. App usa MouseDown esquerdo no ponteiro base como adaptação da observação; sem duplicar o cursor. Roteiro 77 pendente para assembly completo do consumidor e onda de choque. Hotspot, cadência, comparação de pixels e input nativo não confirmados nesta fatia. [Contrato](../../../RE/docs/research/native-cursor-dispatch-2026-11-24.md).

A coleta estática 77 localizou a borda esquerda e o ciclo da onda de
choque no cursor de aplicação. O perfil cursor registra input,
passagens e objetos. A execução pareada nas três telas permanece
pendente. [Contrato V10.3](../../../RE/docs/research/native-cursor-dispatch-2026-11-24.md#v103--ciclo-da-onda-de-choque).

O renderer global apresenta um anel dourado próprio do cliente por 240 ms.
Pressionar o botão esquerdo cria um pulso na posição lógica original, que
permanece independente de cliques posteriores e do cursor OFF/ON. O
renderer aplica o hotspot do manifesto com a mesma escala do ponteiro.

## V11 — Janela de seleção e fusão (foco de cobertura)

<a id="v11"></a>

`NativeSelectionWindow` modela cinco slots, scroll, entrada e saída. A seleção estável `0043B280` é Partial no duelo, com fundo do manifesto, variante por total>5 e slots de 64 px. O Core valida opções e materiais. As transições, os controles de scroll e os ícones continuam provisórios, com `--legacy-selection` disponível para comparação. Os roteiros 01 e 13 foram concluídos, e V01 confirmou a tabela C em runtime. As duas rotinas de fusão têm clocks e composição próprios. `004877F0` fica em revisão isolada, com flag de liberação controlada na revisão. [Contrato](../../../RE/docs/research/native-selection-window-fusion-2026-11-22.md)

A reconciliação de #143 usa o snapshot imutável `DuelSpecialSummon.FusionMaterials` entregue em #179. A fusão geral `004524F0` desenha sobre o tabuleiro com recursos do DAT e é Partial. No caminho enfileirado, sua apresentação e a invocação especial ocupam o gate do comando de invocação. O resultado fica oculto no campo e no hover durante a primeira etapa. As fases logicamente posteriores aguardam liberação do mesmo comando. A variante sem fila usa a sequência de apresentação existente. A composição intermediária, o pass `+AC`, o epílogo e a associação de áudio seguem pendentes de validação. Falta também a comparação gráfica pareada.

V11/V14 (27/11/2026). No laboratório gráfico com DAT real, a seleção de cemitério para o recurso 1008 abriu `list_grave0.bmp` com uma opção elegível. O clique na miniatura resolveu a escolha e o recurso 81 apareceu no campo. O canvas F12 da lista contém 19.933 pixels RGB `00FF00`. O assembly da Draw estável em `0043B47E` chama o slot virtual `+4C` do destino. A vtable candidata `005DC6EC` aponta esse slot para `0041AB40`, que escolhe entre `+08` e `+28` pelo resultado de `+40` da superfície de origem. Falta demonstrar o receptor ativo e a origem da cor-chave antes de modificar a composição. Capturas privadas `yugire-20261127-050448-500` e `yugire-20261127-050531-688`.

V11/V01 (27/11/2026). A amostra dos BMPs do DAT mostrou dois valores de canto superior esquerdo, `00FF30` nas duas variantes de seleção do deck e `00FF00` nas variantes de fusão, cemitério e exclusão observadas. O carregador de superfície confirma um caminho que amostra a chave por coordenada. A coleta 34 ganhou o modo `selection` para registrar receptor, chave e formato no blit estável. [Rastreio estático](../../../RE/docs/research/native-selection-window-fusion-2026-11-22.md#cor-chave-do-fundo-da-seleção).

V11/V17 (27/11/2026). A coleta 40 ligou o blit estável aos ramos
de cor-chave e alpha para a vtable `005DC6EC`. O modo `selection`
agora registra o compositor, os formatos e o getter de chave
observado durante a mesma passagem. Os cenários simulados
passaram. Faltam as amostras da execução original.
[Ramos da composição](../../../RE/docs/research/native-selection-window-fusion-2026-11-22.md#v11v17--ramos-de-composição-do-fundo-estável).

V11/V17 (27/11/2026, execução no Proton). Num duelo individual do
original, a lista estável do cemitério adversário passou posição
`(319,198)`, chave de manifesto 0 e duas superfícies RGB565 ao blit.
`004B1760` consultou a chave amostrada em `(0,0)` e leu `0x07E0`.
Nas capturas de 800×600, o canto manteve os pixels do tabuleiro e o
interior da lista mudou. Faltam o lado próprio, as demais variantes
de seleção, os formatos de Windows e a comparação pareada com o
cliente. [Coleta reproduzível](../../../RE/scripts/regression/README.md#42--v11v17-compositor-do-cemitério-adversário-em-proton).

V11/V17. O renderer da seleção agora prepara os fundos conhecidos com
chave amostrada RGB565 e alpha binário. Cemitério sem scroll confirmado
no Proton; variantes restantes inferidas pelo DAT e contrato estático.
Fallback preservado para cantos divergentes. CI, smoke com DAT real e
comparação pareada ainda pendentes.
[Contrato](../../../RE/docs/research/native-selection-window-fusion-2026-11-22.md#v11v17--composição-do-fundo-no-cliente).

## V12 — Indicador de corrente desativada (`004531C0`)

<a id="v12"></a>

Bundle 02 concluído: opcode bruto 0xB1 (índice 0x72), gates, descritor, rotação 0x4000, 24 updates (dois ciclos de seis quadros), bit 0x40 e seis texturas inteiras documentados. `NativeDisabledChainTimeline` tem testes sintéticos. **Draw Pending no duelo:** modo de revisão isolada `--review-disabled-chain=` carrega as seis entradas de `disable.txt` em runtime, usa descritor/centro/rotação e captura F12. Faltam a confirmação do compositor e a associação dos gatilhos do comando à fila. Produtores 00583510/00588D90/0059CCF0/005BB720. [Auditoria de despacho](../../../RE/docs/research/native-visual-dispatch-opcode-audit-2026-11-25.md). [Contrato](../../../RE/docs/research/native-chain-disabled-2026-11-22.md).

V12.1 (27/11/2026). A revisão em Xvfb com o DAT local validou os dois
lados e as orientações de 0° e 90° com os descritores `0081` e `4080`.
Os quadros capturados nos contadores 0, 2, 12 e 23 usaram as chaves
0, 1, 0 e 5. As dimensões e a centralização registradas no JSON
conferem com os metadados do BMP, com os eixos trocados a 90°.
No contador 24, o canvas voltou ao tabuleiro sem indicador,
pixel a pixel. A validação se limita à revisão isolada do cliente.

V12.2 (27/11/2026). O assembly ligou o ramo de Jinzo à varredura que
pede B1 para armadilhas reveladas nos dois lados. O modo
`disabled-chain` do roteiro 34 registra pedidos e execuções, a
escrita do bit 5 e o descritor entregue ao construtor. Os testes
simulados passaram. Falta capturar o cenário e o controle no
original. [Rastreio](../../../RE/docs/research/native-chain-disabled-2026-11-22.md#v122--varredura-disparada-pelo-ramo-de-jinzo-2711).

V12.3: v7 confirma seis YGAs cha_mukou1..6 (50x72), vtable +4 00403080 (ativo). Invocação normal/especial revelada de Jinzo no cliente gera substeps de 24 Updates para as armadilhas reveladas em ordem lado/slot, sem segunda fila e sem afetar as regras. Outras negações e Flip Summon ainda não ligados, composição aproximada e captura original pendente. Draw Partial.

## V13 — `DebugOverlayEnabled` na UI

<a id="v13"></a>

Default OFF em modo fiel, botão `Ocultar debug` enquanto ativo, atalho F3 e toggle em menu para restaurar. Centralizar Draw e HitTest do overlay, sem interferir no duelo; testes do estado/toggle.
  Estado App-local `DebugOverlayState`: default OFF, F3/menu, hitboxes compartilhados, captura antes de cliques do duelo e hide no mesmo frame. Testes sintéticos do estado; comparação gráfica ON/OFF e smoke real pendentes (V14/V15).

V13.1 (27/11/2026). Smoke gráfico Linux com Mutter/Xwayland isolado, Alpha com DAT real, perfil Instant, áudio desligado e canvas F12 de 800×600. O duelo inicia limpo. F3 mostra o overlay. O clique em Ocultar debug e o segundo F3 restauraram o canvas inicial pixel a pixel. Os dois frames com debug ativo diferem da base em 29.912 pixels, com retângulo exclusivo `[253,8,799,504]`. Turno, fase, LP, carta no painel e contadores registrados se mantiveram nos cinco frames. O menu reativou o overlay antes de reabrir a Alpha. Com debug novamente oculto, o botão de fim de turno levou de turno 1 Main a turno 2 Main. O teste é da UI do YugiRE e usa a captura do canvas, que exclui o cursor da janela. PNGs e metadados privados em `scratch/visual-review/`, prefixo `yugire-20261127-0501` para a sequência ON/OFF e `yugire-20261127-05022` para a troca de turno.

## V14 — Auditoria visual da Alpha em 800×600

<a id="v14"></a>

Separar **controles do jogo** de **diagnósticos**; corrigir layout provisório que cobre cartas, sprites e textos; comparar capturas sem debug. A imagem de 21/11/2026 mostra textos e controles sobrepostos ao tabuleiro; ela não determina, isoladamente, quais componentes são debug.

V14.1 (27/11/2026). A captura limpa da abertura e o clique de fim de turno confirmam mão, pilhas, LP e seletor de fase visíveis com debug desligado. O overlay ativo cobre parte da mão adversária e desenha contornos das zonas. A captura limpa usa a fonte de fallback do Raylib no painel de detalhes porque a fonte compatível com Courier New estava indisponível no compositor de teste. A leitura do App identifica três diálogos modais de gameplay sobre o tabuleiro: resposta à invocação e ao ataque (`x=238, y=110, 535×400`) e decisão de efeito (`x=238, y=126, 535×340`). São controles essenciais provisórios. Faltam capturas em estados com esses diálogos e com seleção ou descarte ativos, além de evidência nativa para qualquer mudança de posição.

V14.2 (27/11/2026). Com debug desligado, o laboratório gráfico confirmou o diálogo de compra opcional após Flip Summon (recurso 539) e a seleção de cemitério de V11. No diálogo de efeito, o painel escurece as duas fileiras centrais e os atributos dos dois monstros, mantendo a descrição lateral e os dois botões visíveis. O clique em Draw acionou `RecordFlipDrawDecisionCommand` seguido de `DrawCommand` e dispensou o painel. Capturas privadas `yugire-20261127-050351-158` e `yugire-20261127-050352-109`. Os diálogos de resposta à invocação e ao ataque e o descarte ainda precisam de capturas. O smoke Alpha headless com seed 1979 terminou no turno 5 com uma configuração de ataque que a fila rejeitou. Esse caminho ficou fora da validação visual.

V14.3 (27/11/2026). Com debug desligado, os cenários em 800×600 mostraram as respostas à invocação e ao ataque direto. O clique em Pass concluiu `ResolveSummonResponseCommand` no primeiro cenário. No segundo, concluiu `ResolveAttackResponseCommand` e depois `DamageCommand`, com LP local de 8.000 para 6.200. O rótulo do botão de passe do ataque truncava no modo de teste. Foi reduzido a `Pass` e validado com nova captura e clique na mesma área. Na Alpha, duas cartas acrescentadas pelo console provocaram o descarte no fim do turno. O aviso apareceu junto ao rodapé do painel de LP e o clique em uma carta aplicou `EndTurnDiscardCommand`. O aviso e os modais ainda fazem parte da UI provisória. Capturas privadas com prefixos `yugire-20261127-051823` (invocação), `yugire-20261127-052037` e `yugire-20261127-052038` (ataque após correção), e `yugire-20261127-05194` (descarte).

## V15 — Matriz de comparação por elemento visual

<a id="v15"></a>

Coordenadas/dimensões/ângulos e contagem de updates por estado/quadro-chave contra o Joey original; registrar valores ainda provisórios em vez de arredondar silenciosamente. Usar `compare_visual_frames.py` e o log de `V01`.
  O comparador aceita regiões nomeadas e registra seus retângulos de divergência em coordenadas do canvas. A matriz de pares agrega diferenças de pixels e contadores fornecidos pelo operador, com limites opcionais e diagnósticos por quadro-chave. Testes com PNGs sintéticos incluídos no CI. Comparações pareadas com o executável continuam pendentes. [Protocolo](../../../RE/docs/research/visual-frame-comparison-2026-11-22.md).

V15.1 (27/11/2026). A matriz aceita regiões por quadro-chave e orçamentos independentes por elemento. O relatório inclui os retângulos das divergências em coordenadas do canvas. Os testes sintéticos verificam que uma diferença localizada pode reprovar o par mesmo dentro do limite global, que o limiar RGB é respeitado e que regiões inválidas são rejeitadas antes de gravar diagnósticos. Faltam pares do mesmo estado e contador no original e no cliente.

V15.2 (27/11/2026). F12 na revisão de corrente ativa agora encaminha
o quadro apenas para a captura específica de V23. Antes, o mesmo
acionamento também caía na captura genérica do duelo. O build e
os testes da matriz passaram. O teste em Xvfb com DAT local confirmou
um par PNG/JSON de 800×600 por F12 nas revisões de corrente ativa e
desativada. A matriz leu os contadores 0 e 4 dos JSONs de corrente ativa
e registrou a diferença de pixels do quadro após F7.

V15.3 (27/11/2026). A matriz passou a ler contadores dos JSONs de
captura e checar campos de estado antes de pontuar pixels. Com
capturas locais do YugiRE, dois frames limpos ficaram idênticos
e a comparação com debug ligado ficou sem pontuação. A suite
da matriz e do comparador passou. Falta o par equivalente no
original. [Formato dos pares](../../../RE/docs/research/visual-frame-comparison-2026-11-22.md#matriz-de-quadros-chave).

## V16 — Demais Draws do inventário

<a id="v16"></a>

Seleção nativa (`0043B280`, ver V11), ajuda `0045E4A0`, efeito de estado persistente `0040E260`, quebra/remoção alternativa `00450FD0`, ativação alternativa `00450AD0`, corrente `0041F870`, remoção/exclusão `0043DBE0`, moeda `00457520`, dado `00456B90`, Vija `004584C0`, Layerfont A/B `00455FF0`/`00456360`. Cada rotina vira um item novo (`V20`, `V21`...) quando começar. Estado: [cobertura visual](../../../docs/architecture/VISUAL_COVERAGE.md).

A coleta 35 identificou quatro entradas Draw registradas para bustos no
agendador da cena. O inventário passou de 34 para 38 rotinas, com as
quatro novas em Pending. A evidência e a análise do gate estão em V31.

V16, 27/11/2026. `00483B10` é o consumidor de saída do manifesto
`duel/effect/duelend.txt`. Registra o objeto com máscara 1 em
`00483B34` e instala a vtable `005DBC48` em `00483BA5`. Vai
para a posição `obj+2Ch` do objeto pai em `004836C9`.
O slot Update `004481F0` é retorno imediato. O Draw `00444490`
soma 16 a `obj+10h` quando `obj+14h` está ativo e calcula
intensidade `256 - contador`. O gate virtual `00483C40` exige
`obj+14h` e `obj+04h`. O Draw limpa o byte ativo em
`00444529` se a intensidade fica não positiva ou o índice
fica negativo. O índice normal é
`byte[005F3257 + byte[005F325B]] - 1`; `005BDAC0` pode
forçar 3, a entrada `aborted_?.bmp` no DAT. O Draw entrega
a imagem, (400,300) e a intensidade ao destino pelo slot
`+50h` em `0044451F`. A coleta 36 foi importada no
snapshot privado v10.

V16.1. A coleta 37 confirmou o produtor em `00447000`, slot zero
da vtable do pai `005DBBC8`. A fase 5 grava o byte `+40h` do
pai (o `+14h` do banner em `pai+2Ch`) em `00447542`,
somente quando o contador da fase era zero e `0044B970`
confirma modo interno 1. O mesmo ramo cria o objeto de
`duel/match/match.txt`. A fase 6 também grava esse byte em
`004476B9` na subfase zero, desde que o bit 6 de `00A54E5C`
esteja limpo, `005F3254` seja 1 e o modo interno seja diferente
de 3. Essa subfase aguarda o predicado virtual `+4h` do banner
retornar falso para avançar. Em ambas as rotas, o pai despacha
Update em `004476F7` e Draw em `0044776B`, com máscara 1.
Para um índice de recurso válido, a previsão estática é 15
blits (intensidades 240 a 16), seguidos pela desativação na
16ª chamada de Draw. O modo `result` do roteiro 34 registra
esse recorte e aguarda execução no Windows.
[Coleta de saída](../../../RE/scripts/pending/README.md#v16--saída-do-resultado-no-roteiro-34).

V16.2. Em duelo individual no Proton com `-speedy`, após
uma derrota por LP zero e a recusa de salvar o replay,
`00447000` passou pelas fases 0, 1, 2, 5 e 6. O modo
observado foi 0. Na fase 6, o bit 6 de `00A54E5C` estava
limpo, mas `005F3254` valia 2. A comparação em `004475DE`
explica o salto para a saída sem habilitar o contador.
O byte `+40h` do pai ficou em zero até a saída observada
em `0044777F`. Esse é um controle negativo para a rota de
derrota em duelo individual.

V16.3. Em uma partida melhor de três com `-speedy`,
o primeiro duelo terminou por LP zero. Ao recusar salvar o
replay, a cena entrou na fase 5 no modo 1 e iniciou o
contador de saída. O roteiro 64 observou 16 chamadas de
Draw com o contador em execução e a desativação com
contador 256 ainda na fase 5. Antes disso, a mesma rotina
desenhou o resultado com o contador parado. A saída
observada em `0044777F` ocorreu na fase 6 após a confirmação
do placar intermediário. A evidência cobre essa passagem em
Proton. A rotina continua como Pending no inventário de
implementação.
[Roteiro 64](../../../RE/scripts/regression/README.md#64--v16-avanço-da-cena-de-resultado).

## V17 — Cadência nativa de update/draw e blending

<a id="v17"></a>

NativeSurfaceCopy porta cópia opaca/escala/clipping e quatro formatos de surface+74h (004AD9C0/00547180), sem assumir blend ou máscara. Roteiro 24 lê vtable 005DC6EC e alvos ainda desconhecidos; confirmar assembly das fronteiras. Roteiro 25 separa geometria de quadrilátero de 0051EBD0 e família de intensidade 00422E30 (<256); NativeQuadRasterDispatch porta a fronteira. NativeIntensityPixel porta mistura por delta signed /255 (BGR24/BGRX32) e soma de escalas packed /15 (565/555), chaves e byte X, a partir do inicializador 00546D70; NativeSourceAlphaPixel porta kernels de mesma cor 12/13, modulação alpha/global e diferença do copy >=256; NativeSurfaceColorLayout porta máscaras DirectDraw, COLORREF→chave e upload alpha 10/11 (packed + nibble)/12 BGRA/13 RGBA; seleção +E0 e vínculo YGA ainda pendentes. NativePackedAlphaPixel porta 10/11 same-format (produtos /255, alpha/storage preservados) e 10->3/11->4 (q/15), base same-format copia três bytes. NativeQuadScanlines porta candidato de scanline 20 bits (0052CF10/00433150), incluindo arredondamentos, flag de divisor e clipping. NativeBgr24QuadRaster combina esse sampler com cópia/chave/mistura em CPU; domínio convexo não degenerado. ABI, assembly e comparação pendentes; demais formatos e máscaras não ligados. Roteiro 25 inclui inicializador e janelas dos kernels para confirmação assembly. [Contrato](../../../RE/docs/research/native-quad-raster-contract-2026-11-24.md). [Contrato](../../../RE/docs/research/native-surface-copy-contract-2026-11-24.md).
  Confirmar cadência e pixel blending com capturas Windows; não traduzir contadores estáticos em milissegundos sem medição.

V17.1 (27/11/2026). O modo `cadence` da coleta 34 registra timestamps de `QueryPerformanceCounter` na entrada da cena e dos dispatchers, filtrados pelo thread e pelos dois pares de chamadas de `0044DD00`. O resumo distingue frames sem despacho, com Update→Draw e com sequência inesperada. A mediana dos intervalos de cena é derivada por thread, e o valor nominal é registrado separadamente. Testam-se localmente, por simulação, os dois ramos, máscaras, filtros, conversão de ticks e frames incompletos. A cadência do executável e a apresentação do buffer ainda aguardam observação no Windows. [Protocolo](../../../RE/scripts/pending/README.md#v01v17--cadência-da-cena-no-roteiro-34).

V17, 27/11/2026. O assembly e a tabela recuperada pela coleta 39
ligaram o caminho YGA à alocação alpha 10–13 e à amostra de cor em (0,0).
O inspetor agora compara o RGB da amostra com a ocorrência de pixels
visíveis no alpha original e informa os formatos possíveis por código
do dispositivo. Conferidos 520 YGAs no DAT, as sete entradas da tabela,
o build e os testes C#. Faltam o consumidor da chave e o formato
efetivamente ativo durante os passes nativos.
[Alocação YGA](../../../RE/docs/research/native-surface-copy-contract-2026-11-24.md#v17-complemento--alocação-do-yga-e-amostra-de-cor-chave-2711).

V17 (27/11/2026, piloto em Proton). Uma cópia do PE com o fingerprint
do inventário e o DAT local iniciou com Proton 9.0 em Xvfb de 800×600.
O teste inicial encontrou dependências de vídeo ausentes. Após copiar
as duas DLLs vkd3d da instalação do Proton para system32 e syswow64
no prefixo isolado, o executável exibiu menu e duelo de demonstração.
Em três entradas de `0044DD00`, GDB observou vtable `005DC6EC`,
formato 3 (RGB565) e `+78h=0` no destino. As imagens e o log seguem
privados em `scratch/native-runtime/`. A origem da seleção, o compositor
efetivo e a cadência em Windows continuam pendentes.
[Amostragem reproduzível](../../../RE/scripts/regression/README.md#41--v17-formato-da-superfície-da-cena-em-wine).

V17.2. Em duas demonstrações do original no Proton, o roteiro 46
registrou 360 entradas por preset. Em cada amostra, 344 entradas
despacharam Update→Draw com máscaras iguais e 16 entraram na cena
sem os dois despachos durante as transições. No ramo regular, as
medianas foram 33,29 ms no padrão e 16,72 ms com `-speedy`, sob GDB.
A comparação em Python conferiu as sequências e os contextos dos
ramos em todas as entradas. Ainda faltam a medição da apresentação
do buffer e a coleta equivalente no Windows.
[Medição e limites](../../../docs/architecture/native-visual-contract.md#cadência-observada-em-proton).

V17.3. O roteiro 47 acompanhou 120 entradas regulares por preset,
do frame da cena ao retorno de `BltFast` em DirectDraw. Cada
entrada teve um blit de 800×600 em (0,0), com retorno zero.
A mediana entre chamadas foi 33,26 ms no padrão e 16,57 ms com
`-speedy`, sob GDB. A verificação em Python conferiu a ordem,
o contador do laço, os argumentos e os retornos dos 240 blits.
Continuam pendentes a exibição efetiva, os caminhos de transição
e a comparação em Windows. [Entrega do buffer em Proton](../../../docs/architecture/native-visual-contract.md#entrega-do-buffer-ao-directdraw-em-proton).

V17.4. O roteiro 48 mediu a saída no Xvfb sem anexar GDB. Em dez
segundos por preset, o servidor registrou 300 notificações de
800×600 no padrão e 600 com `-speedy`. As medianas pelo relógio do
servidor foram 33 e 17 ms. A verificação em Python conferiu todos
os retângulos e a progressão dos timestamps. O teste cobre o
servidor virtual. Ainda faltam a exibição física e a comparação
com o caminho do Windows.
[Notificações de desenho em Xvfb](../../../docs/architecture/native-visual-contract.md#notificações-de-desenho-em-xvfb).

V17.5. No ramo 10→3 de `00422E30`, o roteiro 59 registrou
138 faixas consecutivas dentro do buffer RGB565 e 6.022 pixels
com alteração entre a entrada e a saída das faixas. Falta
confrontar as cores de entrada com o resultado do compositor
e do modelo C#. [Recorte em Proton](../../../RE/docs/research/native-quad-raster-contract-2026-11-24.md#recorte-vertical-do-impacto-em-proton).

V17.6. O roteiro 60 comparou 144 pixels de uma chamada 10→3
do impacto em intensidade 224 com `NativePackedAlphaPixel`.
Os resultados RGB565 coincidiram em todos os pontos, com
71 amostras de cor-chave e 57 pixels cujo conteúdo mudou.
O comparador .NET aceita o mesmo formato de traço para 11→4.
Ainda faltam outras intensidades, o caminho base e amostras
do par 11→4. [Validação dos pixels](../../../RE/docs/research/native-surface-copy-contract-2026-11-24.md#validação-de-pixels-do-par-10-para-3-em-proton).

V17.7. O compositor base 10→3 usa o nibble diretamente
como peso. O helper `NativePackedAlphaPixel.ApplyBaseToRgb565`
coincidiu com os 144 pixels capturados pelo roteiro 61 em
intensidade 256. O teste cobre o helper em execução e deixa
em aberto a rasterização do cliente e o par 11→4.
[Validação do caminho base](../../../RE/docs/research/native-surface-copy-contract-2026-11-24.md#validação-do-caminho-base-10-para-3-em-proton).

V17.8. O roteiro 60 passou a aceitar uma intensidade
selecionada. A comparação .NET conferiu todos os 288
pixels amostrados nas intensidades 32 e 128 em Proton,
incluindo casos fora da chave cujo alpha efetivo ficou
zero após a quantização.
[Amostras adicionais](../../../RE/docs/research/native-surface-copy-contract-2026-11-24.md#amostras-de-intensidade-32-e-128).

V17.9. Em Proton, `NativeQuadScanlines` coincidiu com
os texels selecionados pelo ramo 10→3 em impactos alinhados
aos eixos e dentro do canvas. As amostras cobriram escalas
diferentes e usaram a flag de divisor da chamada original.
O roteiro 62 reproduz a comparação. Ainda faltam outros
quadriláteros e o par 11→4. A comparação no caminho base
10→3 conferiu 144 texels em um impacto 1:1, com intensidade 256.
[Seleção de texels](../../../RE/docs/research/native-quad-raster-contract-2026-11-24.md#seleção-de-texels-do-impacto-em-proton).

V17.10. No teste em Xvfb de profundidade 15, o descritor
da superfície de duelo chegou ao DirectDraw sem formato de
pixel explícito. O retorno para a mesma interface trouxe RGB565
e pitch 1600. O roteiro 41 agora registra o ponteiro usado na
correlação. A execução 11→4 depende de um backend que exponha
RGB555 para essa superfície.
[Negociação do formato](../../../RE/docs/research/native-surface-copy-contract-2026-11-24.md#seleção-do-formato-pelo-directdraw-em-proton).

V17.11. As coletas do kernel 3→3 compararam 288 texels
em dois quadriláteros inclinados dentro do canvas. As coordenadas
coincidiram em C# e no original em Proton. Recorte lateral
e escrita da cor seguem em aberto para esse kernel. O roteiro
63 reproduz a comparação.
[Amostragem inclinada](../../../RE/docs/research/native-quad-raster-contract-2026-11-24.md#quadrilátero-inclinado-em-rgb565-em-proton).

V17.12. A sonda 63 passou a comparar a escrita RGB565
do compositor base 3→3. Duas amostras somaram 288 valores
conferidos, com 200 preservações por cor-chave e 87 alterações
no destino. O compositor 3→3 com redução de intensidade ainda
precisa dessa comparação.

V17.13. No compositor 3→3 com intensidade 32 e 224, os 288
texels e valores RGB565 coincidiram com os modelos C#.
Houve 264 amostras de cor-chave e 22 alterações no destino.
[Intensidade reduzida](../../../RE/docs/research/native-quad-raster-contract-2026-11-24.md#intensidade-reduzida-em-rgb565-em-proton).

V17.14. Em um duelo individual no Proton, um ataque direto
adversário produziu um impacto 10→3 que atravessou a borda
inferior. Os 288 texels amostrados em duas chamadas nas
linhas 593 a 599 coincidiram com o modelo C#. Recorte lateral e superior
seguem em aberto.
[Recorte vertical](../../../RE/docs/research/native-quad-raster-contract-2026-11-24.md#recorte-vertical-do-impacto-em-proton).

V17.15. A configuração `-win` com Xvfb de 8 bits levou o
original a alocar a superfície da cena em RGB555. O GDB
confirmou o par 11→4. Na intensidade 224, os 144 valores
em execução coincidiram com o modelo C#. O caminho base
11→4 permanece em aberto.
[Configuração e resultado](../../../RE/docs/research/native-surface-copy-contract-2026-11-24.md#rgb555-com-display-indexado-em-proton).

## V18 — Áudio e vozes

<a id="v18"></a>

Integração gráfica inicial: DuelAudioPlayer abre Voice.dat adjacente ou --voice-dat, recursos originais por nome, cues de apresentação, música menu/duel1. --no-audio/--no-music. Associações provisórias, tabela de descritores ausente; vozes, música dinâmica e validação desktop pendentes.
  Reproduzir vozes/áudio a partir dos arquivos locais do usuário (a opção `--mute-joey` só configura a política; ainda não existe player), preservando a apresentação clássica. NativeJoeyReaction porta índice de descritor e parâmetro de duração (decompilação), sem player; tabela de nomes e x87 no roteiro 27. V18.1: NativeAudioRouting distingue Internal/Stream, volume e transição; NativeWaveInfo valida RIFF. --inspect-voice-dat e --review-voice= permitem inspeção e reprodução isolada por nome real, sem mapear IDs ou bloquear duelo. Roteiro 28 retornou 129 rejeições RIFF, reproduzidas no Voice.dat local. A inspeção e o player isolado reconhecem a variante PCM observada por tamanho e estrutura, com 106/131 entradas aceitas. Raylib decodificou joey_01.wav usando ALSA nulo. Restam 24 WAVs com quadro estéreo incompleto e uma entrada acima do limite do Archive. Escuta real pendente. V18.2: NativeDuelAudioCues porta requests de ativação, invocação especial, break/explosion, início, aviso de turno e Vija; seleção de Stream por diferença de LP em 0044C320. Sem player automático nem nomes presumidos. [Contrato](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md).

V18.3 (27/11/2026). A coleta 27 já continha as duas tabelas de descritores. A verificação no v8 e no PE confirmou 110 entradas Internal e 14 Stream até as sentinelas. Todos os nomes existem no Voice.dat local. A inspeção atual aceita 106 efeitos e falas, mas rejeita todas as 20 entradas da pasta Stream, 19 pela inconsistência PCM e uma pelo limite de tamanho. A música configurada no cliente está entre as rejeitadas. [Mapeamento e limites da inspeção](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v183--descritores-e-estado-do-voicedat).

V18.4 (27/11/2026). As 24 entradas que falhavam por alinhamento têm PCM estéreo de 16 bits com dois bytes restantes depois do último quadro completo. O adaptador de decodificação remove essa amostra isolada apenas na variante do contêiner do Voice.dat e preserva o tamanho declarado na inspeção, que validou 131/131 entradas. A música passa a decodificar em blocos, com buffer de origem retido pela vida do stream. O smoke Linux com ALSA nulo avançou a reprodução de menu e duelo, inclusive após GC compactante e troca de faixa, e tocou `card_move.wav`. Ainda falta escuta no Windows e comparação de seleção, transição e volume com o original. [Contrato e validação](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v184--quadros-pcm-e-streaming-no-cliente).

V18.5 (28/11). Captura Windows privada de 90 s (2700 frames, 1249 eventos, zero perdas/erros): CE/CF de Set e Summon pedem Internal 0F antes do primeiro Update da viagem; 91 de revelação no campo pede 10; 72 pede 0D no primeiro Update do brilho. A viagem chega a 256 em oito updates e confirma o descritor no nono. Set começa no offset 9 (três amostras) e Summon no 11 (duas amostras de mão); 22/33 updates respectivamente. O cliente passa a tocar card_move na primeira amostra e conserva a pose terminal até a fronteira observada; não generalizar o atraso para outros opcodes. Ativação previamente baixada tem espera variável (inclui fala), não fixada neste recorte. CI e comparação local pendentes; badge inalterada. [Evidência](../../../RE/docs/research/native-basic-placement-cadence-2026-11-28.md).

V18.6 (28/11). Segunda captura Windows: Change of Heart da mão, transferência e tributo. CF usa 8 amostras + commit, raw 7/0F, voz 57 antes de 72/0D; 83 gira 180° em 8 updates, 8F move magia ao GY; CE->6F repete offset 11 após tributo. Assembly 0048708E confirma ikenie no contador pós-update 0x88. Cliente compartilha o renderer de placement na viagem CF, toca card_move no primeiro Update, conserva commit e cue de glow sem atravessar estágios; som do tributo cruza 0x88. Voz/gate local, ordem reação CPU, revelação baixada, transferência e GY seguem pendentes; nenhum atraso fixo inventado. [Evidência](../../../RE/docs/research/native-basic-placement-cadence-2026-11-28.md). CI e validação local pendentes.

V18.7 (28/11). 91 revelação no campo: snapshot face-down pré-mutação, 8 amostras + commit, cue card_open na primeira amostra; não virar cartas já abertas. Seletor 004030F0 e produtor CF 00405CB0 identificam reaction04/57 após viagem (CPU reaction07 antes da viagem permanece). Manifesto reaction04 tem header 12; compositor e nome do descritor aguardam confirmação. Sem mudança de Core/fila, badge ou duração de voz. [Evidência](../../../RE/docs/research/native-basic-placement-cadence-2026-11-28.md). CI/cliente pendentes.

A coleta 76 fechou o nome do áudio, o seletor do header 12 e o
predicado de término de reaction04. Os quadros de composição e a
validação Windows do coletor continuam pendentes.
[Evidência V18.7](../../../RE/docs/research/native-basic-placement-cadence-2026-11-28.md#v187--descritor-e-término-de-reaction04).

A ativação local de magias genéricas agora apresenta o indicador
`Spell activated` após a viagem ou revelação e antes do brilho. O
playback usa `Joey_51.wav` do Voice.dat local quando o áudio está
disponível. Quando o áudio falta ou está desabilitado, a etapa visual
termina normalmente. A CPU conserva a reação anterior à viagem.
O indicador é desenho próprio do cliente.

## V19 — Fidelidade sistemática das demais telas/efeitos

<a id="v19"></a>

Depois da fatia carta/ATK/DEF, sem congelar o progresso funcional da alpha.

## V20 — Banco coin (00457520)

<a id="v20"></a>

Bundle 16 recebido; NativeCoinTimeline porta relógio 96/128, bits/defasagem, centros e escala. NativeCoinPassLayout recupera keys 0/1/2, recortes de giro/sombra, âncoras, halo e fade global, sinaliza ramo scratch/reflexo; SQLite v3 confirma coin.txt (14/4 divisores) e dimensões dos seis assets. NativeCoinResources e --review-coin=COUNT,BITS,X,Y,HIGHLIGHT renderizam passes 0/1/2 isoladamente com captura F12; NativeCoinExtraLayout confirma brilho key5 (cinco fases) e plano de scratch 3/4; review desenha brilho, exporta plano de reflexo sem inventar máscara. Remap, +94/+A0 e composição nativa pendentes. Ponte A03 exercitada pelo console lab (coin), sem produtor de carta ou RNG; não contar como gameplay real. [Draws](../../../RE/docs/research/native-bank-effect-draws-2026-11-24.md).
  Rotas brutas E0/E1 (índices 8E/8F) confirmadas por coleta 29; corrigido NativeEffectCommandRouting e testes. Produtores/RNG ainda não mapeados. [Auditoria](../../../RE/docs/research/native-visual-dispatch-opcode-audit-2026-11-25.md); [contrato](../../../RE/docs/research/native-coin-dice-break-contract-2026-11-23.md).

## V21 — Banco dice (00456B90)

<a id="v21"></a>

Bundle 16 recebido; NativeDiceTimeline porta 128 updates, mutação no Draw, bancos, recortes, sombra e fade; --review-dice exige DAT. Remap/blend pendentes; ponte A03 pelo console lab (dice) com Draw cacheado por contador, sem produtor de carta; não contar como gameplay real. [Draws](../../../RE/docs/research/native-bank-effect-draws-2026-11-24.md).
  Rotas brutas E2/E3/E4 (índices 90/91/92) confirmadas pela coleta 29. [Auditoria](../../../RE/docs/research/native-visual-dispatch-opcode-audit-2026-11-25.md).

V21.1. O SQLite v14 associa o callback primário `0058CA70`
a Graceful Dice (1203) e Skull Dice (1204). No assembly, o callback
chama `005BDDB0(6)` e soma 1 ao retorno. Após verificar o bit 2
em `contexto+4`, resolve o resource ID e emite `E2` para Graceful
ou `E3` para Skull na chamada `0058CAF1 → 005B9170`. O valor
sorteado é o segundo argumento, a região é o terceiro e o quarto é
zero. O bit 15 do comando vem do lado do contexto.

Em `005A5DA4`, o ramo associado a Blind Destruction (1536) na
varredura de cartas emite `E4`. Também passa `005BDDB0(6) + 1`
como segundo argumento. O terceiro vem do índice de magia/armadilha
somado a 5 em `005A5D4C`. Esse vínculo foi rastreado estaticamente.
O handler comum `0040A6A0` lê o segundo argumento como índice
do banco e repassa a região ao construtor. O construtor inicia o
contador em `-256`. O Update soma 8 por chamada e libera o gate
a 768, o que prevê 128 Updates.
[Coleta em duelo](../../../RE/scripts/pending/README.md#v21--comando-e-cadência-do-dado-em-duelo-69).

V21.2 (28/11). Graceful Dice passa pelo produtor legal do jogador
e da CPU. O Core sorteia uma vez e envia a face ao renderer após
gastar a carta. O Alpha exibiu face 3 e o bônus de +300/300 em
Axe Raider com o DAT real. O cenário C# confirmou mão, Set
anterior e expiração do bônus. Build, 51.773 checks e testes dos
geradores passam. A cobertura de 00456B90 é Partial. Comparação
de E2 no original e produtores E3/E4 ficam pendentes.
[Contrato e validação](../../../RE/docs/research/native-coin-dice-break-contract-2026-11-23.md#v212--produtor-jogável-de-graceful-dice).

## V22 — Remoção break (00450FD0)

<a id="v22"></a>

As coletas 16 e 29 sustentam o modelo de cinco partículas e a dispersão da carta. A rota bruta `79 → 4F → 00404B40` identifica Break. Explosion usa `7C → 52 → 00405190`. A reconciliação de #160, #168 e #186 reúne o divisor inteiro, a orientação antes da partição 4×2, a revisão de campo com miniatura ou verso do DAT e o snapshot de batalha com slot FF. A consulta de liberação de Break deixa de bloquear após quatro updates, enquanto o objeto permanece ativo por 16.

`--review-break` é uma revisão isolada. O compositor nativo +AC/+C, a leitura da ocorrência antes da mutação, a integração via A03 e a comparação gráfica permanecem abertas. `00450FD0` é Partial no recorte vivo V22.3: causa de remoção orienta Break de monstros/S/T por efeito, Explosion preservada para batalha. Materiais de fusão, ritual e tributo têm causas separadas; review e composição pareada permanecem pendentes. [Contrato e revisão](../../../RE/docs/research/native-break-field-review-2026-11-25.md)

O App adia a contagem visível do cemitério enquanto a etapa de tributo
está na sequência de apresentação. Enquanto aguarda, o snapshot retém
a carta no slot com sua posição e face anteriores. Quando a etapa começa,
o próprio efeito assume o desenho. A validação gráfica pareada do tributo
continua pendente.

## V23 — Corrente (0041F870)

<a id="v23"></a>

NativeChainTimeline porta estados e seletores de 0041F810/830/870; comandos brutos 0A/0B (índices 08/09; produtor 005BA230) e espera 128 não equivalem a bloqueio contínuo. Roteiro 17 e manifests v3 confirmam lista de sprites, recortes e geometria dos dígitos. Revisão isolada `--review-chain=` usa DAT, contagem manual e compositor diagnóstico. Integração à fila e comparação de pixels pendentes. [Contrato](../../../RE/docs/research/native-chain-affect-contract-2026-11-24.md).

V23.1 (27/11/2026). A revisão em Xvfb com o DAT local produziu cinco
pares F12, um por acionamento. Um F7 adicional em contador 128 manteve
contador, seletor e pixels. F5 seguido de F7 avançou a 132 e trocou o
seletor de 25 para 14, com mudança de pixels. O contador 192 removeu
o indicador e restaurou o canvas inicial pixel a pixel. O teste cobre
a revisão manual do cliente. A fila do duelo e a comparação com
quadros do executável original continuam pendentes.

V23.2: assembly do produtor 005BA230 confirma emissão de todos os elos com número 1-based, e liberação do topo antes de cada resolução. Integrar somente quando fatos reais de formação e resolução estiverem disponíveis. [Produtor](../../../RE/docs/research/native-chain-affect-contract-2026-11-24.md#v232--início-e-liberação-por-elo-2711).

V23.3 (29/11/2026): integração ao duelo, sobre a corrente real (C06).
- O Core emite dois comandos só de apresentação:
  - `ShowChainLinksCommand`, uma vez, quando a corrente fecha com 2 ou mais
    elos (estados 7–8 de `005BAFD0`, opcode 0A por elo, números a partir
    de 1);
  - `ReleaseChainLinkCommand`, antes de cada resolução, do topo para a base
    (`005BB720` caso 1, opcode 0B).
- O App (`DuelChainPresentation.cs`) cria um `NativeChainTimeline` por elo,
  centrado na zona de Magia/Armadilha, e avança no relógio nativo.
- O gate de apresentação segue o original:
  - o 0A libera depois de 5 updates (`00408A40`);
  - o 0B só libera quando nenhum indicador bloqueia (`0041F570`), isto é,
    quando o elo solto terminou de 128 para 192.
- Os 26 bitmaps do `chain.txt` têm fundo vermelho puro (255,0,0), a cor do
  pixel (0,0). A chave verde diagnóstica deixava esse fundo opaco; agora é
  usada a chave pela cor do canto, também na revisão isolada.
- A intensidade dos dígitos continua com alpha linear diagnóstico.
- Conferido no App com Trap Hole e Torrential Tribute (`scratch/v33/ch3`):
  - os indicadores 1 e 2 aparecem sobre os dois elos;
  - o 2 solta e resolve primeiro, depois o 1.
- Status do `0041F870` no inventário: `Partial`.

V23.4 (29/11/2026): a sonda 82 (`RE/scripts/regression/82-wine-chain-link-frames.gdb`)
registrou sob Proton uma corrente real da demo CPU×CPU, com um efeito de
monstro como elo 1 e Skull Dice como elo 2.
- Os indicadores não nascem juntos: o elo 2 surge quando o elo 1 está no
  contador 20, isto é, 5 updates depois. Cada 0A é um comando da fila e só
  libera após 5 updates (`00408A40`).
- O App agora escalona igual: o elo *i* começa 5·*i* updates depois do
  primeiro, e o comando de mostrar dura 5 updates por elo.
- Ao soltar, o elo do topo vai de 128 a 192 em passos de 4 (16 updates)
  antes de o efeito resolver; o elo seguinte só sai depois.
- Os números ficam centrados na carta do elo, também em zona de monstro.
  No Core, efeitos de monstro ainda não são elos (C06).
- Pendente: comparação pixel a pixel do indicador num mesmo contador.

## V24 — Destaque contextual affect (0040E260)

<a id="v24"></a>

NativeAffectTimeline porta fase, reset por identidade visual e ramo recuperável de vínculos. Foco por hit-test e comandos brutos 1F/21 (índices 19/1B). O roteiro 17 e o DAT confirmam scratch 50×50, recortes verticais com wrap e recomposição por troca de seletor. O PR #139 porta o plano de composição e testa a ordem dos passes. Faltam ramos de vínculos, compositor e validação em tela. V24.2 corrige reset por Draw (0040E288); viagem específica de equipamento separada em V32. V24.3 confirma Jar key2 nos dois sentidos, TER key4 no próprio foco, distinção de resource consultado nos links e os ramos campo/poder. Roteiro 58 para três jump tables e callback Spellbinding Circle. [Evidência](../../../RE/docs/research/native-affect-scratch-2026-11-24.md).

V24.4: Affect integrado ao duelo: projeção de vínculos reais pelo Core, equipamentos, campo, aura e restrições já modelados. Foco por ocorrência; somente extremos revelados, sem novo gate. Scratch com atlas de 32 fases e máscara azul aproximada do DAT. Instant mantém ícone estático. Roteiro 58 e relações contínuas não modeladas permanecem pendentes; sem pixel-perfect. Draw Partial.

## V25 — Ativação alternativa (00450AD0)

<a id="v25"></a>

Bundle 18 recebido: NativeAlternativeActivationTimeline.Sample porta carta grande, escala/fade e glow herdado; revisão --review-alternative=ID,CATEGORY com DAT. Integração A03 e comparação pendentes.
  NativeAlternativeActivationTimeline: -128, passo 16, 33 Updates, som em entrada zero, centro 525/300, camada 0x110; rotas brutas 72/73/1E (índices 48/49/18; coleta 29). Produtores e [auditoria](../../../RE/docs/research/native-visual-dispatch-opcode-audit-2026-11-25.md). [Contrato](../../../RE/docs/research/native-alternative-activation-exclusion-2026-11-24.md).

V25.1: wrappers 72/73 e três chamadores de 73 confirmados por assembly no v7; Graverobber (duas rotas) e Crush Card. Não aplicar a ativações comuns. [Produtores](../../../RE/docs/research/native-alternative-activation-exclusion-2026-11-24.md#v251--produtores-identificados-de-7273-2711).

V25.2. O replay local contém uma ativação `0x73` de
Lightforce Sword. Em Proton com `-speedy`, o roteiro 66
observou a criação com retorno `0040704D`. O modelo C#
coincidiu nos 33 contadores de entrada do Update e no
terminal 400. Houve 32 chamadas de Draw, com contadores de
−112 a 384. O primeiro Draw ocorreu após o primeiro Update
e a desativação encerrou a sequência. A captura cobre
esse replay. Faltam os gatilhos em duelo ao vivo e as rotas
`0x72` e `0x1E`.
[Roteiro 66](../../../RE/scripts/regression/README.md#66--v25-cadência-da-ativação-alternativa-em-replay).

## V26 — Exclusão (0043DBE0)

<a id="v26"></a>

Bundle 18 recebido: NativeExclusionTimeline porta 24 Draws, ordem mini/feixes/partículas/halo, fim e mascaramento; revisão --review-exclusion=ID,HEX (oculto exige ID 0). Remap/blend e integração A03 pendentes.
  NativeExclusionStart: descritor, argumento mascarado face-up, contador 64 e camada 0x120. Update vazio, Draw e produtor não mapeados. Não inventar duração nem disparar para todo banimento. Roteiro 18; mesmo contrato.

V26.2: gate +4 sempre falso (0043DBD0), manifesto e dimensões DAT conferidos. Review F5 por Draw. Produtor ainda não encontrado; roteiro 34 modo exclusion pendente. Não ligar automaticamente a banimento ou material de fusão.

V26.3. No PE, a chamada direta ao construtor `0043D810`
fica em `0043D496`, dentro de `0043D440`. A tabela
`005DAC74` aponta para essa rotina no slot `+18h`.
`0043D090` instala a tabela e é chamado para o objeto
embutido em `+3A0h` em `0044C978`. `0043D440` lê o
descritor por `00418B50` e encaminha a instância ao
registro `0044BAD0`. Isso delimita o produtor imediato.
Falta uma chamada observada ao slot virtual para ligar o
efeito a um evento do duelo.

V26.4. Em Proton, o roteiro 65 observou a inicialização da
zona `0x0F` dos lados 0 e 1 nos offsets `+3A0h` e
`+800h` do gerenciador. Os dois receptores usaram
`005DAC74`, com `0043D440` no slot `+18h`. O assembly
localiza o despacho em `0041E829`: `0041E7B0` percorre
as zonas `0x0C…0x0F` de ambos os lados e chama esse slot
quando há uma movimentação pendente cujo predicado `+4h`
retorna falso. Para `0x0F`, `0041CF60` devolve o receptor
confirmado pelo GDB. A cena chama esse despachante em
`0044DD50`, entre Update e Draw, no ramo observado em assembly.

Uma demonstração separada registrou 73 transferências em
`0040CDB0`. Nenhuma tinha destino `0x0F` e o método
`0043D440` permaneceu sem chamadas. O vínculo de uma
movimentação real com destino `0x0F` ao despacho ainda
precisa de captura positiva.
[Roteiro 65](../../../RE/scripts/regression/README.md#65--v26-associação-das-zonas-de-exclusão).

V26.5: BanishCommand aplicado emite observação da movimentação, liga efeito não bloqueante à zona 0F. Tabela 005DB5F0 do v7 confirma (762,308)/(292,292). Deck/mão mascarados, cemitério público; 24 Draws e terminal retido por uma amostra. Rota inferida pela associação do produtor 0043D440/0041E829, ainda sem captura positiva. Não estender a destruição de batalha ou materiais de fusão. Blend aproximado e som pendente. Draw Partial.

V26.6. O controle em Proton registrou 11 despachos em
`0041E829` com destino `0x0E`, seis no lado 0 e cinco
no lado 1. Todos encaminharam o argumento da movimentação
pendente ao slot `+18h` do receptor. O último despacho
precedeu o Draw da cena no mesmo ciclo. O contêiner de cemitério
resolveu `0043C5A0` e a sonda não registrou exclusão.
O baralho temporário para provocar banimento foi
rejeitado pelo jogo. O save de teste não tinha as duas
cartas escolhidas. O roteiro 34 passou a registrar
separadamente chegadas à zona `0x0F` em `0043D440`.
A captura positiva continua pendente. O roteiro atualizado
passou pelos testes offline e aguarda execução no Windows.

## V27 — Layerfont A (00455FF0)

<a id="v27"></a>

Modelo Draw +4 módulo 256, modo 5/7, âncora 788/588, intensidade por C; revisão isolada com DAT. Compositor e integração em modo nativo ainda pendentes; roteiro 19. [Contrato](../../../RE/docs/research/native-layerfont-help-2026-11-24.md).

## V28 — Layerfont B (00456360)

<a id="v28"></a>

Modelo Draw de entrada/saída condicionado a 005BDAD0/0044BA10, modo 3; revisão isolada, dimensão/compositor provisórios. Roteiro 19, mesmo contrato.

## V29 — Ajuda (0045E4A0)

<a id="v29"></a>

Roteiro 19 recebido no SQLite v2: NativeHelpTimeline porta request por update, gates, identidade 0x3FFF, escala vertical em 4 updates, clamps e âncora contextual. NativeHelpMailbox e NativeHelpProducers portam last-write-wins e precedência de requests de posição, batalha, hover, invocação normal e custo (decompilação dos produtores; não duplicam regras). Faltam textos/remap dos IDs, manifest help.txt, resolução/medidas DAT, compositor +4C e integração de apresentação. Não repetir coleta 19; não contar modelo isolado como Draw. [Contrato](../../../RE/docs/research/native-layerfont-help-2026-11-24.md).

V29.2 (27/11/2026). A inspeção do DAT passou a listar as 24 chaves da ajuda contextual por ordem do manifesto, com as dimensões e os idiomas disponíveis por chave. O resolvedor padrão passa o índice adiante sem alteração. Os cinco bancos ocidentais estão completos e oito variantes japonesas estão ausentes. Faltam compositor, entrega do contexto e validação no original. [Banco e resolvedor](../../../RE/docs/research/native-layerfont-help-2026-11-24.md#v292--banco-de-ajuda-e-resolvedor-padrão).

V29.3. Em Proton 9.0 Beta, clicar em Flame Cerebrus na mão
com o campo próprio vazio exibiu o aviso de tributo. Apenas
posicionar o cursor sobre essa carta ficou sem aviso no piloto.
O roteiro 70 registrou a chave 0 em `0045E240`, com retorno
`005AAD94` do caminho de invocação, e o descritor `0x8117`
(lado 1, região 11, índice 4).

As duas capturas registraram Draw em todos os contadores de 0 a
256, de 4 em 4. O Draw continuou em 256 enquanto a solicitação
era renovada. Ao mover o cursor para fora da mão, o objeto fechou
com solicitação `-1`. Foram 139 e 196 Draws ao todo, com durações
de permanência diferentes em cada piloto. A evidência cobre a chave
0 e sua transição, com as demais chaves e a composição pendentes.
[Reprodução](../../../RE/scripts/regression/README.md#70--v29-aviso-de-tributo-na-ajuda-contextual).

V29.4: primeira integração em revisão no cliente para rejeição de alvo nos seletores de magia/equipamento já existentes, com key 9, asset 179×38 e timeline nativa. Gating adaptado e compositor aproximado. Build/CI e teste interativo pendentes; cobertura não promovida antes da validação. [Evidência](../../../RE/docs/research/native-layerfont-help-2026-11-24.md#v293--primeira-integração-de-ajuda-no-duelo-2711).

V29.5 (28/11/2026). O PR #263 incorpora a captura de tributo da main e liga a chave 0 a uma tentativa de invocação normal sem tributos suficientes, pela consulta de legalidade do Core. Hover sem clique não solicita a ajuda; sair da carta, mudar a ocorrência ou perder a elegibilidade encerra o pedido. O DAT v14 confirma help01_e.yga, 179×38; o descritor de mão usa região 11 e índice do slot. A geometria usa a mão projetada e a altura do banco grande. Sem gate, mutação de regras ou fila adicional. CI e revisão interativa do novo recorte ainda pendentes; cobertura não promovida.

V29.6 (28/11). PR #263 reconciliado com main. O Xvfb a 800×600
com DAT original mostrou o aviso de tributo no clique em Red-Eyes
e a saída ao perder foco. O piloto anterior do original observou
o mesmo aviso em Flame Cerebrus. Na seleção de Mystical Space
Typhoon, o Alpha mostrou a chave 9 acima de Axe Raider e continuou
aguardando um alvo. Chave e geometria foram conferidas com o
assembly/DAT. A captura dessa chave no original fica no roteiro
75. Build, 51.773 checks com DAT e testes da badge passaram.
Draw 0045E4A0 passa a Partial.
[Comparação](../../../RE/docs/research/native-layerfont-help-2026-11-24.md#v296--validação-do-cliente-e-comparação).

V29.6 (30/11/2026): todas as mensagens. `NativeHelpResources.ResolveAll` resolve as 24 chaves,
exigindo que a linha N do manifesto seja `helpNN+1_?.yga`. `NativeHelpKey` nomeia cada chave pelo
comentário Shift-JIS do manifesto (decodificado em cp932) e pela imagem inglesa; a chave 4 é
`help05_e.yga`, "Activation conditions have not been met.". O Core expõe motivos de recusa
(`Duel.Refusal`, `RefusalReason`) a partir do mesmo estado das regras; o App só mapeia motivo →
chave. Um clique que não inicia nada (mão sem ação, carta setada sem comando nem seleção, monstro
próprio sem mudança de posição ou ataque) guarda a ocorrência; o aviso fica enquanto o ponteiro está
nela e o motivo persiste. A altura (38) é validada para todas; a largura varia por mensagem.
Conferido no App (scratch/help, entrada liberada só na captura): chaves 1, 2 e 4. Pendentes: produtores
de 10, 13, 14, 15, 16 e 21; ordem nativa entre motivos (inferida); captura nativa.

## V30 — Vija / Destiny Board (004584C0)

<a id="v30"></a>

NativeVijaContract porta inicialização e predicado virtual +4 para ambos os modos; NativeVijaResources preserva manifesto e parâmetros de atlas. Roteiro 20 recebido: NativeVijaTimeline porta ordem dos passes, centros, fade, scratch e deformação por linha, 97/177 Draws. Máscara +98/remap e renderer ainda pendentes; não bloquear A03. [Contrato](../../../RE/docs/research/native-vija-selection-origins-2026-11-24.md). Roteiro 20 recebido: centros estáticos V11 em NativeSelectionOrigin; descritor D requer ajuste X vivo, sem assumir zero. Ver [handoff](../../../RE/docs/research/pending-bundles-handoff-2026-11-24.md).

## V31 — Bust-up de reações do Joey

<a id="v31"></a>

Modelo de roteamento de dano 00403900, distinção som-only/bust-up 00402E00, duração raw 00416B80. O roteiro 27 recuperou a tabela de severidade→manifesto e as vtables das cenas. NativeJoeyCinematicRouting porta 00403310 (ATK original, lado, códigos de evento e duas falas), 004152D0 e 00415C90 (start/result e variantes RNG). A integração com o cliente continua pendente. [Contrato](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md).

V31, 27/11/2026. A coleta 35 confirmou os pares Update/Draw das
quatro famílias no assembly e recuperou o gate `00416BB0`. Esse
predicado devolve o byte ativo em `obj+04h` quando `obj+1Ch` está
habilitado, e zero nos demais casos. O Update compartilhado `00456730`
soma 8 ao contador de `obj+10h`. No caminho habilitado, o Draw de reação
`00416BC0` usa a superfície temporária de `005F2FB8+38Ch`. Sua
inicialização recebe 800×600 em `00416C29`, e `00416C45` chama o
slot `+0Ch` do destino. Posições dos elementos, ordem completa de
composição e comparação em execução ainda pendem. A coleta foi
importada no snapshot privado v9.

V31.1. O inspetor do DAT agora reporta o quadrilátero base e sua
origem para os dez bancos de reação. O build, a inspeção do DAT local
e a validação dos vértices e dimensões passaram. O assembly também
mostrou que os pedidos de som e o encerramento por contador/predicado
de áudio acontecem no Draw. Faltam os passes adicionais e uma
comparação pareada. [Geometria e término](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v311--quadrilátero-base-e-término-da-reação-2711).

O modo `reaction` do roteiro 34 registra o ciclo de vida e a chamada
do quadrilátero base no executável, com contadores e IDs de som
antes/depois do Draw. O formato só é lido para a vtable reconhecida.
A execução do roteiro no original segue pendente.
[Coleta Windows](../../../RE/scripts/pending/README.md#v01v31--reação-no-roteiro-34).

V31.2. Em Proton, a demonstração do original confirmou em execução
os oito vértices de origem e destino de `reaction07.txt`, com
superfícies RGB565. Foram observadas 63 chamadas ao Draw base, do
contador 8 ao 504, quando o objeto foi desativado. O SHA-256 da
cópia e do original foi conferido após a execução. Faltam os passes
adicionais, o caminho de duas falas e a comparação pareada com o cliente.
[Evidência e reprodução](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v312--quadrilátero-base-observado-em-proton-2711).

V31.3. Na demonstração em Proton, o roteiro 44 registrou as camadas
da boca e dos olhos de `reaction07.txt`. As quatro variantes e a
ordem dos dois grupos foram observadas, com as posições conferidas
no DAT e as omissões conferidas com o seletor do assembly. O término
ocorreu no contador 520 nesta execução, ante 504 no piloto anterior.
Os demais seletores, a troca de fala e a comparação pareada do
resultado composto continuam pendentes.
[Evidência e reprodução](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v313--camadas-da-reação-observadas-em-proton-2711).

V31.4. O roteiro 45 observou uma reação com duas falas na
demonstração em Proton. O pedido inicial saiu no contador 8.
Após 108 consultas com retorno zero, a primeira consulta aceita
promoveu e pediu a segunda fala no contador 880. O mesmo objeto
foi desativado no contador 1520. A validação em Python conferiu a
sequência e os campos do objeto. A alternância dos seletores de
camada em outras reações e a comparação de pixels continuam pendentes.
[Evidência e reprodução](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v314--troca-de-fala-observada-em-proton-2711).

V31.5. No original iniciado com `-nosound`, o flag de áudio ficou
zerado e uma reação de fala única foi desativada no contador 256.
O assembly confirma que, nesse modo, o predicado de áudio deixa
passar o primeiro Draw que atinge o limiar.
[Evidência e reprodução](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v315--término-com-áudio-desativado).

V31.6. Review isolado `--review-reaction=07` usa base e grupos 1/2
confirmados, passos e predicado de áudio simulado; F12 exporta o
estado pós-step. Lifecycle puro cobre uma e duas falas. Composição
Raylib provisória, reprodução real, outros seletores, ligação à fila
 e captura pareada pendentes. CI e DAT real ainda por validar.
[Contrato](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v316--renderer-isolado-de-reaction07).

V31.7. O busto de abertura (`00415840`, Pending no inventário) foi
observado em Proton antes de pedra, papel e tesoura. A chamada em
`00418149` cria o objeto pela fábrica `00415130`. As duas sessões
avançaram automaticamente depois de selecionar Single Duel.

O assembly mostra que o Update `00415580` soma 4 a `obj+14h` e
solicita a fala `0x10000025 + variante` no contador 128. A consulta
de término em `005C0490` começa com contador maior que 384 e menor
que `0x10000`. Com o áudio desabilitado, o predicado devolve 1 e o
primeiro valor consultado (388) já provoca o salto a `0x10000`.
O Draw limpa o byte ativo em `00415ACB` a partir de `0x10100`.

O roteiro 67 registrou 352 Updates e 352 Draws com áudio (variante
1, salto de 1148 a `0x10000`) e 162 de cada com `-nosound`
(variante 2, salto de 388 a `0x10000`). Os dois Draws terminais
chegaram a `0x10100`. As contagens descrevem essas amostras.
Faltam medir as outras falas e avaliar a composição.
[Reprodução](../../../RE/scripts/regression/README.md#67--v31-gatilho-e-duração-do-busto-de-abertura).

V31.8. O SQLite v14 e o assembly identificam outro contrato para o
busto de resultado (`00416260`, Pending). A chamada `004180DE`
cria o objeto via `00415AF0`. O Update usa o contador `obj+10h`
e solicita `[obj+14h] + [obj+18h]` em `00416214` quando o
contador é 96. Consulta o mesmo predicado de áudio com contador
maior que 480 e menor que `0x10000`. O salto em `00416242`
passa pelo incremento no mesmo Update, portanto o primeiro
Draw após o salto pode receber `0x10004`. A partir de
`0x10080`, o Draw desativa o objeto em `004166C3`.
No Proton 9.0 Beta com `-speedy -nosound`, um duelo individual
terminou por LP zero. O banner de derrota apareceu primeiro. Ao
recusar o salvamento do replay, o roteiro 68 observou o retorno
`004180E3`, resultado 2 e ID de fala `0x1000005A`. Houve 153
Updates e 153 Draws. O contador saltou de 484 a `0x10004` e o
último Draw desativou o objeto em `0x10080`, conforme o assembly.
Um segundo duelo individual, com áudio e o mesmo ID de fala,
saltou de 1504 a `0x10004` e teve 408 Updates e 408 Draws,
com o mesmo terminal. Os dois bustos terminaram sem outro clique.
Vitória, empate e outras falas ainda não foram medidos.
[Reprodução](../../../RE/scripts/regression/README.md#68--v31-duração-do-busto-de-resultado).

V31.9 (28/11/2026). O SQLite v14 confirmou o manifesto start.txt, posições e dimensões dos oito recursos ingleses e o assembly 00415580/00415840. NativeOpeningPlayback separa Update e Draw, pede fala no input 128, aceita áudio a partir de 388, salta para 0x10000 e termina no Draw 0x10100. NativeOpeningBank porta plano de camadas e slide por SAR 5. Review isolado `--review-reaction=start:0` (variantes 0..2), F7, F5, F8 e F12; a boca só é desenhada com tabela explicitamente fornecida, nunca presumida. Testes sintéticos reproduzem as duas contagens observadas (162/352). Roteiro 71 pendente para os valores de 005DA798 e as strings dos três IDs de áudio. Sem execução .NET/DAT nesta sessão, compositor aproximado, sem gate no duelo; cobertura continua Pending.

V31.10 (28/11). Roteiro 71 recebido: tabela 005DA798 = 0,5,6,5; descritores 0x10000025..27 = Joey_01..03.wav. Review usa boca automaticamente e fala real opcional com Voice.dat; sem áudio preserva 162 Updates. Mantenedor confirmou composição anterior após color key. CI, nova captura e escuta pendentes; ainda sem integração live. [Contrato](../../../RE/docs/research/native-opening-bust-2026-11-28.md).

V31.11 (28/11). Busto de abertura ligado ao Alpha vs CPU por tela de apresentação anterior ao Duel Start/deal. O Core e a fila permanecem intactos; a tela usa o mesmo banco/renderer do review, RNG de apresentação, cadência do perfil e áudio sem alterar pitch. Instant pula, Silent mantém animação sem voz, ausência de DAT/áudio não bloqueia. Escape encerra a fala e volta ao menu. RPS ainda não existe no Alpha. O mantenedor confirmou a mesma velocidade das falas e identificou falta de sombra projetada (kage.yga); lacuna registrada sem aprofundar compositor neste marco. CI e validação live pendentes; badge inalterada até aceite.

V31.12 (28/11). SQLite v14 reaberto em modo somente leitura (quick_check=ok). Review de resultado porta Update 00416050 e Draw 00416260: três bancos ingleses, slide do personagem, recomposição e letreiro pelo cosseno nativo. Testes incluem 153/408 pares observados. Roteiro 72 coleta seletor 005DA7E0 e nomes dos IDs 59..5F. Olhos/boca e voz real do resultado ainda não ligados; não presumir a tabela de abertura. Sombra/compositor continuam pendentes, sem aprofundamento agora. Resultado ainda isolado, sem mapear código local ou antecipar o gatilho pós-replay. [Contrato](../../../RE/docs/research/native-result-bust-2026-11-28.md).

V31.13 (28/11). Roteiro 72 completo: 005DA7E0 = -1,0,1,0; IDs 59..5F = Joey_53..59.wav. Review usa grupos 4/5 (olhos) e 6/7 (boca), offset relativo ao personagem, gates de fase e de saída separados; player de voz reutilizado sem alterar pitch. Testes sintéticos dos seletores, coordenadas e nomes adicionados. CI e validação audiovisual pendentes; sem novo gatilho live ou mudança de cobertura.

V31.14 (28/11). Abertura e resultado passaram pelo fluxo gráfico do
Alpha com o DAT original em 800×600. O resultado libera o banner
após a fila e o LP estabilizarem, usa Enter/clique como confirmação
no lugar da decisão de replay e seleciona o banco pelo resultado do
jogador. O Draw terminal devolve o controle ao menu. Xvfb exercitou
derrota sem Voice.dat, vitória Silent com Voice.dat presente,
Escape na abertura e no resultado, retorno com Voice.dat e saída
Instant. O console vivo produziu dano letal pela fila nos testes.
A saída de áudio estava isolada, sem validação auditiva. O build e
51.764 checks com DAT passaram, além dos testes da badge. CI
do novo head segue como requisito de integração.

Os dois Draws passam a Partial, com composição e comparação
pareada ainda pendentes (27/39 no inventário). Os roteiros 71/72
foram consolidados no SQLite v15. O próximo recorte V31 é a rota
de reação durante o duelo.
[Contrato e evidência](../../../RE/docs/research/native-result-bust-2026-11-28.md#v3114--resultado-no-alpha).

V31.15 (28/11). A demonstração em Proton confirmou que a colocação
de Card of Safe Return no lado 1, com orientação 0, pediu a
reaction07 e a voz 0x1000003A. O assembly confirma o gate antes
da colocação e o descritor Joey_22.wav. O Alpha integrou o ramo
genérico de magias da mão do Joey, com o estágio de ativação
existente aguardando o Draw terminal. No Xvfb e DAT real, Sparks
mostrou o busto no contador 128 com a viagem parada no passo
zero. A retomada concluiu a ativação e o dano pela mesma fila.
A reprodução da captura usou a ativação legal pelo console vivo
no turno do Joey. Build e 51.765 checks com DAT passaram.
Partial para 00416BC0. A composição pareada e os outros
produtores continuam em aberto.
[Contrato e captura](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v3115--reação-à-colocação-de-uma-magia-do-joey).

V31.16 (28/11). Confirmados por assembly o gate de E6, a vtable,
os pedidos de áudio, os contadores de entrada/saída e as dimensões
dos dois manifestos de invocação característica. A demonstração
em Proton não produziu os IDs candidatos em 95 segundos. O roteiro
74 aguarda replay dirigido para confirmar tipos, lado e composição.
[Contrato](../../../RE/docs/research/native-joey-reaction-audio-2026-11-24.md#v3116--invocação-característica).

V31.17 (03/12). O App toca a reação de ativação ou revelação em qualquer banco suportado, com os códigos de grupo
1/2/9, 3/8, 10, 4, 11 e 12 do Draw `00416BC0`. A base é recortada pelo quadrilátero do manifesto. Os seletores são
`00402BE0` (lado do Joey, antes da carta) e `004030F0` (outro lado, antes do brilho). A voz vem da tabela de
`Joey_NN.wav`. Com isso, a reaction04 substitui a legenda provisória "Spell activated" do jogador.

Limites:
- A reaction10 (1001/13) só fala e espera; o busto não é desenhado.
- O RNG de apresentação não é o nativo.
- O modo de seis escolhas foi ligado depois, com a regra nativa (`00A577FA`).
- Pixels, sombra e mistura ainda não foram comparados com o original.

Badge inalterada. [Tempo](../../../RE/docs/research/replay-timing-comparison.md#reações-do-joey-no-app-8ª-rodada).

V31.18 (03/12). Reação ao baixar carta do Joey: `00403700` cria a reaction05 com a fala `0x41`, no máximo uma vez a cada
8 turnos, e o voo da carta espera. O modo de seis escolhas de `00402BE0` vale no Battle Phase do oponente
(`00A577FA`). O código 13 da reaction10 (máscara com fundo rolando, `004AD9C0`) continua sem porte até haver quadros
nativos. [Tempo](../../../RE/docs/research/replay-timing-comparison.md#reação-do-joey-ao-baixar-carta-e-modo-de-seis-escolhas-9ª-rodada).

### V05.6 — composição dos glifos em RGB565 no cliente

Implementado no fluxo real do App: cache por atlas/intensidade, chave
0x8D85 em domínio RGB565, escala inteira 10/15 para intensidade 160 e
alpha binário. Nenhuma alteração no Core ou timeline. Checks exaustivos
sintéticos; CI, captura pareada e outros formatos Windows pendentes.
[Contrato](../../../RE/docs/research/native-field-attributes-2026-11-22.md#v056--composição-rgb565-no-cliente).

### V04.8 — geometria nativa no fluxo real do ataque

O App usa NativeRotatedQuad no ataque declarado e um adapter GPU de
cantos inclusivos, preservando vértices fora do canvas. Ângulo de contato
usa o vetor assinado original; mira interativa, timeline, áudio e gate
inalterados. Recorte e raster GPU não equivalem ao compositor nativo;
comparação de pixels e precisão x87 nas fronteiras continuam pendentes.
[Contrato](../../../RE/docs/research/native-attack-life-routing-2026-11-24.md#v048--quadriláteros-inteiros-no-renderer-de-ataque).

V31.x (09/12/2026). Camadas da reação (olhos, boca, mão `te`, suor) passam a usar a chave de cor da
superfície amostrada em (0,0) (`004AACDD` → `+64h(0,0)`, `004AC170`), como a abertura e o resultado. Relato do
mantenedor: a mão do busto mostrava o fundo verde (`reaction05_te.bmp`, 55% em RGB(0,255,12)). As camadas
são desenhadas por `+4Ch` (`0041AB40`) em `00416BC0`. Replay `jam.ydr` em Xvfb: nenhum pixel verde de chave.
A base continua opaca recortada pelo quadrilátero.

## V32 — Viagem visual de equipamento (00456740)

<a id="v32"></a>

Rota 00584500 → 00574990 → 005749B0 → B2, handler candidato 0040A230,
construtor 00456490, geometria 00456740 recuperada das janelas Layerfont.
Live EquipCommand emite snapshot e apresenta viagem depois de ativação;
24 Updates e Draw terminal. Roteiro 57 pendente para vtable e despacho,
compositor, áudio e captura pareada. Fora da métrica até auditoria da
nova entrada Draw. [Evidência](../../../RE/docs/research/native-equipment-travel-2026-11-27.md).

A coleta 78 confirma os consumidores 83, 8F e 8E e o pedido comum
`0040CDB0`. Os perfis activation e battle correlacionam os
produtores com descritores, som e commit. Faltam amostras de retorno,
equipamento de controle, defesa e oculto, além da sequência de
destruição até o cemitério.
[Evidência](../../../RE/docs/research/native-card-transfer-and-battle-handoff.md#controle-e-cemitério).

Colocação e revelação existentes agora compartilham a amostragem de
duas poses independentes, com posição, dimensões, ângulo e face.
Os chamadores continuam responsáveis pelos dados de lado e zona.
Testes sintéticos cobrem os extremos, o ponto intermediário e a
preservação de faces em trajetos nos dois sentidos.

O App liga o envio de magias ao cemitério ao comando tipado de gasto
da mesma ocorrência. A viagem parte da posição da prévia após o
brilho. O cemitério só aparece atualizado após a viagem e a confirmação.
A viagem usa a ordem da fila C# vigente, na qual o gasto pode preceder
os comandos do efeito. Destruição, descarte e tributo têm rotas
próprias. A transferência e o retorno de controle agora produzem snapshots do Core e
reutilizam as poses de viagem. O renderer oculta o monstro estático no
destino durante o movimento. A comparação pareada continua pendente.

<a id="v33"></a>

## V42 — Janela nativa de posição (dlg 0xF7)

Evidência estática (30/11/2026, SQLite e Ghidra headless): 005AC870 e 005AD210 (procedimentos de
invocação especial da mão) mostram dlg 0xF7 "Select display position of card." e pedem a UI modo 6
com o ID da carta e um bit de posição; a CPU decide por 005AE270. O despachante 005BF9C0 caso 6 aloca
0x25C bytes e chama 004404E0: base de diálogo 00487E70 (mesma do sim/não V33, centro 525,300),
vtable final 005DADE0, um vetor de 2 objetos de carta de 0xB8 bytes (ctor 00440690, flags 0x3E com o
bit de posição por índice), largura mínima 200 e altura do texto + 100 (00488140); cada carta fica em
x = centro − 50 + 100·i, y = topo + altura/2 − 50.

Revisão (30/11/2026, pedido do mantenedor: "parece ser a janela genérica de special summon").
Confirmado: `005AC870` e `005AD210` são casos do processador genérico `005AB830` (índice
`((A5508E >> 2) & 7) − 1`, tabela em `005ABCA8`): tipo 2 pergunta e chama `005ABD00`, tipo 5
pergunta e chama `005ACF10`. Produtores: `005AD740` (1), `005AD960` (3), `005ADA20` (4, posição
fixa), `005ADB10` (5, pergunta), `005ADBF0` (6). Varredura das chamadas `E8` no EXE: `005ADB10` é
usado pelos primários de 15, 81/390, 317, 845, 966, 1003/1034, 1008, 1054, 1106, 1159, 1212, 1241,
1318, 1340, 1414, 1512, 1520, 1546 e pelo `005999D0` dos rituais (669–699, 720, 958, 1416); `005ADA20`
por Call of the Haunted, Premature Burial, recrutadores de batalha, Scapegoat, Multiply etc.
Bits de `A55080`: 0x8000 = Defesa, 0x4000 = face-up (Light of Intervention, 1151, força 0x4000;
texto "cannot be played face-down"). A resposta da janela é o índice (1 = Defesa); `005BF9C0`
passa o bit face-up como bit 15 do descritor da carta 1, então a Defesa é face-up quando o produtor
passa 1 (Monster Reborn, Dark Magic Curtain) e face-down quando passa 0 (Cyber Jar `0058A880`).

Janela (vtable `005DADE0`): `00440820` testa o clique nas duas cartas, marca a escolhida
(obj+18h = 1, obj+1Ch = 0x100, `decide.wav`), `004408D0` espera os objetos (o Update `00418B60`
tira 0x10 de obj+1Ch, 16 updates) e fecha com a resposta; `00418EF0` desenha a moldura de seleção
na carta sob o ponteiro e um clarão 0x40 quando o bit 5 de obj+1Ch está ligado; `00440900` (setas)
leva o ponteiro a uma carta com `cursor.wav`. Implementado em `NativePositionDialog` (checks em
`NativePositionDialogChecks`) e `DuelPositionDialogScreen`. Captura `scratch/lock/posapp`.
Aproximações: clarão como retângulo alfa (não o +0xAC nativo); sem setas do teclado; CPU por
heurística (`CpuDuelController.PrefersDefense`), não `005AE270`/`005AE0A0`.
Também ligados: Monster Reborn (`ResolveGraveyardRevivalCommand.FaceUpDefense`, console
`select-revive I S defense`, roteiro scratch/lock/reborn.txt), rituais (`RitualBoardChoice`, o botão
direito deixou de alternar a posição) e Polymerization (o botão "Position" saiu da seleção de fusão).

## V43 — Giro e virada de carta assentada no campo

<a id="v43"></a>

Evidência estática (30/11/2026, SQLite): o handler visual do opcode 0x80 (`005B9668` → `00407E60`)
arma `0040CD70(2, …)`; `0040CF20` despacha o modo 2 a `0040CFA0`, que toca o som 6 (`0044EF40` →
0x10000010, `card_open.wav`) e entrega o novo descritor ao objeto de carta (`0041D580` → `004189D0`,
que zera o progresso `obj+14h`). Até `0041D0C0` liberar, a fila espera. O Update `00418B60` soma 0x20
ao progresso até 0x100 (8 updates). Ângulo `obj+40h` (0x80 por quarto de volta): igual → destino;
diferença 0x100 → origem + progresso; senão origem ± progresso/2 no sentido mais curto. Face `obj+48h`:
progresso ao virar para baixo, 0x100 − progresso ao virar para cima. O Draw `00418EF0` dobra a face em
0x80 e multiplica a largura pelo cosseno da tabela `A52EE8` (`00422A20`).

Implementado: `NativeFieldPoseTransition` (LookAndFeel, checks em `NativeFieldPoseTransitionChecks`) e
`DuelFieldPoseScreen` (App), disparados por `MonsterPositionChanged`; `MotionBusy` segura a fila durante
o giro. O opcode 0x75 (`00407120`, carta no painel) seguido de 0xF1 (`0040BA20`, espera 0xF updates)
virou `ShowMonsterCommand` (painel + espera de 15 updates). Captura `scratch/lock/beetleapp`: Flip
Summon do Bombardment Beetle girando, Summoned Skull revelada, mostrada e virada de volta.

Inferido/pendente: o sprite de cada metade da virada (`0041F2E0` com argumento 0 no ramo de transição
não foi decodificado; usamos o verso enquanto a face passa de 0x80); a revelação do defensor em batalha
não emite `MonsterPositionChanged` e segue instantânea; sem pareamento quadro a quadro com o original.

## V44 — Janela nativa de cara ou coroa (tipo 7)

<a id="v44"></a>

Evidência estática (30/11/2026, RE/docs/evidence/c06-time-wizard.txt, v-coin-dialog.txt): o resolvedor de
Time Wizard `005835F0` (estado 0x80) mostra dlg 0x38 e chama `005BF9A0(7, 0)` para o humano; a CPU
sorteia a chamada (`005BDDB0(2)`). O despacho de UI (p002-ui-dispatch.txt) cria o tipo 7 com
`004409F0`: objeto de 0x17C bytes, vtable final `005DAE18`, lê `data\J\duel\effect\coin.txt` (o banco
de moedas) e ajusta a altura com `00488140(max(largura, 200), altura + 0x32)`. Os rótulos "Heads" e
"Tails" existem no DAT (dlg 0x12C/0x12D). No estado 0x7F a moeda E0 recebe bits = (resultado == 0) e
highlight = (chamada == 0).

Provisório: a decisão `CoinCall` é apresentada na caixa sim/não da V33 com o texto
"Coin-toss Selection: Heads?" (sim chama cara). Pendente: Update/Draw da vtable `005DAE18`, qual botão é
o valor 0 (inferido: cara) e comparação com o original.

Porte (09/12/2026, leitura estática de `004409F0` e da vtable `005DAE18`): a janela não desenha os rótulos
"Heads"/"Tails"; mostra só dlg 0x38 e duas moedas do banco `coin.txt` chave 0 (`coin_rotate.bmp`, tira de 14
quadros de 40 px, chave de cor no canto). Quadro `(i ? 7 : 0) + 6` (00441089); X = 525 - 50 + 100·i, Y = 25 px
acima do fundo da base (00441119..0044113B); só depois de assentada (00441012). Hit test nos pixels opacos
(00440D70); moeda sob o ponteiro em +4Ch (cheia), a outra em +48h (0x80), e a escolhida pisca no bit 1 de
+178h (004410B6..004411DE). Clique ou tecla de confirmação grava a chamada em +10h (00440F2F); 16 Updates
depois a janela termina (00440F70) e sobe pelo fecho comum. Setas esquerda/direita põem o ponteiro na moeda
(00440FA5..00440FEC); sem som (0044EF40 ignora os códigos 0/1). Validação: 11 checks V44 em Joey.Tests;
App sob Xvfb com roteiro `spawn 15 0 monster 0 / spawn 81 1 monster 0 / activate monster 0` mostrou a janela
e o hover na moeda esquerda. Pendente: captura Proton.

## V33 — Prompt nativo de ativação (sim/não)

O App mostra a pergunta de ativação (C06/A10) num painel provisório. No
original é a caixa de diálogo de sim/não do despachante de UI (`FUN_005BF9C0`,
tipo 1; ver [P002](../../../RE/docs/research/p002-native-decision-dispatch-2026-11-21.md)) com
o texto do evento + dlg 0xCC. Observação do mantenedor: o botão direito
responde "não" e segurá-lo pula o prompt (já implementado como entrada); com o
prompt aberto, o clique direito não acende o botão "Não": a caixa só faz a
animação de saída de quando "Não" é clicado (confirmado).
Próximo: confirmar a animação e investigar a geometria/sprites da caixa pelo
assembly antes de desenhar.

*Entregue (29/11/2026):* caixa nativa no lugar do painel provisório, nas três
perguntas (0xFA, 0xCC e 0x48). Valores do assembly (`0043F740`, VT `005DAD68`,
`004884C0`, `00488350`, `0043E9C0`) e do `dialog.txt`/`button_e.txt`,
conferidos com a captura nativa do roteiro 81. Essa captura usa a caixa real
injetada no despachante pela demonstração em Proton.

Confirmados nas capturas:
- 7 Draws de abertura (224 a 32) e o deslocamento em cosseno.
- Base em (319, 227), H 74/96 e botões em (461, 318) e (589, 315).
- 8 Draws do círculo de clique antes da resposta e 8 de fechamento.
- Cancelamento ao soltar o botão direito, sem animar o "no".
- Texto revelado token a token, paleta `@n` da tabela `005DD9AC` (ordem de
  bytes conferida) e nenhum som.

Testes: 12 checagens `V33:` em `NativeYesNoDialogChecks`. A comparação visual
do App em Xvfb (Skelengel, clique no "no") não alcança Verified. O teste é
sintético e a fonte diverge.

Limitações: avanços horizontais do GDI cerca de 5% maiores que os do raylib,
deslizar do cursor até o "yes" (`0047FCB0`), hover por máscara e navegação por
teclado. [Pesquisa](../../../RE/docs/research/v33-native-yesno-dialog-2026-11-29.md).

*Janelas de resposta (29/11/2026):* as respostas à invocação e à declaração de
ataque também usam a caixa nativa, com o texto do evento + `<BR>` + dlg 0xCC.
O 0xA9–0xAC vem do `0040BE00`, e o 0xB6/0xB7 é inferido para a declaração de
ataque. O "yes" não abre lista: o campo fica livre, sem destaque nem foco, e o
jogador clica na própria carta baixada. Sobre uma carta que o Core lista como ativável nessa resposta, o cursor vira o balão "Activate!" (`cursor_e_act.yga`), pedido do mantenedor. O botão direito nesse momento reabre a
pergunta, com a caixa caindo de novo. Com a caixa aberta, o direito continua
valendo "no". Esse fluxo foi observado pelo mantenedor no original. A
conferência foi feita no App em Xvfb (Trap Hole contra Mystic Tomato: "yes" →
clique na carta → monstro destruído; "yes" → direito → caixa de volta). O
tipo de pedido que o nativo passa e a mensagem exata do ataque aguardam
captura de um duelo humano.

*Ativação pelas classes A10 (29/11/2026):* a decisão `ActivateCard` agora leva
`Choices`, com todas as cartas baixadas que aquele jogador pode ativar, e
pergunta uma vez por jogador. O "yes" nunca escolhe a carta: o App libera o
campo, mostra o cursor "Activate!" sobre as opções e envia a escolhida com
`SubmitDecision(id, Accept, alvo)`. A CPU e o console seguem com a primeira
opção. O "no" passa todas as opções daquele jogador. O caso relatado era o
Gift of the Mystical Elf, ativado direto pelo "yes". O teste no `--duel`
usou duas cópias baixadas e a invocação de Axe Raider pela CPU: "yes", hover
na segunda cópia com o balão, clique, só ela ativa e o LP vai a 8300.
*Texto da pergunta (29/11/2026):* o mantenedor conferiu no original, com
Mirror Force contra um ataque, o texto *"Your opponent has declared battle.
Activate the effect of a card?"*. Isso confirma o caminho do `00597B50`: a
mensagem do evento mais recente, `<BR>` e dlg 0x10D. O 0xCC saiu das três
janelas. O Core passa `ActivationPrompt` (evento + quem o causou) na decisão,
e o App escolhe a frase pela tabela do `00597B50`: 0xFC–0x101 para as
invocações, 0xAF/0xB0, 0xB2, 0xB6/0xB7, 0xB9/0xBA, 0xBD/0xBE, 0x10C, 0xFB e
0x110. Flip Summon pelo caminho A10 ainda chega como invocação comum.
Pendente: depois de uma ativação, a pergunta volta para as cartas restantes.
No original o seguinte é o encadeamento (dlg 0x07/0x08, "Chain another
card?"), ainda não investigado.

Próximo: avanços de glifo do GDI (Arial Bold 18) para o texto dos diálogos e
deslizar do cursor. Os outros tipos do despachante (0, 2–9) reutilizam a mesma
base `00487E70`.

V33.x (09/12/2026). Depois do sim em dlg 0xCC o jogador clica a carta (0xCD/0xCE), nunca o App a escolhe.
Uma Quick-Play na mão (Typhoon no próprio turno) não era uma zona de Magia/Armadilha, então a janela caía
na sim/não genérica, cujo sim deixava o Core ativar sozinho. O clique agora acha a carta na mão, na zona de
campo e nas zonas de monstro (`ResponseOptionBounds`). A sim/não genérica só sobra para opção fora da tela.

## V34 — HUD de LP e carta em destaque

Relato do mantenedor (29/11/2026): os dígitos de LP do painel lateral estavam
com fonte muito diferente, e a carta em destaque estava levemente deslocada.

*Entregue (29/11/2026):*
- **Dígitos de LP.** O `0044C3E0` carrega `j\duel\life\lifepoint.txt` e o Draw
  `0047C660` lê esse arquivo. A entrada 0 é `LP_123.bmp 186001528`, que codifica
  X à direita = 186, topo do oponente = 1 e topo do jogador = 528. O Draw grava
  10 glifos (obj+1Ch) e chama `004803C0`, que desenha da direita para a
  esquerda em 1:1. O cliente usava o `duel_fontl.bmp` (8×12) ampliado 3×, por
  estimativa, e agora usa o `lp_123.bmp` (26×34, chave verde).
- **Barras.** Pelo mesmo manifesto, a base `lp_jibu1`/`lp_aite1` fica em (14,571)
  e (14,43), e o preenchimento `lp_jibu2`/`lp_aite2` fica em (42,573) e (42,45).
  O recorte é min(LP, 8000) × 150 / 8000. Antes eram 137×14 esticados em
  posições estimadas.
- **Carta em destaque.** Em (2,74), antes (8,75). Medido em cinco capturas
  Proton, sem contradição com o retângulo de texto do `0041BE80` (Y=365).
  O Draw estático que posiciona a imagem ainda não foi identificado.

A comparação lado a lado com a captura nativa coincide nos dígitos, nas barras
e nas bordas da carta. A transparência dos dígitos ainda diverge do original
(relato do mantenedor) e fica para o ajuste fino. Hoje o App só torna
transparente o verde puro do `lp_123.bmp`, e o modo de blend nativo do
`004803C0` não foi investigado. Pendentes: placar de partida (`rengame_*`, `match.txt`),
brilho e explosão de dano e números flutuantes, todos ainda Partial em
`0047C660`. [Pesquisa](../../../RE/docs/research/native-life-point-presentation.md#hud-nativo-lifepointtxt-29112026).

## V35 — Ritmo entre ativação e resolução de uma resposta

<a id="v35"></a>

Relato do mantenedor (29/11/2026): o Trap Hole precisa aparecer na tela antes
de o monstro invocado ser destruído. No App os dois parecem simultâneos.

Medição no App em Xvfb, com quadros a cada ~0,13 s (`scratch/v33/th2`):

| Tempo | O que se vê |
| --- | --- |
| ~12,2 s | O brilho de ativação começa no slot. |
| ~12,6 s | O Trap Hole aparece virado. |
| ~12,75 s | O monstro já está em pedaços e o Trap Hole saiu do campo. |

A fila já separa as etapas em comandos distintos, nesta ordem:
1. `RevealResponseActivationCommand`
2. a destruição
3. o envio do elo ao cemitério (o elo fica no campo até resolver, C06)

Falta dar a cada etapa a duração do original, sem mudar a ordem lógica.

V35.1 (29/11/2026): investigação nativa e correção.
- A sonda 86 (`RE/scripts/regression/86-wine-visual-queue-trace.gdb`) traçou
  a fila visual do original: o despacho `005B9470` é chamado uma vez por
  update até o handler liberar. Isso foi conferido pelo 0A (5 updates) e
  pelo 0B (17).
- Toda ativação (opcode 72, handler `00406B20`) segurou a fila por
  20 updates nos 8 casos. O 0E que precede uma armadilha setada só liga um
  bit da zona (`0040B560`) e dura 1 update.
- A sonda 87 (`RE/scripts/regression/87-wine-activation-frames.gdb`)
  fotografou um Torrential Tribute setado:
  1. a carta já está virada quando o 72 começa;
  2. o brilho cresce e some sobre ela, que clareia em vez de escurecer;
  3. a destruição só começa quando o 72 libera;
  4. a armadilha fica no campo durante o break.
- A causa no App: o "scratch" do brilho era um retângulo preto. O
  construtor `00450260` cria essa superfície do tamanho da carta e a
  preenche com 0xFFFFFF (`004AC1B0`). Com o preto, a carta escurecia
  durante o brilho e só aparecia virada no fim, colada na destruição.
- Correção:
  - scratch branco, do tamanho da carta (50×72) e centrado no slot,
    também na revisão da ativação alternativa;
  - o estágio de brilho segura a fila por 20 updates
    (`NativeActivationTimeline.QueueUpdates`) e desenha só as 17 amostras.
- Conferido no App com Trap Hole (`scratch/v33/th3`): a carta vira, o
  brilho a clareia, ela fica visível e virada e só então o monstro
  explode.

Pendente:
- A mistura exata do scratch pelo método +0x48 (o App usa alpha linear).
- Uma comparação quadro a quadro com o mesmo cenário nos dois lados.

Status: `Parcial`.

V35.2 (29/11/2026): o FLIP de um monstro atacado (por exemplo, o
Four-Starred Ladybug of Doom virado pela batalha) rodava o efeito sem o
brilho, e a destruição aparecia junto com o impacto do ataque.
- `RunBattleFlipCommand` agora se apresenta como o Flip Summon: o brilho
  segura a fila e os passos do efeito vêm depois.
- Conferido no App (`scratch/v35/lbb2`): o brilho aparece sobre o Ladybug
  e só depois o monstro adversário explode.

V35.3 (29/11/2026): regra geral para efeitos de monstro que começam
sozinhos.
- A fila já tocava um comando por vez e esperava a animação de cada um.
  O que faltava em alguns efeitos era o passo visível de ativação.
- Os gatilhos de invocação, de mudança para defesa e de ida ao
  cemitério rodavam os passos direto, sem nenhum comando de início.
- `StartMonsterEffect` passou a enfileirar `ShowCardEffectCommand`
  (sem mudança de estado) quando o efeito faz algo e o monstro está
  virado para cima no campo. O App mostra o brilho, e os passos do efeito
  vêm depois.
- Um efeito sem passos não brilha.
- Gatilhos de carta já no cemitério: ver V35.5.
- Conferido no App com Dream Clown (`scratch/v35/dc`): brilho, escolha
  e destruição, nessa ordem.

V35.4 (29/11/2026): uma mudança observável por comando.
- O App desenha ATK/DEF, LP e cartas a partir do estado do Core. Por
  isso, um comando que anuncia algo (dado, brilho) e também muda o
  estado mostra a mudança antes do anúncio terminar.
- O Graceful Dice sorteava e somava o bônus no mesmo
  `RollGracefulDiceCommand`, e o ATK novo aparecia com o dado ainda
  girando.
- Agora o comando só sorteia e anuncia. O bônus de cada monstro é um
  `ApplyStatChangeCommand` seguinte, que a fila só solta depois da
  animação do dado.
- Conferido no App (`scratch/v35/gd`): o ATK fica em 1400 durante o dado
  e muda para 1800 depois.

V35.5 (29/11/2026): efeitos que partem do cemitério.
- Relato do mantenedor sobre o original:
  - Sangan e Witch vão para a pilha do cemitério e brilham de lá, porque o
    efeito resolve quando chegam;
  - uma carta que espera turnos no cemitério vai para o topo da pilha e
    então brilha.
  A rota no assembly ainda não foi traçada.
- No Core, `CardEffectShown` devolve o `ShowCardEffectCommand` do monstro
  virado no campo ou, se a carta já está num cemitério, o da sua
  ocorrência lá. O Revival Jam também enfileira esse comando na Standby,
  antes de voltar ao campo.
- No App, o brilho de uma carta do cemitério fica no topo deslocado da
  pilha, e a carta é mostrada no topo enquanto brilha.
- Conferido no App:
  - Sangan (`scratch/v35/sg`): chega à pilha, brilha e então abre a
    busca;
  - Revival Jam (`scratch/v35/rj`): brilha sobre a pilha na Standby e
    então sai para o campo.

## V36 — Contagem e altura das pilhas (0043C980)

<a id="v36"></a>

Pedido do mantenedor (29/11/2026): mostrar quantas cartas restam no deck,
como no original.

Evidência:
- O Draw da pilha é `0043C980` (slot 3 do vtable `005DAC94`; Update
  `0043C870`). O objeto de pilha recebe a contagem em +0xB8 por `0041E5D0`.
- Só as regiões 13 e 14 (deck e cemitério) imprimem a contagem. Com
  contagem 0 a rotina sai antes de desenhar a pilha ou o número.
- O número usa o recurso 0 de `number.txt` (`duel_fonts.bmp`, 11 colunas de
  6×8, mesma chave 0x8D85 das fontes `duel_fontm`) por `004803C0`, com
  avanço de 7 px, das unidades para a esquerda.
- A sonda 84 (`RE/scripts/regression/84-wine-pile-count-digits.gdb`) mediu as
  âncoras: (297,176) deck e (297,270) cemitério do adversário;
  (767,496) deck e (767,402) cemitério próprios.
  - Borda direita = centro X + 7.
  - Topo = borda de baixo da carta (centro Y + 36).

Implementado:
- `NativePileCount` (LookAndFeel) e `DrawPile` no App, com a chave pela
  cor do canto.
- O rótulo provisório "DECK n"/"GRAVE n" saiu; o nome só aparece no debug
  (F3).
- O glifo "1" do App é idêntico pixel a pixel ao do original na mesma
  âncora (`scratch/v33/pile`).

V36.2 (29/11/2026): altura da pilha.
- Degrau = min((n − 1) / 4, 10), o mesmo valor que `0043C870` guarda.
- Com d = 10 − degrau, o Draw usa `duel/card/deck.txt`:
  1. `deck_shadow.bmp` com alpha 0x80;
  2. a faixa lateral de `deck.bmp` (120×82): metade esquerda para pilhas à
     direita de x = 400, metade direita para as da esquerda (`0043CAFB`
     compara a borda esquerda com 0x190);
  3. a carta do topo, com o centro deslocado em (±degrau, −degrau); o sinal
     de X vem de `0043CD2C` (centro ≥ 0x190 desloca para a direita);
  4. a contagem, ancorada no centro sem deslocamento.
- A sonda 85 (`RE/scripts/regression/85-wine-pile-stack-blits.gdb`) registrou
  os retângulos de cada blit para as contagens 1 e 35–42 nos dois lados.
  `NativePileStack` reproduz todos.
- As pilhas do adversário são desenhadas giradas 180°, e o cemitério mostra
  a carta do topo virada para cima, como no original.
- Comparação com o quadro nativo no deck do adversário (mesmo degrau 8):
  geometria igual, desvio máximo de 23 níveis por canal e 92% dos pixels
  idênticos depois de quantizar para RGB565 (`scratch/v33/stack2`).

Pendente:
- Os 8% restantes, provavelmente o arredondamento da mistura da sombra
  na superfície de 16 bits.
- O fade de entrada (modo 6), que escala a contagem exibida.
- ~~O destino das viagens ainda é o centro sem deslocamento~~: resolvido
  em V36.3.

Status: `Parcial`.

V36.3 (29/11/2026): destino das viagens.
- `0045C140(lado, região, índice)` dá a posição de viagem de uma região.
  - No cemitério, índice ≠ 0 devolve o centro tabelado
    (`005DB5C0`) deslocado pelo degrau que `0043C870` grava em
    `005F32E0[lado]`: (x ± degrau, y − degrau), como a carta do topo.
    Índice 0 devolve o centro.
  - No deck, o índice 0 é o deslocado (`005F32D8`).
- A sonda 88 (`RE/scripts/regression/88-wine-pile-travel-destination.gdb`)
  viu as viagens ao cemitério pedirem o índice da carta na pilha (1, 3,
  5, 6, 7) e a compra pedir o deck com índice 0. A pilha vazia usa
  índice 0, cujo degrau seria 0 de qualquer forma.
- O App (`PileTravelBounds`) faz as viagens de compra, de descarte e de
  ida de magia ao cemitério começarem ou pousarem no topo deslocado da
  pilha mostrada, e a carta não salta mais ao chegar.

Pendente: os pixels restantes.

V36.4 (29/11/2026): pilha do deck durante o embaralhamento (modo 6).
- O "fade de entrada" era o embaralhamento. O handler `00408B90` (só com
  2 ou mais cartas no deck) cria o efeito de shuffle (`004532C0`) e põe a
  pilha do deck em modo 6 com contador 0x140 (`0043C720`).
- O `Update` (`0043C870`) baixa o contador 8 por update e encerra o modo
  em 0.
- O `Draw` (`0043CA99`) mostra:
  - contagem × (c − 0x100) / 64 enquanto c ≥ 0x100;
  - nada com 0x40 ≤ c < 0x100;
  - contagem × (0x40 − c) / 64 no fim.
  A pilha encolhe por 8 updates, some por 24 e volta em 8. O número
  impresso é o reduzido.
- `NativePileStack.ShuffleCount` aplica isso no relógio do shuffle já
  portado (t = 0, 8 … 320).
- Conferido no App com a busca do Sangan (`scratch/v35/sh`): 20, 16,
  some, 7, 19.

V36.5 (03/12/2026): composição e som do efeito de embaralhar (`00453560`).
- O manifesto `j\duel\effect\shuffle.txt` lista a chave 0 =
  `deck_shuf_waku_?.yga` (a moldura "Shuffling Deck...") e as chaves 1 a 5 =
  `deck_shuf1..5.bmp`.
- Ida e volta (t < 0x40 ou t > 0x100): só a moldura é desenhada (chave 0). Ela vai
  do topo do deck (`0045C140`, região 13, índice 0) até (`DAT_005DB570` = 525,
  `0x12C` = 300). Peso 0x100 − 4k, com k = t (ou 0x140 − t na volta). A escala é
  0x80 + (4k)/2, de metade do tamanho no deck até o tamanho cheio no centro
  (`0045377D`, blit esticado `+0x48`).
- Parada (0x40 ≤ t ≤ 0x100): moldura em (525, 300) e deck girando (chave
  (t/8) % 5 + 1) em (525, `0x146` = 326), abaixo do título.
- Som `0x1000000F` = `card_move.wav` (entrada 0x0F da tabela que precede
  `005EFD88`) quando t % 0x40 = 0 na parada: t = 0x40, 0x80, 0xC0 e 0x100
  (atualizações 8, 16, 24 e 32).
- Antes o App voava o deck girando, encolhendo, e na parada trocava as posições
  Y (moldura em 326, deck em 300) e não tocava o som. Agora segue o assembly.
  Conferido com quadros do harness de tempo (`YUGIRE_TIMING_SHOT=ShuffleDeck:2,6,20,36`,
  depuração, desligado por padrão).
- Tempo: o `0x60` nativo segura 42 atualizações nos dois replays (15 casos) e o
  App 41 + 1. Igual.
- Inferido: o topo do deck usado na viagem segue a contagem reduzida da pilha.
  Pendente: comparação de pixels com o original.

V36.x (09/12/2026). Moldura do embaralhar `deck_shuf_waku_e.yga`: o carregador YGA (`004AAC8C` →
`004AB460`) guarda o alpha em nibble (`alpha >> 4`) e liga a chave pela cor de (0,0) (`+78h = 1`). O
interior da moldura é preto com alpha 102 (nibble 6), um painel escuro translúcido, e a chave é marrom
(14,46,87), não preta. Novo `YgaTransparencyMode.NativeSurface` aplicado só a essa moldura; os demais YGAs
mantêm `BlackColorKey`, sem mudança global não validada. A Draw `00453560` não rodou em 150 s do demo
CPU×CPU no Proton; falta captura nativa e conferência visual do mantenedor.

## V37 — Consulta do cemitério e carta do topo no painel

<a id="v37"></a>

V37.1 (29/11/2026): investigação estática e integração.
- No laço de entrada humana (`00597E90`, caso 0xB), clicar numa pilha
  chama `0040C940(lado, zona − 0xB, −1, zona)`. Para o cemitério
  (zona 0xE), isso cria a lista `gravelist` (`0043A060`, modo 3), a mesma
  janela da coleta 42. A zona 0xF (banidos) dá o modo 4 e a 0xC dá o
  modo 1.
- O filtro −1 (`00599E30`, 0xFFFF) copia o cemitério inteiro do lado
  clicado, na ordem de armazenamento.
- Nesse modo, o clique numa carta não faz nada: `0043AD90` só escolhe
  com modo ≥ 6. O botão direito ou o cancelar fecham a lista
  (`0043B043` → `0043E0A0`). O hover numa carta a foca.
- No App:
  - o clique esquerdo numa pilha de cemitério com cartas abre a lista
    nativa do lado clicado (V11), sem alterar o duelo;
  - o botão direito ou o Esc fecham a lista;
  - a carta focada vai para o painel lateral;
  - o campo e a mão não recebem entrada enquanto a lista está aberta;
  - o hover na pilha mostra a carta do topo no painel, para os dois
    lados (relato do mantenedor sobre o original).
- Conferido no App (`scratch/v35/gb`): hover, abertura, foco, fechamento
  e o cemitério adversário.

Pendente:
- A rota exata do hover da pilha até o painel no assembly.
- A geometria nativa da barra e das setas de rolagem (`grave_scroll`).
  Continuam os botões provisórios de V11.
- A pilha de banidos (modo 4).
- Uma comparação pareada com o original.

Status: `Parcial`.

## V38 — Ordem da destruição em batalha

<a id="v38"></a>

Relato do mantenedor (29/11/2026): a ordem dos acontecimentos de um
monstro destruindo outro em combate estava diferente do original.

V38.1 (29/11/2026): linha do tempo nativa e correção.
- A sonda 89 (`RE/scripts/regression/89-wine-visual-queue-frames.gdb`)
  registrou as trocas da fila visual na demo. A sonda 90
  (`RE/scripts/regression/90-wine-battle-frames.gdb`) fotografou cada
  update de três batalhas.
- Ordem nativa, nas três batalhas:
  1. `033` (33 updates): a espada vai até o alvo;
  2. `035`, `030`;
  3. `031` (33): o número de dano flutua sobre o alvo;
  4. `03C` (2);
  5. `043` (21 a 47): o LP desce, com a reação do Joey quando ele perde;
  6. `07C` (25): a explosão de batalha do monstro destruído e a ida ao
     cemitério.
- No App, a explosão (`SnapshotBattleRemovalCommand`) vinha antes do
  `DamageCommand`. Agora o Core enfileira o dano primeiro, e o monstro
  continua no campo enquanto o número e o LP aparecem.
- A checagem A05.8 passou a exigir o LP já reduzido no registro
  temporário, com o cemitério ainda vazio.
- Conferido no App (`scratch/v35/bt`): espada, impacto, −600 sobre o
  monstro, LP 8000 → 7400, explosão e cemitério.

Pendente:
- A reação do Joey durante `043`: decisão de mantenedor (29/11/2026).
  Ela fica com o Joey.AI. A IA escolhe a reação pelas condições de
  disparo do assembly e a enfileira como passo de apresentação que
  trava a fila. `IsJoeySpeaking` vira um `IsAISpeaking` comum. A
  duração de `043` só deve ser comparada depois disso.
- As durações dos passos `031`/`043`/`07C` comparadas quadro a quadro.
- Os casos com efeito de dano em batalha, que já aplicavam o dano
  primeiro.

V38.2 (29/11/2026): FLIP em batalha no original.
- Caso: Tornado Bird virado por ataque, sonda 89, updates 3892–4096.
- Ordem nativa:
  1. `080` (3): vira o defensor;
  2. `031` (33): cálculo e dano;
  3. `03C` (2);
  4. `0AD` (47);
  5. `072` (20): brilho de ativação;
  6. `008` ×2 (17 cada): as duas cartas voltam à mão;
  7. `0C6` (33): a mão se reorganiza (`00406060`);
  8. `07C` (25): o Tornado Bird explode e vai ao cemitério.
- O efeito FLIP resolve antes da explosão do próprio monstro. O App já
  faz isso: dano, `RunBattleFlipCommand` (brilho), passos do efeito e
  então o registro da remoção.
- `0AD` (`00407440` → `00403C80` → `00403770`) é uma reação do Joey
  (`bust_up_reaction04/05.txt`). Fica com o Joey.AI, como a de `043`.

V38.3 (30/11/2026): efeito de dano em batalha.
- Sonda 91 (`RE/scripts/regression/91-wine-battle-damage-effect-order.gdb`):
  no demo CPU × CPU troca a carta que causou o dano por White Magical Hat.
  - A palavra em `param_3 + 2` de `00578540` é índice interno.
  - `004022E0` converte esse índice no ID por `CARD_ID.bin`.
  - O efeito registra em `00578682`.
- Ordem nativa, em duas batalhas com destruição:
  1. `043`: LP;
  2. `072` (20): brilho no monstro que causou o dano;
  3. `021` (34): roleta da mão;
  4. `008` (17): a carta sorteada vai ao cemitério;
  5. `07C` (25): só então o monstro destruído explode.
- A roleta `021` (`0040AF10`):
  - enquanto o contador c < 0x21, foca a carta (c >> 1) % n da mão de
    quem sofreu o dano (`005F2FDC`, com `005F2FE0` = 1);
  - o foco desenha só a moldura de seleção, sem erguer a carta;
  - é pulada com menos de 2 cartas;
  - na mão de cima o índice 0 é a carta da direita.
- No App:
  - `ShowCardEffectCommand` vem antes do efeito de dano (brilho);
  - `ResolveBattleDamageDiscardCommand` emite `HandRouletteShown`;
  - o App toca `NativeHandRoulette` (34 updates) antes do
    `DiscardCommand`;
  - a remoção da batalha continua depois.
- Captura do App (`spawn` de White Magical Hat × Mushroom Man): dano,
  brilho (353 ms), roleta (582 ms), descarte e explosão, nessa ordem.
- Não comparado: compra por dano (Masked Sorcerer, Bistro Butcher), que
  agora também mostra o brilho antes de comprar.

Status: `Parcial`.

## V39 — Pergunta de ataque direto (dlg 0xDF)

<a id="v39"></a>

Relato do mantenedor (30/11/2026): ao atacar com um monstro que pode
atacar o LP diretamente, o original pergunta "This monster can attack
your opponent's LP directly. Would you like to do so?".

V39.1 (30/11/2026): estado nativo e pergunta no App.
- `005A1580`, estado 0: se `0056BFD0` aceita o atacante (ataque direto
  mesmo com monstros do outro lado) e o jogador é humano, mostra a dlg
  0xDF (texto exato do DAT: "This monster can attack to your opponent's
  LP directly. Would you like to do so?") como sim/não (`005BF9A0(1,0)`).
- Estado 1: sim (`DAT_00a558b4`) declara o ataque direto; não segue para
  o estado 2, a escolha de alvo (`00413B20`). A CPU não é perguntada e
  ataca direto.
- No App, escolher um atacante assim com monstros do outro lado abre a
  janela sim/não nativa; sim ataca o LP, não deixa a espada mirar só os
  monstros. A espada de ataque direto fica só para o campo vazio.
- Conferido no App com Jinzo #7 contra Horn Imp (`scratch/c06/direct`,
  cliques por XTest com a entrada do console liberada só na captura):
  janela, sim → ataque direto; não → alvo e ataque ao monstro.

V39.2 (30/11/2026): no ramo da CPU do estado 0, quando `0056BFD0` aceita,
`005A1580` vai direto ao estado 4 com o bit 4 (direto), sem passar pela
escolha de alvo `005B1320` (estado 2). O `CpuDuelController` já tenta o
ataque direto antes de qualquer alvo sempre que `CanAttackDirectly` aceita
(inclui `AttacksDirectlyPast`) e o ATK é positivo. Diferença possível só
com ATK 0, que depende de `005B05A0` escolher esse atacante; não alterado.

Pendente: comparação lado a lado com o original.
- Comparação quadro a quadro com o original.

## V40 — Pilha de cartas banidas

<a id="v40"></a>

Relato do mantenedor (30/11/2026), observado no Joey:
- Acima do cemitério aparece uma seta, só quando há ao menos uma carta
  banida. Ela age como um cemitério: o clique abre a lista das cartas
  banidas.
- Banir uma carta tem som e animação próprios.

Estado no sandbox: a animação nativa de exclusão
(`DuelExclusionPresentation`, zona 0F) já toca para cartas banidas da mão,
do Deck e do cemitério. Faltam a seta, a lista em modo consulta (como a do
cemitério, V37), o som e banir a partir do campo (Nobleman of Crossout e
Nobleman of Extermination). Próximo: achar no assembly o sprite da seta, o
handler do clique e o som, antes de desenhar.

Concluído (30/11/2026), `NativeBanishedPile` + `DrawBanishedPile`:
- Draw 0043D670 (vtable da pilha 0F): nada com a pilha vazia ([obj+0xB8]); sprite
  `duel/card/deck.txt` #3/#4 (`jyogai_ji1/2.yga`, lado próximo) ou #5/#6 (`jyogai_ai1/2.yga`),
  centro de 0045C280 região 0F menos o parâmetro x*1000+y (034013 / 039013); contagem por
  00480690 com a fonte `number.txt` #0, centrada em (x, y-1).
- O segundo quadro aparece com o mouse sobre a pilha (005F2FDC/005F2FE0) ou no piscar:
  0043D4B0 (chegada) põe modo 1 e contador 0x100; 0043D630 desconta 8 por update; abaixo de
  0x80 alterna a cada 16 unidades.
- Clique: lista em modo 4 (`excludelist1/2.txt`), consulta igual à do cemitério (V37).
- Som: o construtor da exclusão pede 0x10000024. A tabela de sons (16 bytes por entrada:
  nome, 0, 1, volume) começa em `cursor.wav` = 0x00; 0x0D magic_active, 0x0E reborn, 0x20
  fusion1, 0x22 uija, 0x25 Joey_01 e 0x57 Joey_51 conferem com os IDs já usados, logo
  0x24 = `ignore.wav`.
- Banir do campo (`RemoveMonster`/`DestroySpellTrapCard` com banish) agora emite
  `CardBanished`. Captura: scratch/v40/pile, scratch/v40/click.
- Achado lateral: 0x07 (`card_attacked_brake.wav`) é a explosão de monstro 004511D0, como o
  App já fazia; 0x08 (`card_normal_brake.wav`) é pedido incondicionalmente no fim do
  construtor da quebra de Magia/Armadilha 00450C30 (450E2C), que não tocava som no App.
  `BreakDestruction` agora toca o cue `Break`.
- Pendente: o título "Your/Opponent Removed Cards:" (dlg 0x3F0/0x3F1) não é desenhado, como
  na lista do cemitério; comparação com captura nativa.

## V45 — Escolha pela própria mão e sem destaque de elegíveis

<a id="v45"></a>

V45.1 (09/12/2026). Relato do mantenedor: no original o descarte e as demais escolhas da própria mão são
feitas clicando a carta na mão, sem janela de lista, e não há destaque de cartas elegíveis, nem na mão nem
no campo. Os textos do DAT separam os casos: "Select a Monster card for discard from your hand." (0x29, de
`00589030`), "Please select the Spell Card you wish to discard from your hand." (0x0C), "Discard from your
hand." (0xEB), contra "Select ... from the list" (0x16, 0x33, 0x3C). `CardSelectionScreen` não abre mais o
painel provisório para `Source == Hand` da própria mão: o hover da mão e o clique respondem (seleção única
ou múltipla, com Done/Skip e uma linha de prompt como adaptadores do cliente). Saem a borda branca do
atacante escolhido e a borda azul das opções de escolha; o frame de hover nativo fica. Pendentes: cursor
nativo da escolha pela mão e o diálogo do prompt; marcador vermelho dos tributos ainda é do cliente.

## V46 — Pilha do Fusion Deck e consulta dos monstros de fusão

<a id="v46"></a>

Pedido do mantenedor (09/12/2026). Leitura estática (joey_pc.exe db8fe7b7…, VA):
- `0045C280` mapeia a região 0C para a tabela `005DB5D0` (byte table `0045C39C`, salto `0045C37C`):
  (284,460) lado próximo, (766,140) distante. As tabelas vizinhas conferem com o deck (`005DB5B0`) e o
  cemitério (`005DB5C0`) já usados.
- O Draw de pilha `0043C980` só imprime a contagem quando a região é 0D ou 0E (`0043CFCB`: `[obj+24h] & 3Eh`
  igual a 1Ah ou 1Ch). A pilha do Fusion Deck usa o mesmo empilhamento sem número.
- O clique numa pilha (`005981FB`) chama `0040C940(lado, zona − 0xB, −1, zona)`; zona 0xC dá o modo 1, que
  `0043A060` abre com `fusionlist1/2.txt`.

Implementado: `NativeDuelLayout.FusionDeckBounds`, terceira `DrawPile` sem contagem, clique na pilha própria
abre a lista modo 1 (fecha com botão direito/Esc). Conferido sob Xvfb com roteiro `spawn … fusion`: pilha nos
dois lados, lista aberta com as cartas. Pendente: o ramo 0xFFFF de `00599E30` para a pilha do adversário
(hoje fechada), pixels e a carta do topo (inferida virada para baixo).

### 09/12/2026 — V48 confirmação das listas nativas

Lido `0043AD90`: as listas nativas não têm botão de confirmar; terminam na última escolha permitida, desfazem
ao clicar numa escolhida e o botão direito só encerra os modos "até N" (0x18..0x27). `CardSelectionScreen` e
`BanishSummonSelectionScreen` perderam rótulos e Done/Skip/Cancel/Position no modo nativo; a posição de uma
invocação que pode ser baixada sai pela janela tipo 6. Achado: os textos de pedido (`005BF800`) só aparecem nas
janelas do despachante `005BF9C0`; o rodapé não existe no original (tipo 8 = `00441210` no descarte de fim de
turno). Validação: 51476 checks C#, 303 testes RE (8 pulados). Pendente: conferir sob Xvfb/Proton.

### 09/12/2026 — V48 janela de descarte de fim de turno

O mantenedor lembrou que o original mostra uma janela com a quantidade a descartar, com a escolha feita na
mão. Lido o tipo 8 (`00441210`, Update `004415E0`, Draw `00441620`): texto dlg 0xEB e um verso mini em meia
escala por descarte pendente; fecha quando a contagem zera. Portado (`NativeDiscardCountDialog`,
`DiscardCountDialogScreen`); a legenda e a bolha provisórias saíram. Validação: 51483 checks C# (7 novos),
303 testes RE (8 pulados), Xvfb em duelo contra a CPU (abre, um verso, descarte fecha e passa o turno).

### 09/12/2026 — V48 janela de OK e modo da lista de alvo

Probe 94 (Single Duel sob Proton, Monster Reborn): todo texto de `005BF800` arma o despachante, e sem tipo
explícito abre a janela tipo 0 com OK; a lista de alvo vem depois, no modo 6 (`selectlist`). Portado
(`ShowPromptDialog`, `NativeYesNoButton.Ok`, `SelectionListMode`). Validação: 51483 checks C#, 303 testes RE
(8 pulados), Xvfb no sandbox (`activate hand 0` com Monster Reborn): OK, lista de tijolos, janela de posição.

### 09/12/2026 — V48 tributo e equipamento

Segunda captura 94 sob Proton, com Axe of Despair e Summoned Skull gravados no topo do deck do humano
(`RE/scripts/native_force_cards.py`, documentado em `RE/docs/research/native-scenario-forcing-2026-12-09.md`).
Equipamento: dlg 0x65 numa janela de OK, depois a escolha no campo. Tributo: dlg 0x01/0x02 e `005BF9A0(1, 0)`, que dá
sim/não, depois a escolha no campo; nenhum dos dois tem legenda nem dlg 0x03/0x43. Portado em `DuelScreen`
(`ShowYesNoDialog` / `ShowPromptDialog`, legendas do rodapé removidas). Validação: 51483 checks C#, 303 testes RE
(8 pulados). Xvfb em `--duel` com o console ao vivo (`spawn 50 0 monster 2`, `spawn 21 0 hand`): sim/não igual à
captura, Sim → escolha no campo. O OK do equipamento não foi conferido na tela.

### 09/12/2026 — V48 textos de alvo por carta (`00592BB0`)

Leitura estática (decompilação de `00592BB0`/`00593440`, `card_callback_slots`, varredura rel32 do `.text`): o passo
comum de alvo no campo `00593440` tem 13 chamadores, todos callbacks `target_preparation` de 63 cartas. No passo 0, com
candidatos (`0059DCA0`), `00592BB0` troca o resource ID (CARD_ID.bin, `004022E0`) por um texto dlg e chama `005BF800`
sem tipo, então a janela de OK mostra o texto; no passo 1 a escolha é no campo. Quatro textos montam `%s` por
`005BDF40` (só o primeiro `%s`): Dragon Seeker 0x6C + 0x1F5, Makiu 0x97 + nome do card 0x15 + 0x207, Jam Defender 0x99 +
nome do card 0x57D, 0x4E7 0x98 + 0x1FB. Seis cartas caem no padrão 0x6F. Portado: `NativeTargetPrompt` e
`NativeDialogTable` (lê `bin#\dlg_indxeng.bin`/`dlg_texteng.bin` do DAT) em Joey.LookAndFeel; o App abre o OK antes da
escolha de efeito (`PendingCardChoice`), do alvo de magia em monstro e do alvo de Magia/Armadilha, e tira a legenda do
rodapé dessas cartas. Validação: 51490 checks C#, testes RE verdes, Xvfb no laboratório (Stop Defense: dlg 0x66, OK,
clique no monstro em defesa vira ataque; MST: dlg 0x8D, OK, clique destrói a armadilha). Pendente: captura nativa de
uma dessas cartas sob Proton; cartas fora das 63 mantêm a legenda provisória.

### 09/12/2026 — V48 botão direito da janela de OK

Ghidra headless (`run-archive-query.sh`, funções transitórias): a entrada da janela de OK (`005DACF8` +20h,
`0043F4D0`) só chama a entrada do botão; a do sim/não (`0043FAF0`) lê o botão direito ou a tecla 0x14 e responde
"não". O OK não tem cancelamento; o App já ignorava o botão direito ali, então só o comentário mudou. Evidência:
`RE/docs/evidence/v48-ok-window-input.txt`.

### 09/12/2026 — V48 fusão pelo fluxo nativo

Decompilação de `005921C0` (Ghidra headless, `RE/docs/evidence/v48-polymerization-selector.txt`): resultado na lista
modo 6 entre as janelas de OK 0x5B e 0x5C/0x5D; materiais clicados na mão/campo; botão direito recomeça os
materiais; sem cancelamento. `FusionSelectionScreen` passou a seguir esse fluxo (a lista modo 1 com "Choose result",
"Summon", "Cancel" e contador ficou só como fallback sem DAT). Validação: 51490 checks C#, testes RE verdes,
`duel_smoke.sh 1 20` 20/20 (334 ataques), Xvfb em `--duel` com console: Thousand Dragon por Baby Dragon (mão) + Time
Wizard (campo), botão direito reabrindo 0x5C, posição e invocação. Pendente: trace nativo sob Proton, caso sem zona
livre, marcador nativo dos materiais.

### 09/12/2026 — V48 marcador dos tributos e materiais

O contorno vermelho dos tributos e materiais escolhidos deu lugar ao objeto vinculado de `fusion.txt`
(`004874C0`/`004877F0`), criado por `00407B30`, segurando no contador 128 enquanto a escolha segue e desligado de uma
vez por `00486D20`. `004877F0` passou a Partial (cobertura visual 33/40). Achado: o original libera os marcadores
(`00407B70`) e manda os materiais ao cemitério antes da janela de posição; o App pergunta a posição antes. Validação:
51490 checks C#, testes RE verdes, Xvfb (campo e mão, botão direito limpa).

### 10/12/2026 — V48 ordem da fusão como no original

Pedido do mantenedor: seguir a ordem de `005921C0`. O App solta os marcadores (contador até 384) depois da última
escolha e envia `FusionSummonIntent` sem posição; o Core manda magia e materiais e pausa numa decisão
`SummonPosition` antes de invocar. Validação: 51500 checks C# (novo `FusionPositionChecks`, ataque e defesa), testes RE
verdes, `duel_smoke.sh 1 30` 30/30 (468 ataques), `--check-console-startup`, Xvfb (saída dos marcadores, janela de
posição com materiais no cemitério, Thousand Dragon em defesa). Tributos ainda não fazem a saída dos marcadores.

### 10/12/2026 — V48 marcador do tributo pelo objeto de sacrifício

O registro de 09/12 estava errado para tributos: `0059DF40` marca com `00486CA0 → 004879A0 → 00486D80`
(`sacrifice.txt`, modo 0, segura em 128), não com o objeto de fusão. A invocação libera a mesma marca
(`00407AC0 → 00486CC0 → 00487B00`, virtual +14h). Clique repetido ignorado; botão direito limpa e repergunta o sim/não.
Draw `004870B0` relido nas instruções: o renderizador antigo desenhava uma cópia da carta onde o original desenha a aura
(recurso 1) crescendo e girando, mais o brilho `card_pika_h` (recurso 0) depois de 128; estrelas na intensidade do
brilho e com chave de cor. Evidência em `RE/docs/evidence/v48-tribute-*.txt`. Validação: 51501 checks C#, testes RE,
Xvfb (Dark Magician com dois tributos). Pendente: comparação sob Proton.

Complemento (10/12/2026): o comando de tributo 0x68 (`004074F0`) libera a marca e espera o efeito acabar antes de tirar
a carta do campo, um tributo por vez. O App passou a desenhar a carta sob o efeito inteiro e a manter a marca que espera
girando; o crescimento da aura solta é até 2× (não 3×).

### 10/12/2026 — V48 Fusion Gate pelo cursor Activate

A legenda do rodapé deu lugar ao cursor Activate sobre a zona de campo, como a opção 8 de `005A08F0` no original.
Validação: checks C#, testes RE e Xvfb (cursor e janela 0x5B ao clicar).

### 10/12/2026 — V48 Ritual pela janela nativa tipo 9

O Ritual do humano segue `005999D0`: a magia vai ao Cemitério, a janela tipo 9 (dlg 0xCF, estrelas do `ritualdlg.txt`)
fica aberta enquanto cada clique legal no campo ou na mão paga na hora, e só então vem a janela de posição. Core:
`BeginRitualSummonIntent` com decisões `RitualTribute` e `SummonPosition`; App: `NativeRitualDialog` e `RitualDialogScreen`.
Validação: checks C# (51515), testes RE (303), smoke 20/20 e Xvfb (Dark Magic Ritual com escolha da mão e do campo).

### 10/12/2026 — V48 cursor Activate sobre cartas baixadas

`005A08F0` oferece a opção 8 sobre a própria carta da zona de magia/armadilha quando ela pode ser ativada; o App
mostra Activate ali pelos mesmos predicados do Core que o clique usa. Validação: checks C#, testes RE e Xvfb.

### 10/12/2026 — V48/V45 descartes por efeito na janela nativa

`005BCC70` (tipos 1 e 2) leva os descartes de Graceful Charity, Tribute to the Doomed, Magic Jammer, Darkness
Approaches e Return of the Doomed à janela tipo 8 do fim de turno; The Cheerful Coffin mostra OK 0x29, uma carta por
janela e sim/não 0x28. `ctx.ChooseDiscards` marca essas escolhas. Validação: checks C#, testes RE, smoke 20/20 e Xvfb.

### 10/12/2026 — V48/V45 pedidos por carta nas escolhas da mão

`ChooseFromZone.Prompt` carrega o texto nativo (OK antes da escolha). Chosen One mostra 0x49 e 0x4B; Yado Karu e The
Flute of Summoning Dragon viraram laços de uma carta por pergunta (0x1E; 0x24 e 0x23), como `00585B10`/`00587F90`.
Escolhas de contagem fixa vão direto ao clique na mão. Validação: checks C#, testes RE, smoke 20/20 e Xvfb.

### 10/12/2026 — V48 Elegant Egotist pela lista nativa mão+deck

`005846B0` mostra OK 0x19 e uma lista modo 6 com os candidatos da mão e do deck (`00599E30` caso 0x13D). Cards:
`ChooseFromZone.AlsoFromDeck`; Core: candidatos com zona própria. Validação: checks C#, testes RE, smoke e Xvfb.

### 10/12/2026 — V48 anúncio do sorteio do Chosen One

Novo passo `Announce` (decisão `Notice`: texto nativo com OK; o CPU segue direto). Chosen One mostra ao dono
"Your opponent selected …" (dlg 0x108) como o estado 0x78 de `0058FA90`. Validação: checks C#, testes RE, smoke e Xvfb.

### 10/12/2026 — V48 textos nativos das escolhas no campo

`ChooseMonster`/`ChooseSpellTrap` ganham `Prompt` (→ `PendingCardChoice.Prompt`): o App mostra o texto com OK antes
da escolha no campo e tira a legenda provisória. Portados os textos de Blast Juggler, Mystic Box, Two-Pronged Attack,
Riryoku, Insect Imitation, Kunai with Chain, Metalmorph, Shift, Dreamsprite, Crush Card e Multiply; sim/não nativos de
Penguin Soldier (0x73/0x75, troca as escolhas opcionais), Beast of Gilfer (0x42) e Axe of Despair (0x17). O check A06
de FLIP opcional passa a recusar pela pergunta do Penguin. Validação: 51515 checks C#, 303 testes RE (8 pulados),
smoke 20/20, Xvfb (Mystic Box e Penguin Soldier).

### 10/12/2026 — V48 Tributo por efeito e Set do Dust Tornado

Lidos `005BCF00`/`005BCEE0` e o despacho `005BC9F0` de `005BCC70`: tipo 8 (`005A9500`) = OK dlg 0xEC e clique num
monstro próprio para o Tributo; tipo 6 (`005A9D20`) = OK 0x2E (Dust Tornado) ou 0x1F (The Forceful Sentry) e clique na
mão. `TributePrompt.Text` em Axe of Despair, Share the Pain, Summoner of Illusions e Horn of Heaven; `Prompt` no Set do
Dust Tornado. Validação: 51515 checks C#, 303 testes RE (8 pulados), smoke 20/20, Xvfb (Share the Pain).

### 10/12/2026 — V48 escolha na mão do oponente

Capturado sob Proton (Confiscation e The Forceful Sentry forçadas no deck): `005BCEC0`/`005A9B50` mostra OK dlg 0xF4,
vira a mão do oponente de face no lugar e o humano clica a carta. Portado no App (`IsOpponentHandPick`,
`DrawCpuHandCard`, detalhe da carta no hover), sem a lista raylib. Validação: 51515 checks C#, 303 testes RE (8
pulados), smoke 20/20, Xvfb (Confiscation: OK, mão de face, hover, clique, descarte).

### 10/12/2026 — V48 escolhas sem texto

`ChooseMonster.SilentPick` (Prompt vazio): sem janela e sem legenda, como no original, para Penguin Soldier e Beast of
Gilfer. Validação: 51515 checks C#, 303 testes RE (8 pulados), smoke 20/20, Xvfb (Penguin após o sim).

### 10/12/2026 — V48 Greenkappa, Tornado Bird e espíritos elementais

Textos nativos 0x71/0xA1 (com 2) antes das duas escolhas de magia/armadilha; Aqua Spirit e Garuda com o sim/não 0xFA
antes do alvo, sem o botão Done. Validação: 51515 checks C#, 303 testes RE (8 pulados), smoke 20/20, Xvfb (Tornado Bird).

### 10/12/2026 — V48 Fissure em empate

`005883C0`: com empate de ATK o humano vê OK dlg 0x62 e clica; portado como `Prompt`. Skull Lair e Kunai with Chain
divergem do original em regra (ordem da escolha, resposta a ataque) e ficam registrados. Validação: 51515 checks C#,
303 testes RE, smoke 20/20, Xvfb.

### 10/12/2026 — V48 Kunai with Chain e Skull Lair como no original

Kunai with Chain (`00594520`, `0057FAE0`; captura Proton): o humano vê "Designate one of your own monster that you wish
to equip." e escolhe um monstro próprio de face; a armadilha fica equipada (+500 ATK, `EquipmentEffects`). O ramo do
contexto de ataque 0x480 (mudar o atacante para Defesa, caminho da CPU) não foi portado. Skull Lair (`0057CE80`,
`00583240`, `0059DCA0`, `00591040`): virada do Set com alvo, sim/não 0x10E "Use the effect now?"; OK 0xA4 e a lista do
próprio Cemitério (até 12), reaberta sem texto enquanto nenhum monstro de face tem o Nível igual à contagem; banimento;
OK 0x6D e clique no monstro do Nível. Novos: `EffectContext.ActivatedWhileFaceUp`, `ChooseFromZone.CpuCount` (a CPU
escolhe a maior contagem que acerta um monstro do oponente). Corrigido um travamento antigo do App: a oferta "activate
a card?" do início do turno esperava a fase e a fase esperava a oferta (`PhaseWaitsOnQueue`). Validação: 51517 checks
C#, 303 testes RE (8 pulados), smoke 20/20, Xvfb (Skull Lair completo na vez da CPU, com a contagem errada reaberta).

### 11/12/2026 — V48 Rigras Leever como no original

`0058EA30` lido no Ghidra headless ([v48-rigras.txt](../../../RE/docs/evidence/v48-rigras.txt)): cada jogador descarta 1
carta da própria mão, primeiro o dono do FLIP, pelo descarte tipo 1 (`005BCDC0` → `005A90E0`, janela tipo 8 para o
humano). A classe trocou "escolher na mão do outro" por `ChooseFromHandOf(lado) with { Discards = true }`. Unfriendly
Amazon e o ramo 0x480 do Kunai ficaram pendentes (sem rotina achada; ramo só da CPU). Validação: 51520 checks C#,
303 testes RE (8 pulados), smoke 60/60 (938 ataques). Sem captura nativa nem conferência sob Xvfb.

### 11/12/2026 — V48 Kunai with Chain com a janela de 3 opções

O mantenedor testou o original: como jogador, o Kunai ativado contra um ataque abre "Activate which effect?" com 3
opções. A nota de que o ramo 0x480 era só da CPU estava errada (`00594520` caso 0 testa o bit de CPU só para escolher
entre a janela e "ambos"). Portados: passo `ChooseOption` e decisão `EffectDecisionKind.ChooseOption` (opção no
`DecisionIntent`/`SubmitDecision`, `decision ID option N` no console, CPU com `CpuOption`); a janela tipo 3 `0043FD20`
(Update `004402A0`, Draw `00440470`, entrada `004401C0`; [evidência](../../../RE/docs/evidence/v48-nbutton-window.txt),
[instruções](../../../RE/docs/evidence/v48-nbutton-ins.txt), [vtable](../../../RE/docs/evidence/v48-nbutton-vtable.txt)).
Kunai: só Defesa (sem escolha do monstro, vai ao Cemitério), só equipar ou ambos; sem monstro próprio, só a troca;
o Kunai do atacante só equipa. Armadilhas normais que também respondem a ataque são oferecidas quando o
`RespondsToAttack` vale, mesmo sem o `CanActivate`. Validação: 51523 checks C# (com checagens novas da opção na
fila), 303 testes RE (8 pulados), smoke 60/60 (966 ataques), 8 replays (7 Match, relinquished Inconclusive em 987 como antes), console (opções
0/1/2, sem monstro próprio, Kunai do atacante), Xvfb (janela e clique em "Equip effect": equipou e a batalha seguiu).

### 11/12/2026 — V49 Look and feel Enhanced com cartas HD

Novo assembly `Joey.LookAndFeel.Enhanced` (referencia LookAndFeel, Core e Raylib-cs) com `EnhancedLookAndFeel` e
`CardFaceRenderer`; App: `--enhanced`, `--hd-art=DIR`, `--window-scale=N` e `--hd-card-review=OUT.png
[--hd-card-ids=...]` (folha de faces, sem tela). `Joey.Tools hd-art map/fetch`; `MonsterSubtypeCatalog` passou a
público para o Enhanced. Download: 1097 passcodes distintos, 0 falhas (118 MB no cache local). Validação: build Release
da solução, 51528 checks C# (5 novos em `HdCardFaceChecks`: normalização de nomes, mapa embutido, queda para a arte DAT,
decodificação de um Warrior de Efeito e de uma Equip), `--check-console-startup`; sob Xvfb a folha de revisão (13
famílias: Normal, Efeito, Fusão, Ritual, Magias normal/Equip/Campo/Contínua/Rápida/Ritual, Armadilhas normal/Contínua/
Contador) e um duelo a 2× (mão HD, tabuleiro e HUD intactos). Sem comparação de pixels do Classic antes/depois: o
caminho Classic não cria câmera nem renderer e mantém o canvas 800×600 com filtro point (inspeção de código).

### 11/12/2026 — V49 arte mais antiga e Fast por padrão

O mantenedor notou Dark Magician e Red-Eyes com arte diferente. Causa: no `cardinfo.php?misc=yes` o `id` de 15 cartas é
uma arte alternativa (Dark Magician 46986420 em vez de 46986414). `hd-art map` agora lê o passcode canônico do banco
simples (primeira impressão = arte mais antiga) e o `misc` só para nomes beta; o mapa lista todas as variantes e o
`fetch` baixa todas (80 novas, 1177 no total, 0 falhas), referenciando só a canônica. 8 cartas trocaram de arte
(Dark Magician ×3, Red-Eyes, Flame Swordsman ×2, Blue-Eyes Ultimate, Parasite Paracide), conferidas na folha de revisão.
`EnhancedLookAndFeel` passa a Speed 2 (Fast) e tem precedência sobre os perfis de tempo (respeita `--mute-joey`, avisa
que ignora `--instant`); `--check-console-startup` cobre os casos. Validação: build Release, 51528 checks,
console OK. Replay Classic `chainlink-replay.ydr` pelo harness do App (antes desta troca): Match, 143 comandos.

### 11/12/2026 — V49 sprites de data/ com precedência sobre o data.dat

`ResourceOverlay` (Core) ligado ao `Archive.Read`; `EnhancedLookAndFeel.SpriteOverlayDirectory`/`OverridesResource`/
`CreateResourceOverlay` (virtuais; padrão `data`, `.bmp`/`.yga`); App: `--data-overlay=DIR`, relatório na partida.
`/data/` no `.gitignore`. Validação: 51530 checks (2 novos: troca de sprite por caminho sem caixa, manifesto e caminho
novo ignorados, leitura pausada), console OK; sob Xvfb a 2×, `fie_normal.bmp` extraído, alterado e posto no overlay
substituiu o tabuleiro no duelo ("1 sprite(s) ... replace data.dat entries").

### 11/12/2026 — V49 sprites ampliados e pipeline reproduzível

`HighResolutionSprite` (Enhanced: fator, sangria, alpha nativo reamostrado), `ResourceOverlay.HighResolutionPathFor`,
`DatGraphics.UploadHighResolution` (dimensões nativas no `Texture2D`, mipmaps, trilinear) e
`--export-upscale-input=DIR --sprite-prefix=P` (sem janela; 419 sprites de `j/duel`, 0 falhas).
`tools/upscale/upscale_sprites.sh` + `pinned.env` (Real-ESRGAN ncnn Vulkan v0.2.5.0, SHA-256 e5aa6eb1…0c96) +
`sprites.conf`. Primeiro uso: tabuleiro `fie_normal` 4× (`realesrgan-x4plus`, 2280×2400) e `j/duel/life/` 2×
(anime, 18 sprites); 1 min 29 s numa Intel ADL-N. Duas execuções independentes: mesmos SHA-256 nos 19 arquivos.
Sob Xvfb a 2×: HUD de LP com bordas limpas e sem halo verde, mesma geometria; o modelo geral alisa demais o granulado
da pedra do tabuleiro (escolha estética em aberto). Validação: build Release, 51535 checks (5 novos).

### 11/12/2026 — V49 upscale no Windows

`tools/upscale/upscale_sprites.ps1` (Windows PowerShell 5.1 / PowerShell 7): mesmo pipeline, `pinned.env`,
`sprites.conf` e manifesto do `upscale_sprites.sh`, com o build Windows da mesma versão do Real-ESRGAN. O hash desse
zip é fixado no primeiro uso (o script baixa, mostra o SHA-256 e para até `ESRGAN_WINDOWS_SHA256` ser preenchido);
nada foi baixado nesta máquina, a pedido do mantenedor. Não executado: sem PowerShell aqui, o primeiro uso no Windows
é o teste.
