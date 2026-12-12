# VISUALS — detalhes dos itens

Estado atual de cada item, com mais detalhe que o [PLANS.md](../../PLANS.md). Os relatos (PR, CI, evidência, limitações) ficam em [history/VISUALS.md](history/VISUALS.md), sob o mesmo ID; novos relatos vão para lá, e este arquivo só muda quando o estado do item muda. Compactado em 04/12/2026 sem apagar texto: tudo o que saiu daqui está no histórico.

> **Método (decisão 22/11/2026): assembly-first.** O mantenedor aponta diferenças visuais; o agente investiga `joey_pc.exe` antes de escolher sprites, coordenadas, cores ou timing. Capturas são oráculos de validação, não substitutos da análise da rotina. Registrar endereços, ramificações de estado, argumentos, recursos, grau de certeza e cenários de teste; deixar `Pending` quando o assembly não estiver esclarecido. Detalhes: [pendências assembly-first](../../RE/docs/research/visual-assembly-first-backlog-2026-11-22.md) e [instruções aos agentes](../../AGENTS.md#política-obrigatória-engenharia-reversa-primeiro-para-apresentação).
>
> **Apresentações de ações do duelo** devem se ligar à fila em `A03`, respeitando os gates e a ordem nativa; nem toda rotina Draw representa um comando (HUD, hover e objetos persistentes podem atualizar/desenhar independentemente). VISUALS pode implementar contratos e modelos isolados antes de A03, sem introduzir uma segunda fonte de ordem de regras.

**Critério de conclusão visual:** fidelidade observável de **posição/tamanho por pixel e tempo por update** em 800×600, cobrindo progressivamente todos os elementos (carta, mão, texto, HUD, LP, fases, efeitos e transições). Não é necessário reproduzir GDI/opcodes/estrutura interna, mas deve-se demonstrar de onde vieram os valores. Conferir o [contrato de fidelidade visual](../../docs/architecture/visual-fidelity-goal.md) e documentar divergências mensuradas.

## Histórico concluído (sem ID)

- [x] `Joey.LookAndFeel` independente do Core e do raylib, com perfis Classic/Fast/Silent/Instant, clock não bloqueante, overrides e integração inicial de realce de texto no `Joey.App`.
- [x] Achados estáticos da `analise-visual` consolidados em `Joey.LookAndFeel`: mão/hover, posições espelhadas, update de ativação e explosão, passes/alpha e critérios de despacho, com testes e ligação parcial à raylib.
- [x] Prévia visual de ativação jogável em raylib com os quatro YGAs originais do DAT local, modelo nativo de três passes, clock de protótipo e perfis Classic/Fast/Instant.
- [x] Pausa histórica após a prévia de ativação para priorizar regras; **superada** pela meta atual de alpha com fidelidade visual.
- [x] `RE/scripts/compare_visual_frames.py`: compara PNGs alinhados 800×600 sem redimensionar (diferença, máscara, overlay, métricas por painel). `VisualReviewScreen` registra a ação do mesmo sprite de cursor selecionado. Não implica paridade nativa. Ver [protocolo](../../RE/docs/research/visual-frame-comparison-2026-11-22.md).

## V01 — Instrumentação Frida: tabela de cosseno e log de Draw

<a id="v01"></a>

Status: `Parcial`. Validar coleta 34 dos blits da espada no Windows e ampliar para as demais famílias.

[Histórico](history/VISUALS.md#v01--instrumentação-frida-tabela-de-cosseno-e-log-de-draw)

## V02 — Contrato nativo de renderização da carta

<a id="v02"></a>

Status: `Parcial`. Fechar lados, rotação, pivô e posição ATK/DEF.

[Histórico](history/VISUALS.md#v02--contrato-nativo-de-renderização-da-carta)

## V03 — Sprites originais no lugar de placeholders

<a id="v03"></a>

Status: `Parcial`. Validação DAT passa. Investigar os controles transitórios de seleção e descarte.

[Histórico](history/VISUALS.md#v03--sprites-originais-no-lugar-de-placeholders)

## V04 — Troca de sprite da espada de ataque

<a id="v04"></a>

Status: `Parcial`. Comparar pixels e verificar o recorte superior. Correlacionar a sequência inteira com o perfil battle.

[Histórico](history/VISUALS.md#v04--troca-de-sprite-da-espada-de-ataque)

## V05 — ATK/DEF em monstros no campo

<a id="v05"></a>

Status: `Parcial`. Chave e intensidade RGB565 ligadas ao renderer; validar frames pareados e retorno à base.

[Histórico](history/VISUALS.md#v05--atkdef-em-monstros-no-campo)

## V06 — LP flutuante por origem do dano/cura

<a id="v06"></a>

Status: `Parcial`. Slot do combate comum ligado à fila. Mapear flags do dano especial, integrar hold e comparar gráficos/cadência.

[Histórico](history/VISUALS.md#v06--lp-flutuante-por-origem-do-danocura)

## V07 — Aviso de mudança de jogador/turno

<a id="v07"></a>

Status: `Parcial`. Texto e giro integrados; alpha do YGA e cor pela perspectiva como no original (V07.3). Próximo: rasterizador `0051EBD0` e compositor.

[Histórico](history/VISUALS.md#v07--aviso-de-mudança-de-jogadorturno)

## V08 — Ícones e indicadores sobre cartas (`00419B70`, `0041A070`, `0041A3B0`)

<a id="v08"></a>

Status: `Parcial`. Banco DAT confirmado; semântica A/B, compositor, integração e validação.

[Histórico](history/VISUALS.md#v08--ícones-e-indicadores-sobre-cartas-00419b70-0041a070-0041a3b0)

## V09 — Cursor `Attack` na Battle Phase

<a id="v09"></a>

Status: `Parcial`. Elegibilidade conferida no duelo contra a CPU. Comparar precedência, hotspot e seleção de alvo com o original.

[Histórico](history/VISUALS.md#v09--cursor-attack-na-battle-phase)

## V10 — Cursores `SetAttack`/`SetDefense`

<a id="v10"></a>

Status: `Parcial`. Pulso próprio do cliente e hotspots integrados. Validar a escala e as variantes em janela.

[Histórico](history/VISUALS.md#v10--cursores-setattacksetdefense)

## V11 — Janela de seleção e fusão (foco de cobertura)

<a id="v11"></a>

Status: `Parcial`. Chave RGB565 ligada aos fundos; validar capturas pareadas, ambos os lados, scroll e outras famílias. Validar as duas rotas de fusão.

[Histórico](history/VISUALS.md#v11--janela-de-seleção-e-fusão-foco-de-cobertura)

## V12 — Indicador de corrente desativada (`004531C0`)

<a id="v12"></a>

Status: `Parcial`. Jinzo normal/especial ligado à fila; validar captura, demais gatilhos e compositor.

[Histórico](history/VISUALS.md#v12--indicador-de-corrente-desativada-004531c0)

## V13 — `DebugOverlayEnabled` na UI

<a id="v13"></a>

Status: `Concluído`.

[Histórico](history/VISUALS.md#v13--debugoverlayenabled-na-ui)

## V14 — Auditoria visual da Alpha em 800×600

<a id="v14"></a>

Status: `Parcial`. Respostas e descarte auditados. Fechar composição da seleção e revisar sobreposição dos controles provisórios.

[Histórico](history/VISUALS.md#v14--auditoria-visual-da-alpha-em-800600)

## V15 — Matriz de comparação por elemento visual

<a id="v15"></a>

Status: `Parcial`. Comparações pareadas com executável e log V01.

[Histórico](history/VISUALS.md#v15--matriz-de-comparação-por-elemento-visual)

## V16 — Demais Draws do inventário

<a id="v16"></a>

Status: `Parcial`. Validar a rota de saída após vitória e os gatilhos das demais famílias pendentes.

[Histórico](history/VISUALS.md#v16--demais-draws-do-inventário)

## V17 — Cadência nativa de update/draw e blending

<a id="v17"></a>

Status: `Parcial`. Manter como pendências o caminho base 11→4, os recortes lateral e superior e a entrega do buffer no Windows.

[Histórico](history/VISUALS.md#v17--cadência-nativa-de-updatedraw-e-blending)

## V18 — Áudio e vozes

<a id="v18"></a>

Status: `Parcial`. Reação local de ativação ligada ao gate de voz. Validar reprodução com Voice.dat e comparar a ordem em execução.

[Histórico](history/VISUALS.md#v18--áudio-e-vozes)

## V19 — Fidelidade sistemática das demais telas/efeitos

<a id="v19"></a>

Status: `Pronto`. Demais telas e efeitos depois de carta/ATK/DEF.

[Histórico](history/VISUALS.md#v19--fidelidade-sistemática-das-demais-telasefeitos)

## V20 — Banco coin (00457520)

<a id="v20"></a>

Status: `Parcial`. Ponte A03 no console lab; ligar produtores reais, verificar reflexão, remap e blend.

[Histórico](history/VISUALS.md#v20--banco-coin-00457520)

## V21 — Banco dice (00456B90)

<a id="v21"></a>

Status: `Parcial`. Graceful Dice aciona o dado em duelo. Coletar comparação do produtor E2 e seguir com Skull Dice e Blind Destruction.

[Histórico](history/VISUALS.md#v21--banco-dice-00456b90)

## V22 — Remoção break (00450FD0)

<a id="v22"></a>

Status: `Parcial`. Validar a apresentação do tributo e as exceções, caudas e composição das remoções.

[Histórico](history/VISUALS.md#v22--remoção-break-00450fd0)

## V23 — Corrente (0041F870)

<a id="v23"></a>

Status: `Parcial`. Os indicadores "CHAIN LINK" com número seguem a corrente real do Core (0A ao fechar, 0B antes de cada resolução), com o gate nativo e a chave pela cor do canto. A captura Proton de uma corrente real confirmou o escalonamento de 5 updates por elo, já aplicado. Próximo: comparação pixel a pixel num mesmo contador.

[Histórico](history/VISUALS.md#v23--corrente-0041f870)

## V24 — Destaque contextual affect (0040E260)

<a id="v24"></a>

Status: `Parcial`. Affect no duelo para equipamento, campo, aura e restrições modelados; máscara aproximada. Completar contínuos e seletor 58. Viagem Equip em V32.

[Histórico](history/VISUALS.md#v24--destaque-contextual-affect-0040e260)

## V25 — Ativação alternativa (00450AD0)

<a id="v25"></a>

Status: `Parcial`. Cadência 73 observada em replay; produtores específicos de Graverobber/Crush Card identificados. Ligar eventos específicos A03, confirmar gatilhos ao vivo e rotas 72/1E.

[Histórico](history/VISUALS.md#v25--ativação-alternativa-00450ad0)

## V26 — Exclusão (0043DBE0)

<a id="v26"></a>

Status: `Parcial`. Efeito ligado a BanishCommand aplicado; confirmar transferência real à zona `0x0F` e despacho, variantes e som.

[Histórico](history/VISUALS.md#v26--exclusão-0043dbe0)

## V27 — Layerfont A (00455FF0)

<a id="v27"></a>

Status: `Parcial`. Compositor e integração em modo nativo.

[Histórico](history/VISUALS.md#v27--layerfont-a-00455ff0)

## V28 — Layerfont B (00456360)

<a id="v28"></a>

Status: `Parcial`. Compositor, dimensões provisórias e integração.

[Histórico](history/VISUALS.md#v28--layerfont-b-00456360)

## V29 — Ajuda (0045E4A0)

<a id="v29"></a>

Status: `Parcial`. As 24 mensagens resolvidas por linha do manifesto (`NativeHelpKey`). O clique sem ação pede a mensagem pelo motivo do Core (`RefusalReason`): ativação (condições não atendidas, setada no turno, magia normal na Battle Phase, zona cheia, bloqueio por efeito, fora de hora), invocação (já invocou, tributo, zona cheia, Battle Phase) e monstro (posição já mudada/travada, já atacou, ataque bloqueado, LP insuficiente). Sem produtor ainda: 10, 13, 14, 15, 16, 21. A precedência entre motivos é inferida; falta comparar com captura nativa.

[Histórico](history/VISUALS.md#v29--ajuda-0045e4a0)

## V30 — Vija / Destiny Board (004584C0)

<a id="v30"></a>

Status: `Parcial`. Fechar Draw (+4 por Draw; flag final diverge do predicado inclusivo).

[Histórico](history/VISUALS.md#v30--vija--destiny-board-004584c0)

## V31 — Bust-up de reações do Joey

<a id="v31"></a>

Status: `Parcial`. Abertura, resultado e reações do Joey (seletores `00402BE0`/`004030F0`, Set `00403700`, Draw `00416BC0`, voz pelo WAV) no duelo contra a CPU. Próximo: reaction10 (código 13) e IDs especiais.

[Histórico](history/VISUALS.md#v31--bust-up-de-reações-do-joey)

## V32 — Viagem visual de equipamento (00456740)

<a id="v32"></a>

Status: `Parcial`. Validar gate/despacho de equipamento (57) e comparar em janela a viagem de transferência e retorno de controle.

[Histórico](history/VISUALS.md#v32--viagem-visual-de-equipamento-00456740)

## V42 — Janela nativa de posição (dlg 0xF7)

Status: `Parcial`. Janela genérica do processador de invocação especial (`005AB830`, tipos 2 e 5 → `005AC870`/`005AD210`); o tipo 5 vem de `005ADB10`, usado por Monster Reborn, Dark Magic Curtain, rituais, Polymerization, De-Fusion, Cyber Jar, Insect Imitation e outros 14 primários (varredura de chamadas no EXE). Core: passo `SpecialSummonAskingPosition` e decisão `SummonPosition` (Aceitar = Ataque, Recusar = Defesa; Defesa face-down quando o produtor passa 0, como Cyber Jar). App: janela tipo 6 portada (`004404E0`/vtable `005DADE0`: base do sim/não, duas cartas a ±50 px, marca de 16 updates com piscar, `decide.wav`), também para a Toon da mão, Monster Reborn (revival aceita Defesa face-up), rituais e Polymerization (substituem os botões provisórios de posição). Falta: CPU nativa `005AE270`/`005AE0A0` (hoje heurística `PrefersDefense`), setas do teclado (`00440900`), sobreposição branca exata (+0xAC, 0x40) e comparação com o original.

[Histórico](history/VISUALS.md#v42--janela-nativa-de-posição-dlg-0xf7)

## V43 — Giro e virada de carta assentada no campo

<a id="v43"></a>

Status: `Parcial`. Porta do Update `00418B60` do objeto de carta (opcode 0x80 → `0040CD70` modo 2 → `0040CFA0`, som `card_open.wav`): 8 updates de 0x20; meia-volta pelo progresso, quarto de volta por metade dele no sentido mais curto; a virada estreita a largura pelo cosseno de `A52EE8`, dobrada em 0x80. Cobre todo `MonsterPositionChanged` (troca manual, Flip Summon, revelação por efeito e o novo virar para baixo). Falta: decodificar qual sprite `0041F2E0` usa durante a virada (inferido: verso depois de 0x80), a revelação de defensor em batalha (sem evento hoje) e comparação quadro a quadro com o original.

[Histórico](history/VISUALS.md#v43--giro-e-virada-de-carta-assentada-no-campo)

## V44 — Janela nativa de cara ou coroa (tipo 7)

<a id="v44"></a>

Status: `Parcial`. `NativeCoinCallDialog` (LookAndFeel) + `CoinCallDialogScreen` (App) portam o Update/Draw de `005DAE18`: base da V33 sem faixa de botões (texto + 0x32), dlg 0x38, moedas `coin_rotate.bmp` quadros 6 (chamada 0, esquerda) e 13 (chamada 1, direita) em 525∓50, 25 px acima da base; hover por pixel opaco a intensidade cheia, a outra a 0x80; clique/Enter fixa a chamada, pisca no bit 1 por 16 Updates e fecha. Setas levam o ponteiro às moedas. Chamada 0 = `Accept` = cara (inferido do estado 0x7F). Falta: captura Proton da janela (pixels, texto, piscar) e confirmar que a esquerda é cara.

[Histórico](history/VISUALS.md#v44--janela-nativa-de-cara-ou-coroa-tipo-7)

## V33 — Prompt nativo de ativação (sim/não)

Status: `Parcial`. Caixa nativa (VT 005DAD68) no lugar do painel provisório, conferida com a captura 81 em Proton: geometria, abertura e fechamento, círculo de clique, cancelamento pelo botão direito, paleta `@n` e texto revelado. Também nas respostas a invocação/ataque: o "yes" libera o clique na carta baixada, com o cursor "Activate" sobre as cartas que o Core aceita, e o direito reabre a pergunta. Próximo: avanços de glifo do GDI e deslizar do cursor.

[Histórico](history/VISUALS.md#v33--prompt-nativo-de-ativação-simnão)

## V34 — HUD de LP e carta em destaque

Status: `Parcial`. Os dígitos (`lp_123.bmp`) e as barras seguem o `lifepoint.txt` lido pelo `0047C660`. A carta em destaque fica em (2,74), conferida em capturas Proton. Próximo: placar de partida, efeitos de dano e transparência dos dígitos (ajuste fino).

[Histórico](history/VISUALS.md#v34--hud-de-lp-e-carta-em-destaque)

## V35 — Ritmo entre ativação e resolução de uma resposta

<a id="v35"></a>

Status: `Parcial`. Causa achada no original: o brilho da ativação clareia a carta (scratch branco, `00450260`), e o App a escurecia com preto, o que escondia a armadilha até a destruição. Corrigido, e o brilho segura a fila pelos 20 updates do opcode 72. Falta a mistura exata e uma comparação quadro a quadro.

[Histórico](history/VISUALS.md#v35--ritmo-entre-ativação-e-resolução-de-uma-resposta)

## V36 — Contagem e altura das pilhas (0043C980)

<a id="v36"></a>

Status: `Parcial`. Contagem, sombra, faixa lateral por degrau e carta do topo deslocada seguem os blits medidos no original. As pilhas do adversário ficam giradas, e o cemitério mostra a carta do topo. As viagens de compra e de ida ao cemitério pousam no topo deslocado, como `0045C140` (sonda 88). Durante o embaralhamento, a pilha do deck encolhe, some e volta como no modo 6 nativo. Falta só a comparação de pixels.

[Histórico](history/VISUALS.md#v36--contagem-e-altura-das-pilhas-0043c980)

## V37 — Consulta do cemitério e carta do topo no painel

<a id="v37"></a>

Status: `Parcial`. O clique na pilha abre a lista nativa do cemitério em modo consulta (`00597E90` → `0040C940`, modo 3, filtro −1), que fecha com o botão direito. O hover na pilha e nas cartas da lista leva a carta ao painel lateral. Falta a rota nativa do hover da pilha e a barra de rolagem original.

[Histórico](history/VISUALS.md#v37--consulta-do-cemitério-e-carta-do-topo-no-painel)

## V38 — Ordem da destruição em batalha

<a id="v38"></a>

Status: `Parcial`. No original (sondas 89/90) o número de dano e o LP vêm antes da explosão do monstro destruído. O Core agora enfileira o dano antes do registro de remoção. FLIP e efeitos de dano em batalha resolvem antes da explosão, como no original; o descarte aleatório mostra o brilho e a roleta da mão (sonda 91). Falta a reação do Joey (Joey.AI) e comparar a compra por dano.

[Histórico](history/VISUALS.md#v38--ordem-da-destruição-em-batalha)

## V39 — Pergunta de ataque direto (dlg 0xDF)

<a id="v39"></a>

Status: `Concluído no sandbox`. Estado nativo `005A1580`: atacante que pode atacar direto com monstros do outro lado pergunta ao humano (sim → ataque direto, não → escolha de alvo); a CPU não é perguntada. O App mostra a janela sim/não nativa. A CPU do sandbox já declara ataque direto com esses monstros (`CpuDuelController`, `CanAttackDirectly`), como o estado 0 nativo. Falta só comparação com o original.

[Histórico](history/VISUALS.md#v39--pergunta-de-ataque-direto-dlg-0xdf)

## V40 — Pilha de cartas banidas

<a id="v40"></a>

Status: `Concluído no sandbox`. Seta `jyogai_*` na região 0F (0043D670) com contagem, piscar na chegada e realce ao passar o mouse; o clique abre a lista `excludelist` (modo 4); banir do campo dispara a animação de exclusão e o som 0x10000024 (`ignore.wav`, tabela de sons antes de 005EFD88). Sem comparação lado a lado com o nativo.

[Histórico](history/VISUALS.md#v40--pilha-de-cartas-banidas)

## V45 — Escolha pela própria mão e sem destaque de elegíveis

<a id="v45"></a>

Status: `Parcial`. Escolhas da própria mão por clique na mão; sem bordas de elegibilidade. Próximo: cursor nativo da escolha e diálogo do prompt (dlg 0x29/0x0C/0xEB), marcador de tributos.

Achado (10/12/2026): o banco `cursor\cursor_e.txt` não tem cursor de escolha (só `cursor00`/`cursor01` e os balões de ação), então a escolha pela mão usa o ponteiro comum, como o App já faz (`LegalHandActions` vazio com descarte pendente; o ramo de ações fica fora com escolha pendente). O pedido é por carta: The Cheerful Coffin (`00589030`, [evidência](../../RE/docs/evidence/v48-handpick.txt)) abre no estado 0x80 a janela de OK com dlg 0x29, pede uma carta na mão (`005BCDC0` → `005BCC70`), e depois de cada descarte, se ainda houver monstro, pergunta sim/não dlg 0x28 ("Do you wish to discard a Monster card…?", tipo 1) para continuar. Próximo: portar esse padrão (OK com texto da carta, uma escolha por vez, sim/não para continuar) no lugar da legenda e dos botões Skip/Done provisórios, começando pelas cartas cujo callback já foi lido.

Feito (10/12/2026, descartes por efeito): `005BCC70` tipos 1 (`005BCDC0` → `005A90E0`) e 2 (custo `005BCE00` → `005A91F0`) reusam a janela tipo 8 do descarte de fim de turno (dlg 0xEB, um verso por carta devida): Graceful Charity (`00588260`), Tribute to the Doomed e Magic Jammer (`0057D7C0`, 1), Darkness Approaches (2), Return of the Doomed (`0057DC10`, 1). The Cheerful Coffin (`00589030`): OK dlg 0x29, uma carta por janela, sim/não dlg 0x28 para seguir enquanto houver monstro. Cards: `ctx.ChooseDiscards` marca a escolha (`ChooseFromZone.Discards` → `PendingCardSelection.Discards`); App: a janela tipo 8 conta os descartes do efeito, sem legenda nem Skip/Done. Conferido sob Xvfb (Graceful Charity: janela com 2 versos, 2 cliques, descartes; Coffin: OK, janela com 1 verso, sim/não, "no" encerra). Limitação: o original descarta cada carta na hora; o Core descarta as escolhidas juntas ao fim (a primeira fica na mão até a segunda). Pendente: Yado Karu (0x1E), Dust Tornado (0x2D), Flute of Summoning Dragon (0x24/0x23), Chosen One (0x49/0x4B), Elegant Egotist.

Feito (10/12/2026, pedidos por carta da mão): `ChooseFromZone.Prompt` leva o texto nativo mostrado com OK antes da escolha (`005BF800` sem tipo de janela); escolhas da mão com contagem fixa ou com texto vão direto ao clique na mão, sem legenda nem botões, e entram ao completar a contagem. Chosen One (`0058FA90`): OK 0x49, o monstro; OK 0x4B (2), as duas magias/armadilhas. Yado Karu (`00585B10`): sim/não 0x1E, uma carta ao fundo do deck, e a pergunta de novo enquanto houver mão. The Flute of Summoning Dragon (`00587F90`): OK 0x24 ("Dragon", dlg 0x1F5), um Dragão e a posição; sim/não 0x23 antes do segundo. Dust Tornado: sim/não 0x2D (já no Core) e o clique direto. Conferido sob Xvfb (Yado Karu: pergunta, devolução, pergunta de novo, "no"; Chosen One: dois OKs, escolhas, sorteio e janela de posição). Flute sem conferência ao vivo (precisa de Lord of D.). Feito depois: Elegant Egotist como no original (`005846B0`): OK 0x19 e uma lista única modo 6 com os candidatos da mão e depois do deck (`00599E30` caso 0x13D), então a posição; `ChooseFromZone.AlsoFromDeck` monta a lista (cada candidato guarda sua zona). Conferido sob Xvfb (duas Harpie Lady Sisters, a do deck invocada). Feito depois: o sorteio do Chosen One anuncia ao dono "Your opponent selected …" (dlg 0x108, estado 0x78 de `0058FA90`) com OK, pelo novo passo `Announce` (decisão `Notice` do Core; o CPU segue sem janela); conferido sob Xvfb. Pendentes: quando o CPU usa Chosen One, o original faz o humano escolher entre as três (`005BCFE0`), aqui ainda sorteado; Dust Tornado após o sim chama `005BCEE0` (outro tipo de `005BCC70`), não lido.

Feito (10/12/2026, textos das escolhas no campo): `ChooseMonster.Prompt`/`ChooseSpellTrap.Prompt` levam o texto nativo da carta (`PendingCardChoice.Prompt`), mostrado com OK antes da escolha no campo pelo mesmo caminho dos 63 textos de `00593440`, sem legenda. Lidos (`RE/docs/evidence/v48-field-pick-targets.txt`, `v48-field-pick-cards.txt`): Blast Juggler `00593CF0` (0x69, 0x6A), Mystic Box `005963E0` (0x94, 0x95), Two-Pronged Attack `00594C00` (0x82, 0x83, 0x84), Riryoku `005961C0` (0x92, 0x93), Insect Imitation `00596BE0` (0x9A), Kunai with Chain `00594520` (0x79 antes do monstro próprio), Metalmorph `00593A20` (0x65), Shift e Dreamsprite `00596910` (0x0F), Crush Card `0057D560` (0x11), Multiply `0057D8F0` (0x13 com "Kuriboh"). Sim/não nativos via `Confirm.Question`: Penguin Soldier `00594200` (0x73, escolha, 0x75, escolha; antes eram escolhas opcionais com Done), Beast of Gilfer `005965E0` (0x42 com o nome), Axe of Despair `0057C6E0` (0x17 com o nome). Conferido sob Xvfb: Mystic Box (OK 0x94, escolha, OK 0x95, escolha, destruição e controle) e Penguin Soldier (0x73, escolha, 0x75, "no", devolução). Pendentes: escolhas sem texto nativo (Penguin após o sim, Beast of Gilfer, Skull Lair) ainda mostram a legenda provisória; Kunai com as duas partes usa a janela de 3 botões 0x103 no original e o alvo da troca de posição é o atacante, não escolhido; Axe of Despair após o sim e Share the Pain/Summoner of Illusions/Horn of Heaven chamam `005BCF00` (lido depois, abaixo); Dreamsprite tem um sim/não 0xE2 só para a carta 0x4DB, não portado; Skull Lair pede a quantidade (0xA4) antes do alvo no original.

Feito (10/12/2026, tipos 6 e 8 de `005BCC70`): o despacho `005BC9F0` leva o tipo 8 (`005BCF00`) a `005A9500`: o humano vê OK dlg 0xEC "Select a monster as Tribute." e clica um monstro próprio (`005AA440(0xF000F0)`, `0056A140`), oferecido na hora (`00577B30`) quando o terceiro argumento é 1, repetindo pela contagem. Portado com `TributePrompt.Text` em Axe of Despair (após o sim 0x17), Share the Pain (`0057C660`), Summoner of Illusions (`0057C6A0`) e Horn of Heaven (`0057D870`). O tipo 6 (`005BCEE0`) leva a `005A9D20`: OK dlg 0x2E para Dust Tornado (0x446) ou 0x1F para The Forceful Sentry (0x435), depois o clique na mão; Dust Tornado portado (`Prompt` na escolha da mão). Evidência: `RE/docs/evidence/v48-bcf00.txt`, `v48-bc9f0.txt`, `v48-bcc70-kinds.txt`. Conferido sob Xvfb: Share the Pain (OK 0xEC, clique, os dois Tributos). Pendente: a escolha do oponente de Share the Pain (`005897E0`) não lida.

Feito (10/12/2026, mão do oponente): `005BCEC0` (tipo 5, `005A9B50`) capturado sob Proton com Confiscation e The Forceful Sentry ([notas](../../RE/docs/research/v48-native-prompt-windows-2026-12-09.md)): OK dlg 0xF4, a mão do oponente fica de face no lugar (girada, `00579930` bits 3/4), hover/moldura/detalhe de sempre, clique escolhe e a mão volta de costas. Portado: escolhas da mão do oponente pelo humano contra a CPU (`IsOpponentHandPick`) não usam mais a lista raylib. A suposição anterior de 0x1F para a Sentry estava errada: 0x1F é o caso da Sentry com alvo no próprio lado (tipo 6). Pendente: Rigras Leever no original faz cada lado descartar da própria mão (tipo 1), diferente da carta atual. Feito depois: escolhas que o original faz sem texto (`ChooseMonster.SilentPick`) não abrem janela nem legenda: Penguin Soldier após cada sim (`00594200`) e Beast of Gilfer após o sim (`005965E0` estado 2); conferido sob Xvfb (Penguin). Ainda com legenda provisória: The Unfriendly Amazon (rotina nativa não localizada), Fissure em empate, Skull Lair (o original pede a quantidade 0xA4 antes do alvo), a troca de posição do Kunai with Chain. Feito depois ([v48-pair-flips.txt](../../RE/docs/evidence/v48-pair-flips.txt)): Greenkappa (`00593F80`, OK 0x71 com 2) e Tornado Bird (`00597270`, OK 0xA1 com 2) mostram o texto uma vez e as duas escolhas seguem sem texto; Aqua Spirit e Garuda (`0057CD40`) perguntam sim/não 0xFA antes do alvo, no lugar da escolha opcional com o botão Done (nenhuma carta usa mais escolha opcional no campo). Conferido sob Xvfb (Tornado Bird). Feito depois: Fissure em empate (`005883C0`) mostra OK dlg 0x62 antes do clique (conferido sob Xvfb); [v48-fissure.txt](../../RE/docs/evidence/v48-fissure.txt). Fica para trilha de regras: Skull Lair no original pede 0xA4, abre a lista do Cemitério (`0040C940` modo 0x23) e só depois o alvo do nível igual à contagem; Kunai with Chain só responde a um ataque (o alvo da troca é o atacante) e oferece a janela de 3 botões 0x103; The Unfriendly Amazon segue sem rotina nativa localizada.

[Histórico](history/VISUALS.md#v45--escolha-pela-própria-mão-e-sem-destaque-de-elegíveis)

## V46 — Pilha do Fusion Deck e consulta dos monstros de fusão

<a id="v46"></a>

Status: `Parcial`. A pilha do Fusion Deck é o terceiro objeto de pilha (região 0C): centro de `0045C280` pela tabela `005DB5D0`, (284,460) no lado próximo e (766,140) no distante; mesmo Draw `0043C980` (sombra, faixa, verso no topo), sem contagem, que `0043CFCB` só imprime nas regiões 0D/0E. O clique na pilha própria chama `0040C940(lado, 1, −1, 0xC)` → lista `fusionlist` (modo 1), consulta igual à do cemitério. Falta: decidir pelo filtro `00599E30` se o Fusion Deck do adversário também abre (hoje não abre, hipótese conservadora) e comparar pixels com o original.

[Histórico](history/VISUALS.md#v46--pilha-do-fusion-deck-e-consulta-dos-monstros-de-fusão)

## V47 — Janelas nativas arrastáveis

<a id="v47"></a>

Status: `Parcial`. Observado pelo mantenedor (09/12/2026): as janelas do original se movem ao clicar e segurar. Leitura estática: `0043E140` está no slot 5 de 11 vtables (`005DAC44` base das listas, `005DACF8`, `005DAD30`, `005DAD68` sim/não, `005DADA8`, `005DADE0` posição, `005DAE18` moeda, `005DAE50`, `005DAE88`, `005DAEC0`, `005DAEF8`) e as listas chegam a ele por `0043AD50`. Com a janela assentada (+14h = 0) e sem resposta (+19h = 0): sem arrasto, roda a entrada da janela (+20h) e, se o ponteiro está no corpo (`004881E0`, retângulo pelo centro e +2Ch/+30h) e o botão acabou de ser pressionado (entrada +2Ch), liga +18h e guarda a pega = ponteiro − centro. Durante o arrasto, enquanto o botão segue pressionado (entrada +0Ch), centro = ponteiro − pega, limitado a X ∈ [−largura/4, 800 + largura/4] e Y ∈ [−altura/4, 600 + altura/4]; ao soltar, +18h volta a 0. O centro nasce em (525,300) (`005DB570` e 0x12C, `00487E98` e `0043A3D2`), então cada janela nova volta ao meio. Implementado (09/12/2026): `NativeWindowDrag` (LookAndFeel) com o ramo de arrasto e a pega; o App calcula a geometria no centro de origem e desenha a janela transladada (`WindowSpace`, matriz rlgl) com o ponteiro deslocado de volta para os hit tests, no sim/não, na posição, na moeda e nas listas nativas (fundo e miniaturas). Corpo = retângulo de largura da base × altura do quadro (sim/não, posição, moeda) ou do fundo (listas). Hipótese conservadora: a pega só começa fora dos controles (botão, carta, moeda), para não perder o clique; o original testa só o corpo depois da entrada da janela. Conferido sob Xvfb: moeda e lista arrastadas, hover/foco seguindo. Falta: confirmar sob Proton o caso do clique num controle e a largura +2Ch exata de cada tipo; os botões provisórios das listas (V48) ficam fixos.

## V48 — Substituir UI simples do raylib no modo fiel

<a id="v48"></a>

Status: `Parcial`. Feito (09/12/2026): a barra de rolagem nativa das listas substitui "< Prev / Next >" e o contador. Objeto em lista +1C0h (vtable `005DAC0C`): manifesto `*_scroll*.txt` (`0043BA30`, número = espessura/botão/caixa/barra, ex. 21/26/17/260 no cemitério; sprites barra, caixa, setas normal/acesa/pressionada com deslocamento xxxyyy), só com mais de 5 cartas, posição = primeira carta visível 0..total−5, página 5. Hit test `004867F0` (seta −1/1, trilha −2/2, caixa 3), Update `004869A0` (passo no clique, repetição a cada Update depois de 16, caixa segue o ponteiro), Draw `0043BDE0` (barra centrada no topo + valor do manifesto pai, caixa e setas). Conferido sob Xvfb no cemitério com 8 cartas (seta acesa no hover, clique avança uma carta). Pendente: o modo 1 (só a consulta do Fusion Deck, V46) desenha a caixa com ondulação pelo cosseno (`0043BE72`) e tem hit test próprio; comparação de pixels sob Proton.

Feito (09/12/2026, confirmação): o original não tem botão de confirmar nas listas (`0043AD90`). Modos 7..0x27 marcam a carta (piscando) e a lista termina sozinha quando a contagem chega a min(necessário, total); clicar numa escolhida desfaz e renumera. Modo 6 ou ≥ 0x28: escolha única, termina na hora. Botão direito (entrada +34h ou tecla 0x14): modo ≤ 5 fecha; 0x18..0x27 termina se houver escolha; 7..0x16 nada. Portado em `CardSelectionScreen` (escolha de zona) e `BanishSummonSelectionScreen` (custo de banimento, modos 7–9): sem rótulos, Done/Skip/Cancel/Position; o botão direito com zero escolhas numa lista opcional pula (inferido do fechar dos modos ≤ 5); invocação que pode ser baixada pergunta a posição pela janela tipo 6. Testes C# e RE verdes; conferência visual sob Xvfb/Proton pendente.

Legendas do rodapé (achado, 09/12/2026): o texto de pedido (`005BF800`, ex. dlg 0x03 "Please select 1st monster as Tribute", 0x29, 0x43, 0xEB) só é lido pelas janelas que `005BF9C0` constrói (tabela `005BFC8C`: 0 → `0043F120` um botão, 1 → `0043F740` dois, 2/3 → `0043FD20` N botões, 6 → `004404E0` posição, 7 → `004409F0` moeda, 8 → `00441210` janela com lista de miniaturas `card_list_card.txt`, 9 → `00441780`). Não há leitor do texto fora de `005BF5xx..005BF9xx`, então o original não tem linha de rodapé: cada legenda vira a janela do tipo que o fluxo pede. O descarte de fim de turno usa tipo 8 (`005A90E0`: dlg 0xEB + `005BF9A0(8,0)`), o que contradiz a nota V45 de "nenhuma janela abre"; observar sob Proton antes de trocar.

Feito (09/12/2026, descarte de fim de turno): o mantenedor lembrou que uma janela mostra quantas cartas faltam descartar, mas a escolha é feita direto na mão; o assembly confirma. Tipo 8 (`00441210`, vtable `005DAE50`): base de diálogo sem botões, altura = bloco de texto + 0x28 (`00441442`) arredondada para par; Draw `00441620` desenha, assentada, um verso de `data/mini/list_card.txt` (entrada 0, `card_ura.bmp`) por descarte pendente (`005A9050`, byte baixo de `00A55D3C`) em metade do tamanho mini, centro em X = esquerda + W + i·passo (passo H/2, ou (largura − 2W)/n se não couber) e Y = base − 0x19; Update `004415E0` fecha sozinha quando a contagem zera (`005A9060`); arrastável (`0043E140`). Portado em `NativeDiscardCountDialog` + `DiscardCountDialogScreen`; a legenda "Discard N to end turn" e a bolha "Discard" sobre a mão saíram (o cursor nativo não tem ação de descarte). Conferido sob Xvfb num duelo contra a CPU: a janela abre no End Phase com 7 cartas, um verso; clicar a carta descarta, a janela sobe e o turno passa. Pendente: pixels sob Proton; se descartes de efeito (dlg 0x29, 0x0C) usam a mesma janela.

Feito (09/12/2026, janela de OK): captura 94 sob Proton ([nota](../../RE/docs/research/v48-native-prompt-windows-2026-12-09.md)). Todo texto de pedido (`005BF800`) abre uma janela; sem `005BF9A0` é a do tipo 0, `0043F120`, com um botão OK (grupo 0 de `button_e.txt`). Monster Reborn mostra dlg 0x5E com OK e só depois abre a lista modo 6 (`selectlist`), e a posição sai na janela tipo 6. Portado: `NativeYesNoButton.Ok` e `ShowPromptDialog` sobre a janela sim/não (mesma base, faixa de botão, arrasto); escolhas de efeito do Cemitério mostram 0x5E antes da lista e usam os modos de seleção (6, 6 + N, 0x17 + N) em vez do `gravelist`. Conferido sob Xvfb: OK → lista de tijolos → posição. Tributo e equipamento (segunda captura 94 com cartas forçadas no topo do deck, `RE/scripts/native_force_cards.py`): o tributo pergunta sim/não com dlg 0x01/0x02 (`005BF9A0(1, 0)` em `0059E7F7`) e, com Sim, os tributos são escolhidos direto no campo, sem legenda; o equipamento abre a janela de OK com dlg 0x65 e depois a escolha no campo, sem legenda. Portado em `DuelScreen` (legendas do rodapé removidas); conferido sob Xvfb o tributo (console `spawn`: sim/não igual à captura, Sim → escolha no campo); o OK do equipamento usa o mesmo `ShowPromptDialog` já conferido no Monster Reborn. Pendente: textos por carta (`00592BB0`), botão direito do OK, ATK/DEF e ícone das miniaturas da lista, se o descarte de efeito (0x29) usa o tipo 8.

Feito (09/12/2026, textos de alvo por carta): `00593440` (passo de alvo no campo de 63 cartas, 13 callbacks `target_preparation`) chama `00592BB0`, que troca o resource ID por um dlg (ex. Stop Defense 0x66, MST 0x8D, Dragon Seeker 0x6C com "Dragon") e o mostra na janela de OK; depois a escolha é no campo, sem legenda. Portado em `NativeTargetPrompt` (tabela, `%s` de `005BDF40`) e `NativeDialogTable` (texto lido do DAT); o App abre o OK antes de `PendingCardChoice`, do alvo de magia em monstro e do alvo de Magia/Armadilha. Conferido sob Xvfb com Stop Defense e MST. Pendente: captura nativa sob Proton; cartas fora de `00593440` mantêm a legenda provisória.

Feito (09/12/2026, botão direito do OK): a entrada da janela de OK (`005DACF8` +20h, `0043F4D0`) só roda o botão; a do sim/não (`0043FAF0`) é a que lê o botão direito e a tecla 0x14. O OK não tem cancelamento, como o App já fazia por hipótese; agora é leitura do assembly.

Feito (09/12/2026, fusão): o seletor do Polymerization `005921C0` (também Fusion Gate, por `00591739`) não usa a lista modo 1. Com o humano: estado 0x80 põe dlg 0x5B ("Select from the list a Fusion Monster…") na janela de OK; 0x7F abre a lista modo 6 (`0040C940(side, 6, …)`, escolha única); depois dlg 0x5C/0x5D (2/3 materiais, `005919B0`) na janela de OK; 0x7D lê cliques no próprio campo (região 0) ou mão (0xB), recusando em silêncio o que `00592040`/`00568580`/`0056A030` rejeitam; o botão direito (`00A54E54 & 0x102`) limpa as marcas (`00486D20`) e volta a 0x7E, que pergunta 0x5C/0x5D de novo; completo, a invocação passa por `005ADB10` (janela de posição). Sem cancelamento nativo: Backspace segue como adaptador do cliente. Portado em `FusionSelectionScreen` (o painel procedural fica só sem DAT). Marcador dos materiais escolhidos: contorno do cliente até portar o objeto vinculado `00486CE0 → 00487C70 → 004874C0` (Draw `004877F0`). Conferido sob Xvfb em `--duel` com o console (Thousand Dragon = Baby Dragon na mão + Time Wizard no campo): OK 0x5B, lista de tijolos, OK 0x5C, clique na mão, botão direito reabre 0x5C, mão + campo, janela de posição, invocação. Pendente: trace nativo sob Proton (dlg 0x5B, modo 6, 0x5C) e o caso sem zona livre.

Feito (09/12/2026, marcador da escolha; tributo corrigido em 10/12, ver abaixo): cada tributo ou material escolhido recebe o objeto vinculado de fusão (`00486CE0 → 00487C70 → 004874C0`, vtable `005DBD54`, recurso 0 de `duel/effect/fusion.txt`, Update `004877B0`, Draw `004877F0`), criado pelo comando `00407B30`; durante a escolha ele não é liberado e para no contador 128 girando; `00486D20` (botão direito na fusão, recomeço do tributo em `0059DF40`) desliga todos de uma vez. Portado em `DuelPickMarkPresentation` com `NativeAttachedFusionTimeline` e o compositor raylib da revisão (paridade de pixel de `00422C00` pendente); sem banco de fusão no DAT, volta o contorno do cliente. Diferença de ordem achada: no estado 100 de `005921C0` cada material recebe o comando de liberação `00407B70` (contador até 384, espera todos acabarem) e vai ao cemitério antes da invocação (`005ADB10`, janela de posição); no App a posição é perguntada antes e o Core move materiais e invoca juntos. Conferido sob Xvfb: marcador no Time Wizard (campo) e no Baby Dragon (mão), some no botão direito.

Feito (10/12/2026, ordem da fusão, pedido do mantenedor): como em `005921C0`, completa a escolha os marcadores se soltam (`00407B70`, contador até 384), os materiais e a magia saem e só depois `005ADB10` pergunta a posição. Core: `FusionSummonIntent.Defense` nulo faz o lote mandar magia e materiais e pausar numa decisão `SummonPosition` (o App mostra a janela 0xF7, a CPU responde pela política existente) antes do `SpecialSummonCommand`; CPU, console e online seguem passando a posição direto. Teste `FusionPositionChecks`; conferido sob Xvfb (saída dos marcadores, janela de posição com os materiais no cemitério, invocação em defesa).

Feito (10/12/2026, tributo): o tributo não usa o objeto de fusão. `0059DF40` marca cada escolha por `00486CA0 → 004879A0 → 00486D80` (vtable `005DBD24`, camada 0x110, `duel/effect/sacrifice.txt`), em modo 0: Update `00487060` para no contador 128. Clique repetido na mesma zona é ignorado (sem desmarcar); botão direito (`00A54E54 & 0x102`) chama `00486D20` e volta ao estado 1, que pergunta o sim/não de novo. Confirmada a invocação, o comando `00407AC0 → 00486CC0 → 00487B00` acha a marca e a libera (virtual +14h) em vez de criar outra (modo 1 só sem marca, caso da CPU). Draw `004870B0` relido nas instruções: banco 0 `card_pika_h` (brilho), 1 aura amarela, 2/3 estrelas; a aura cresce de escala 0 a 1 até 128 (`contador << 9`), intensidade `cos >> 9` até 0x80, gira pelo ângulo +18h acumulado no Draw (+4 por Draw parado; ver `AngleStep`) e é desenhada no ângulo negado; solta, cresce até 2× (`since << 9`, `since` ≤ 256) e some por `cos(since/2)·0xB0`; o brilho entra depois de 128 com intensidade `cos(contador − 256) >> 8` (≤ 255), um quarto de volta se o slot tem o bit de defesa, e depois de 256 vira dois passes girando e encolhendo (`(384 − since) << 8`, o primeiro a meia intensidade); as estrelas usam a intensidade do brilho. O Draw não pinta a carta (a cópia da miniatura do renderizador antigo saiu); a carta é a do campo: o comando de tributo 0x68 (`004074F0`) roda por carta, espera os efeitos (caso 0), libera a marca (caso 1), espera de novo até a liberação acabar (caso 2) e só então tira a carta do campo (caso 3). Logo a carta fica sob o efeito inteiro e os tributos saem um depois do outro, como na fila do App; a marca que espera segue girando. Portado em `NativeTributeFrame` (LookAndFeel) e `DrawTributeFrame`; a marca segura (`DuelPickMarkPresentation`) vira o `TributePlacement` com o contador e o ângulo herdados, e segue segurando enquanto espera a vez. Estrelas agora com a chave de cor do canto, como no Set. Conferido sob Xvfb (Dark Magician com Time Wizard e Baby Dragon: aura segura, clique repetido ignorado, botão direito repergunta, liberação em sequência). Pendente: comparação sob Proton; a viagem da carta ao cemitério no caso 3 (`0040CE10`); o caso Toon (posição antes, as marcas somem durante a janela); o bit 14 de +24h lido como defesa é inferência (`00A55D7A & 1`).

Feito (10/12/2026, Fusion Gate): a legenda "Click Fusion Gate to Fusion Summon" saiu. No original, o produtor de opções `005A0150` manda a zona de campo (região 10) e a de magia/armadilha (região 5) para `005A08F0`, que oferece a opção 8 (bit 3, Activate; ciclo `005B8910` pela tabela `005DD980`) sobre a própria magia face para cima cujo efeito pode começar (`00568030`, `0057E490`) ou sobre a carta baixada ativável (`0057ED20`); sem legenda. O App mostra o cursor Activate sobre o campo quando `CanUseFusionGate`. Conferido sob Xvfb (cursor Activate sobre Fusion Gate, clique abre o OK 0x5B). Feito depois (10/12/2026): o cursor Activate também aparece sobre a própria carta na zona de magia/armadilha (região 5, `0057ED20`/`0057E490`) quando o clique começaria a ativação; o App usa os mesmos predicados do Core do caminho do clique (`CanActivateOwnCard`, também usado na mão). Conferido sob Xvfb (Dark Magic Ritual baixado: Activate, clique abre a janela tipo 9; zona vazia: ponteiro comum). Pendente: as outras opções que `005A08F0` liga sobre cartas baixadas (bits 0/2/4 por `0045E240`).

Feito (10/12/2026, Ritual): fluxo nativo do humano (`005999D0`). Estado 0x80: a magia vai ao Cemitério, dlg 0xCF ("Please offer the necessary monsters to match the required number of stars.") e `005BF9A0(9, nível)`: janela tipo 9 (`00441780`, vtable `005DAE88`, banco `ritualdlg.txt`, altura = texto + 0x28). Update `00441AD0` chama `005995E0` a cada quadro: clique legal no próprio campo ou mão (`00599140`: L ≥ R e L < m + R, senão subconjunto por `00599570`; mão exige zona livre) paga na hora (campo `00577B30`, mão `00575AF0`) e a janela fecha quando nada mais é devido. Draw `00441B10`: uma estrela por nível do monstro, a partir da borda esquerda do texto, passo largura + 2 (ou (texto − largura)/n), centro 0x19 acima da base; sprite 1 nas devidas, 0 nas pagas. Depois, estados 100/99: posição (`005ADB10`). Core: `BeginRitualSummonIntent` gasta a magia e encadeia decisões `RitualTribute` (uma por escolha, sem cancelar) e `SummonPosition`; App: `NativeRitualDialog` (LookAndFeel) e `RitualDialogScreen`, legenda do rodapé fora do modo fiel. Conferido sob Xvfb (Dark Magic Ritual: Curse of Dragon da mão, Battle Warrior do campo com a aura de sacrifício, estrelas acendendo, janela de posição, Magician of Black Chaos em ataque). Limitações: sem captura Proton; o CPU segue usando a intenção explícita `RitualSummon` (resultado igual, sequência distinta); sem DAT o App usa a escolha antiga no tabuleiro.

Inventário (09/12/2026) do que ainda usa `Button`/`Label`/retângulos do raylib fora do debug (F3):
- Listas nativas (`NativeSelectionListScreen`): "< Prev"/"Next >" e o contador "n/N" no lugar da rolagem `grave_scroll`; contorno Lime (escolhida) e Gray (não selecionável) nas miniaturas.
- Seleções sobre lista nativa (`CardSelectionScreen`, `FusionSelectionScreen`, `BanishSummonSelectionScreen`): cabeçalho e linhas de ajuda em texto raylib; botões "Done", "Skip", "Position: ATK/Set DEF" e contador "Selected: n/N" (a fusão nativa não usa mais lista de materiais nem botões; "Choose result"/"Summon"/"Cancel" só no fallback sem DAT). O painel escuro 555×502 só aparece quando o manifesto nativo falta.
- Tributos e materiais escolhidos: marcadores nativos (materiais desde 09/12, tributos com o objeto de sacrifício desde 10/12).
- Escolha na própria mão (V45): rótulo em (10,587) e botões "Done"/"Skip" em y 562.
- Rodapé do duelo (`DuelScreen`): legendas em (10,587) para escolha pendente sem texto nativo, Spell/Trap sem texto nativo e ritual (Fusion Gate saiu em 10/12); botão "Done" (132,584) da escolha opcional.
- Bolha de descarte (retângulo arredondado + texto) sobre a carta da mão no fim do turno.
- Fallbacks sem DAT: caixa de decisão (`DrawLegacyEffectDecision`), LP em texto, painel de detalhe com fonte padrão.
- Fora do duelo: menu principal e inspetor de deck inteiros em UI raylib (fora do escopo do modo fiel do duelo, por ora).
- `DuelActivationScreen`: o retângulo branco da ativação é o scratch nativo (`00450260`), não UI provisória.
Ordem sugerida: navegação das listas (V37), botões de confirmação das seleções (dlg/`button_e.txt`), depois legendas do rodapé (achar o equivalente nativo de cada uma antes; algumas podem não existir no original).

Kunai with Chain e Skull Lair (10/12/2026): passam a seguir o original (`00594520`/`0057FAE0`; `0057CE80`, evidências
`v48-kunai.txt` e `v48-skull-lair.txt`). Kunai: texto "Designate one of your own monster that you wish to equip.",
monstro próprio de face, +500 ATK como equipamento; falta o ramo 0x480 (resposta ao ataque mudando o atacante para
Defesa). Skull Lair: sim/não 0x10E só quando virada do Set; OK 0xA4 e a lista modo 0x23 do próprio Cemitério,
reaberta sem texto quando a contagem não acerta Nível algum; OK 0x6D e clique no alvo. Janela de N botões (tipos 2/3,
`0043FD20`, `3taku_*`) lida em `v48-nbutton.txt`, ainda sem uso no App. Travamento da oferta do início do turno
corrigido (`PhaseWaitsOnQueue`): o original pergunta com DP aceso.

Rigras Leever (11/12/2026): o FLIP nativo (`0058EA30`, [evidência](../../RE/docs/evidence/v48-rigras.txt)) não segue o
texto. No estado 0x80 o dono descarta 1 carta da própria mão (`005BCDC0(lado, 1, 0, 0)`, tipo 1 → `005A90E0`: dlg 0xEB
na janela tipo 8 para o humano) e no 0x7F o outro jogador descarta 1 da própria (`005BCDC0(outro, 1, 0, 1)`, flag 2
passada a `00575970`); mão vazia pula o lado. Portado: cada lado escolhe da própria mão com `Discards`. Unfriendly
Amazon (P001): nenhuma comparação com 0x597 nem com o índice 0x3A0 no `.text`; a manutenção deve vir de uma tabela,
precisa de captura antes de trocar o pedido. Kunai 0x480: corrigido abaixo (o humano também recebe as 3 opções).

Kunai with Chain e janela de opções (11/12/2026): o mantenedor viu no original, como jogador, "Activate which effect?"
com 3 linhas; a nota anterior ("só a CPU") estava errada. `00594520` caso 0: no contexto 0x480 com atacante do oponente
de face, em Ataque e não blindado (`0056C510`), o humano recebe dlg 0x103 + `005BF9A0(3, -1)` e a CPU fica com "ambos";
sem monstro próprio, só a troca, sem janela; fora do ataque, só o equipamento. Caso 1 grava opção + 1 (1 = só Defesa,
sem escolha; 2 = só equipar; 3 = ambos). Portado: passo genérico `ChooseOption` (decisão `ChooseOption` do Core, opção
0-based no `DecisionIntent`, console `decision ID option N`) e a janela tipo 3 (`0043FD20`, vtable `005DADA8`, evidência
[v48-nbutton-window.txt](../../RE/docs/evidence/v48-nbutton-window.txt)): base sem a faixa 0x28 (00487E70 modo 0), um
botão do grupo 3 de `button_e.txt` (`3taku_*`: máscara, waku, waku2, on) por opção, centro em
`cy + texto + 0xE + (i − n)·0x17 − h/2` (sobre as últimas n linhas), botões desenhados antes do texto (`00440470`),
sem cancelamento (004401C0 só cancela com padrão ≥ 0). Conferido sob Xvfb (janela e clique em "Equip effect").
O texto aparece todo de uma vez: `004402A0` chama o +10h do objeto de texto com -1, não com 1 como `004880E0`
(inferido: o original mostra o texto e -1 só faz sentido como "tudo"). Pendente: setas do teclado (`004402A0` move o
foco e o cursor, entrada 1/2), o foco inicial na opção 0 com o cursor levado a ela (`00440170`), o recuo de 2 espaços
das linhas (nosso quebrador descarta espaços no começo da linha; sem captura que mostre o recuo) e o runner de replays
(responde a opção padrão; um replay com só Defesa ou só equipar ainda não é mapeado).

## V49 — Look and feel Enhanced: cartas em alta definição

<a id="v49"></a>

Status: `Movido para ENHANCEMENTS` (11/12/2026). O trabalho e as pendências viraram os itens E1–E4 da trilha [ENHANCEMENTS](ENHANCEMENTS.md). O ID fica reservado aqui, sem renumeração.

## V50 — Pedra, papel e tesoura antes do duelo

<a id="v50"></a>

Status: `Parcial`. Pedido do mantenedor (11/12/2026). Lido no Ghidra headless (evidências `RE/docs/evidence/v50-*.txt`):
a cena de vtable `005DBB80` (Init `0045E670`, Update `00460640`, que atualiza e desenha) roda entre a abertura do
Joey e o duelo. Recursos: `j\janken\janken.txt`, índice = ordem das linhas (0x19 `jya_eye_1`, 0x21 `belt1`, 0x27
`bg_kabe_l`), posição X·1000 + Y, `?` = letra do idioma. Init pede `0x20000002` (stream 2, `m_jyank.wav`). Estados:
0 esteiras aceleram (32 updates); 1 o jogador escolhe a caixa da fileira de baixo (hover freia a esteira; clique ou
grupo 6; setas = grupos 3/4 com warp `0047FC80`), som 0 (`cursor.wav`) e o sorteio offline da CPU (`00461210(0xFC65)`:
símbolo `rand % 3`, um novo sorteio se empatar a partir da 2ª rodada, `rand & 1` = quem começa se a CPU vencer);
2 as duas fileiras centram as caixas escolhidas (16 updates); 3 as caixas se abrem (+0x10 até 0x100) e o resultado é
`(cpu − jogador) mod 3` (0 empate, 1 jogador vence, 2 CPU vence); 4 no empate conta 8 e volta pelo estado 3 de −0x100
até 0, e então nova escolha; fora do empate, no contador 8 a mão perdedora (sprite `símbolo·5 + 13`) é escurecida no
lugar por `004F64E0(0xA0)` e em 0x20 segue; 5 entram as caixas First/Second; 6 o vencedor humano escolhe (fileira de
cima = o próprio assento, de baixo = o outro), som 1 (`decide.wav`); 7 a escolhida centraliza e a cena termina em
contador > 0x180. `005F328C` = assento que começa; só o XOR com `005F3288` importa. Blits pela vtable de superfície
`005DC6EC` (+0C opaco, +08/+4C chave do canto, +18 intensidade, +44 preenchimento do palco, `004226C0` 90°,
`00422A20`/`00422C00` rotozoom recortado em (200,50)–(600,550)).

Implementado (11/12/2026): `NativeJankenScene` e `NativeJankenResources` (LookAndFeel), `JankenScreen` (App, tick no
ritmo do perfil; Instant usa 30/s porque é um jogo), `DatGraphics.DimmedCornerKeyedBitmapTexture`, `Duel.FirstPlayer`
/ `ChooseFirstPlayer` (Core; padrão 0, travado no primeiro intent admitido). Só no duelo contra a CPU; headless,
replay de tempo, console, online e hotseat seguem com o lado 0 começando. Teste `NativeJankenChecks` (64 sementes:
empate, vitória do jogador e da CPU; escurecimento, sons, quem começa; ordem do manifesto). Conferido sob Xvfb:
escolha, mãos, WIN, First/Second, duelo com a CPU começando ao escolher Second.

Inferido/pendente: teclas físicas dos grupos (setas, Enter); o warp só segue o teclado (gate de `0047FC80` não
lido); cor de preenchimento do +44 (preto); fundo limpo a preto por quadro (equivalente, cada Update cobre a tela);
ramo de revanche do Init (pula o jogo) e o fade `0055D4F0(0x2A, 0x10, 0, 0x100)` da saída não modelados; caminho de
link (`00461370`) só offline; RNG da cena separado do RNG do duelo (`Random.Shared`, não o fluxo UI `0055C140`);
empate de Exodia inicial resolvido pela ordem de quem começa (fora do corpus). Falta captura nativa sob Proton.

## V51 — Transição do janken para o duelo e fundo do Duel Start

<a id="v51"></a>

Status: `Parcial`. O mantenedor viu no original um escurecimento da tela inteira junto do "Duel Start" (12/12/2026).
Lido no Ghidra headless (evidências `RE/docs/evidence/v51-*.txt`). `0055D4F0(tipo, passo, início, fim)` no gerenciador
de cenas (jogo + 0x38C) liga +44/+45, guarda o tipo em +6C e arma o fader +48 (`0055C350`/`0055C320`). O laço
principal (`00411336`..`004113D3`) não atualiza a cena nova enquanto +44 vale: no primeiro quadro (+45) copia a tela no
slot 2 (`00411750(2)`, superfície 800×600 em +28); a cada quadro copia o slot 1 (+18) na tela, chama `0054DC50(tipo,
tela, slot 2, 0, 0, nível, 0, 0xFF, 0)` e avança o fader (`0055C370`: nível += passo até o fim); acabou, +44 = 0. Tipo
0x2A (`00553A40`, tabela `005ECB50`): a linha y do slot 2 é desenhada quando `(y & 15) <= nível >> 4` (0 nada, 0x100
tudo); 0x2B é a ordem inversa. Saídas do janken: `00461040` copia a tela no slot 1, pede 0x2A e troca para a cena 3;
`004611A8` copia a tela no slot 2, escurece com `004F64E0(0x80)`, pede 0x2A e troca para a 4 (mesmo padrão em
`00421CC3` e `0044DEDE`). A Draw do Duel Start (`00451980`, Update `00451950` com o som `0x10000004`) pinta o slot 2
(jogo + 0x3B4) na tela inteira antes do logo.

Proton (12/12/2026, roteiro 95 e um watchpoint; capturas privadas em `scratch/v51-proton/`): a saída offline é
`00461080` (tipo 0x2A, sem escurecer no janken): o último quadro do janken vai para o slot 1 e a cena 3 (duelo,
`0044C3E0`) começa; a persiana termina no tabuleiro vazio. Outros tipos vistos: menu → abertura 0x20 (`0048AD46`),
abertura → janken 0x4B (`0041828B`), mão perdedora 0xA0 (`00460D7C`). O escurecimento é o objeto dim da cena do
duelo (cena + 0x10, global `005F3400`, Update `00486290` chamado de `0044DD98`): +4 estado, +5 alvo, +8 modo, +C
nível 0..0x100, +10 velocidade. O construtor do Duel Start (`00451738`) liga alvo 1, modo 0, velocidade 0x20.
Ligando (nível 0): slot 1 e slot 2 recebem a tela, o slot 2 é escurecido por `004F64E0(0x80)`, nível += 0x10; depois
`004246F0(tela, slot 2, slot 1, 0, 0, nível)` desenha o slot 2 numa faixa no meio [300 − off, 300 + off), off =
300·nível >> 8, com borda de 32 linhas misturada a i·8, e nível += 0x20 até 0x100 (tela = slot 2). Enquanto o dim
está ligado ou o nível não é 0 a cena do duelo não atualiza; escuro, só a camada 2 de efeitos (onde vive o Duel
Start) atualiza e desenha. A Draw `00451980` pinta o slot 2 (jogo + 0x3B4) e o logo e, no contador 0x140, zera o
alvo: o dim sai pelo caminho inverso e o deal começa.

Implementado (12/12/2026): `NativeSceneWipe` (fader e persiana) e `NativeDuelDim` (estado, faixa, linha do tempo
`Opening`: captura, 8 passos de faixa, 40 updates do Duel Start no escuro, escuro, 8 passos de saída). O App redesenha
o último quadro do janken, passa direto à cena do duelo com os efeitos parados e mostra as linhas do quadro que a
persiana ainda não cobriu; o efeito `DuelOpening` dura a linha do tempo inteira e é desenhado por último, sobre o
quadro do duelo (preto a meia opacidade = intensidade 0x80, aproximação sem a quantização RGB565). Testes em
`NativeJankenChecks`.

Inferido/pendente: a ordem exata das linhas da borda inferior em `004246F0` (tomada como espelho da superior); se a
faixa e o logo coincidem no quadro em que o nível chega a 0x100; o som do Duel Start no início do dim (não no
primeiro update escuro). Outras trocas de cena (0x20, 0x4B) não usam a transição ainda.

## V52 — Transições menu → abertura e abertura → janken

<a id="v52"></a>

Status: `Parcial`. Sob Proton (roteiro 95, `scratch/v51-proton/janken-exit.log`) o menu pede `0055D4F0(0x20, 0x10, 0,
0x100)` em `0048AD46` e a abertura do Joey pede `0055D4F0(0x4B, 0x10, 0, 0x100)` em `0041828B` (tabela `005ECB50`;
evidências `RE/docs/evidence/v52-transition-*.txt`). Tipo 0x20 (`00555570`): d = (W + H)·nível >> 8; linhas H/2 − d/2
.. H/2 + d/2, cada uma com largura `_ftol(2·sqrt(d·d/4 − i²))` centrada em W/2, recortada na tela. Tipo 0x4B
(`00557DE0` chama `00558880` com faixa 0x10 e sentido 1): (H + 17)/16 faixas; com p = (faixas + 16)·nível >> 8, a faixa
k mostra suas primeiras min(16, p − k) linhas (de cima). Nível ≥ 0x100 copia tudo.

Implementado (12/12/2026): `NativeSceneWipe.NewSpan` para 0x2A, 0x20 e 0x4B; `SceneTransitionScreen` guarda o
último quadro do canvas (slot 1), deixa a cena nova desenhar e desenha o slot 1 fora do alcance do efeito, um passo
por update. A abertura não avança durante a íris; o janken faz um Update/Draw (sem isso o primeiro quadro é preto) e
depois espera. Conferido sob Xvfb (íris do menu para o muro "duel", faixas da abertura para as caixas). Testes em
`NativeJankenChecks`.

Conferido sob Proton (12/12/2026, capturas privadas em `scratch/v52-proton/`): a íris abre do centro sobre o muro
"duel" e as faixas descem da abertura para as caixas do janken, como no App; o quadro novo do janken já mostra as
caixas e a faixa vermelha sem texto, o que bate com a cena nova desenhando uma vez antes do slot 2. Inferido: o
mecanismo exato desse primeiro quadro (`+45`). O original parte do submenu Duel Mode (V53).

## V53 — Submenu Duel Mode

<a id="v53"></a>

Status: `Pendente`. Visto sob Proton (12/12/2026): Duel Mode troca os botões do menu por Single Duel, Match Duel, uma
linha desabilitada, Replay Mode e 2-Player Duel, sobre o mesmo fundo; Single Duel inicia a íris 0x20 para a abertura.
O App inicia o duelo contra a CPU direto da linha Duel Mode. Próximo: ler a cena do menu (`0048AD46` e vizinhos) para
a troca de botões e a transição entre os dois menus.
