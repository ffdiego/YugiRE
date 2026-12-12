# PLANS.md — YugiRE jogável primeiro

> **Meta:** completar a experiência de *Joey the Passion* em C# com regras reutilizáveis e apresentação clássica, usando o original como **oráculo sob demanda**. O código e a evidência já obtidos permanecem úteis.
>
> **Decisão 26/11/2026:** CARDS implementa rapidamente pelo DAT em Joey.Cards; ACTIONS/VISUALS mantêm rigor nativo; AI reproduz decisões em Joey.AI. Validação principal por duelos diferenciais e snapshots de decisões, sem exigir testes por carta.

## Foco atual

**A11 — o App igual ao original no mesmo replay (desde 02/12/2026).** Ordem, durações e visual dos comandos no perfil Classic, medidos pelo harness de tempo contra o playback do original ([comparação](RE/docs/research/replay-timing-comparison.md)). As cartas restantes seguem a API por classes (A10/C06): uma classe pequena em `Joey.Cards/Cards/` por carta com efeito, com passos genéricos executados pela fila, sem `if` por ID na engine. Validação do dia a dia: build, testes, `RE/scripts/duel_smoke.sh` e o harness de replay.

<a id="trilhas-de-trabalho-como-despachar-um-agente"></a>

## Como despachar um agente

Quatro trilhas com IDs estáveis: ACTIONS (fila/scheduler, console, traces), CARDS (regras e cobertura), VISUALS (fidelidade visual), AI (decisões CPU). As trilhas ONLINE (modo online, 04/12/2026) e ENHANCEMENTS (look and feel Enhanced opt-in, 11/12/2026) também têm IDs estáveis, mas não têm badge. Comandos: `continue o trabalho`, `continue o trabalho em <TRILHA>`, `faça <ID>` ou `/goal <objetivo>`. **Preferência (25/11/2026): um agente único, uma fatia ativa por vez, com objetivo explícito e execução autônoma.** As quatro trilhas são uma organização do backlog, não uma obrigação de paralelizar.

1. Ler Foco atual, Contrato da fila e a trilha pedida, se houver. Respeitar objetivo/ID explícito, gates e dependências; conferir PRs/branches ativos. Na dúvida, escolher a frente e o item Pronto ou Parcial com maior ganho funcional provável por esforço (desbloqueios, cobertura jogável, fidelidade, evidência disponível, risco e custo de validação). Executar dependências mínimas de outras trilhas sem delegação por padrão. CARDS começa por A08/C12 e pode implementar novas famílias imediatamente pela fila; C18 é consulta opcional.
2. Entregar uma fatia vertical pequena (regra → fila → integração jogável → manifesto; sem teste por carta).
3. Atualizar **apenas checkbox ao concluir, Status e Próximo passo** do item no PLANS.md. Estado detalhado do item em `docs/plans/<TRILHA>.md`; relato de fatia (PR, CI, evidência e limites) em `docs/plans/history/<TRILHA>.md`, sob o ID. Nunca acrescentar relatos a PLANS.md.
4. Achados novos viram IDs no fim da trilha; nunca renumerar ou reutilizar. Revisar bloqueios quando dependências fecharem.
5. Relatório curto: comportamento, testes, limitações, próximo ID sugerido. C12 exige inventário do legado restante e lacunas de cobertura, sem meta de linhas. Em `/goal`, continuar autonomamente após cada checkpoint até alcançar o objetivo ou um limite real; se bloqueado, registrar a pendência e escolher outra fatia útil compatível com o objetivo.

Status: `Pronto`, `Em andamento`, `Bloqueado por X`, `Aguardando evidência`, `Parcial`, `Concluído`. Uma sessão escritora por vez na main; ver [Colaboração](docs/agents/autonomy-and-git.md#colaboração).

## Badges das quatro frentes

ACTIONS: marcos A concluídos / marcos A numerados (não porcentagem de opcodes); regenerar `python RE/scripts/publish_actions_progress.py` após mudança na trilha. CARDS: Done+Verified / 771 cartas e contagem de Partial separada, `python RE/scripts/publish_playability.py`. VISUALS: Draw implementadas inclusive Partial / Draw identificadas, `python RE/scripts/publish_visual_coverage.py`. Cada métrica tem seu próprio denominador e não é estimativa de esforço restante. O workflow publica os JSONs automaticamente; commitar os gerados atualizados, nunca ajustar percentuais manualmente.

AI: decisões equivalentes / comparáveis, com cobertura e inconclusivos separados; publicar badge somente quando houver corpus e comparador. Duelos equivalentes / comparáveis é métrica global.

## Regras de priorização

1. Priorizar o que o jogador consegue fazer de verdade; fatias verticais pequenas, não número de callbacks. Na ausência de prioridade explícita, maximizar ganho funcional provável por esforço e franquia, privilegiando desbloqueios reutilizáveis e trabalho validável; não alternar frentes só por equilíbrio de badges.
2. CARDS: descrição do DAT local e regras da edição Joey; efeitos por família em Joey.Cards. Sem teste, callback, pesquisa ou documento individual obrigatório. Ghidra sob demanda para divergências. Atualizar manifesto com cobertura e limitações.
3. Done significa implementada e integrada no escopo jogável anunciado, não verificada; Verified exige comparação nativa. Testes por carta e comparadores legados são históricos, fora da execução padrão; não manter por obrigação. CI mantém build, infraestrutura, scheduler, visual e duelos diferenciais. Não apagar evidência.
4. Core independente de Frida e tempo de animação, mas ordem e granularidade seguem a fila nativa. Preservar laboratório de RE.
5. Visual: pixels, dimensões, orientação, recursos, composição, contadores e duração originais ([meta](docs/architecture/visual-fidelity-goal.md)); assets DAT em runtime, caches permitidos, sem placeholders finais, preservar quadros intermediários.
6. Debug desligado por padrão; F3/botão/menu; controles essenciais não somem. Revisar 800×600 com e sem debug.
7. VISUALS assembly-first: priorizar efeitos ainda Pending no duelo. Confirmar gatilhos, sprites, geometria, sequência e gates pelo assembly; aceitar blending e cores aproximados no Raylib quando visualmente adequados. Refinar pixels depois da cobertura, sem bloquear novas famílias por precisão de cor. [Backlog](RE/docs/research/visual-assembly-first-backlog-2026-11-22.md).
8. **Melhorias ficam para depois da validação.** Evitar generalizações e arquitetura além da fatia necessária.

<a id="espinha-dorsal-a-fila-de-ações-scheduler"></a>

## Contrato da fila de ações

Contrato e evidência: [action-queue.md](docs/architecture/action-queue.md); contexto integral em [ACTIONS](docs/plans/ACTIONS.md#contexto-espinha-dorsal-da-fila).

Estes pontos são o contrato de ACTIONS. Itens que dependem de hipótese estão marcados para confirmação em `A01`.

1. Toda mudança de estado **observável** (comprar, invocar, setar, destruir, mão/campo → cemitério, dano/cura, virar, mudar posição) é um **comando tipado** na fila. Regras não movem cartas entre zonas fora da execução de um comando.
2. **Um comando ativo por vez.** O próximo só é retirado depois que o ativo termina (incluindo o gate visual).
3. **Efeito com vários eventos enfileira um comando por evento**, cada um executado isoladamente (ex.: destruir 3 monstros = 3 comandos de destruição em sequência, cada um visível).
4. **Nenhuma ação é invisível.** Não existe "teletransporte" de estado só para economizar animação; perfis Fast/Instant (`Joey.LookAndFeel`) encurtam a duração, mas **não** mudam a ordem nem a quantidade de comandos.
5. **Continuações:** efeitos que dependem do resultado de um comando, ou de uma escolha do jogador, retomam depois, via nova passagem — sem recursão e sem resolver tudo em um passo.
6. **O gate de apresentação é injetável.** O `Joey.Core` define comandos e espera uma liberação; o `Joey.App` libera quando a animação termina; modo headless/IA vs IA libera na hora. **A mesma sequência de comandos nos dois casos.**
7. **Log de comandos comparável com o trace nativo** (opcode, lado, argumentos), para comparar duelos entre C# e Joey.
8. O estado de jogo muda **na execução** do comando, não no enfileiramento (confirmado para CE/CF/8E; LP pode mudar durante o Update nativo, com comando ainda ativo). A generalização é contrato C#, não prova de todos os handlers; granularidade maior exige justificar que nenhum intermediário observável desaparece. Ver [A01](docs/architecture/action-queue.md).

**Fronteira VISUALS/ACTIONS:** ACTIONS liga a fila e o gate; VISUALS entrega LookAndFeel independente e Draws sem segunda fila. Nem toda Draw corresponde a comando: HUD, hover e persistentes podem atualizar independentemente. Visível não significa bloqueante; CanComplete é consulta; capturar snapshot de remoção antes da execução; evitar emissão dupla. [Detalhes](docs/plans/ACTIONS.md#fronteira-visuals--actions-a03-decisão-do-mantenedor).

## Trilha ACTIONS

### Itens da trilha ACTIONS

- [x] **A01 — Consolidar o contrato do scheduler.** Status: `Concluído`. Contrato publicado em [action-queue.md](docs/architecture/action-queue.md). [Detalhes](docs/plans/ACTIONS.md#a01)
- [x] **A02 — `ActionQueue` e comandos tipados no `Joey.Core`.** Status: `Concluído`. ActionQueue, dez comandos tipados e identidade por ocorrência; migração restante A06/C12. [Detalhes](docs/plans/ACTIONS.md#a02)
- [x] **A03 — Eventos de apresentação tipados ligados à fila.** Status: `Concluído`. Gate por comando e prévia de ativação/invocação; [contrato](docs/architecture/action-presentation.md). [Detalhes](docs/plans/ACTIONS.md#a03)
- [x] **A04 — Console de duelo no `Joey.App`.** Status: `Concluído`. Console App/Lab compartilhado; [contrato](docs/architecture/duel-console.md). [Detalhes](docs/plans/ACTIONS.md#a04)
- [x] **A05 — Trace de comandos comparável.** Status: `Concluído`. Trace comparável compra → invocação → ataque → dano; [contrato](docs/architecture/native-replay-scenarios.md). [Detalhes](docs/plans/ACTIONS.md#a05)
- [ ] **A06 — Quebrar `Duel` em motor + fila.** Status: `Parcial`. Batalha por lista de bloqueio (todas as cartas atacam); Ladybug em batalha pela fila. Próximo: rota de batalha dos 7 FLIPs restantes e efeitos após dano (Drill Bug, Kycoo); coordenar C12. [Detalhes](docs/plans/ACTIONS.md#a06)
- [ ] **A07 — Turno e fases como comandos/estágios da fila.** Status: `Parcial`. Completar turno/fases na fila e correlacionar dispatcher, bits de fase e rótulos. [Detalhes](docs/plans/ACTIONS.md#a07)
- [ ] **A08 — Extrair `Joey.Cards` e definir `EffectContext`.** Status: `Parcial`. Modifiers genéricos por instância (ataque, ATK/DEF, trava de posição, retorno de controle); cartas como dados em Joey.Cards. Próximo: seguir C12 e converter famílias por ID em tabelas de propriedades. [Detalhes](docs/plans/ACTIONS.md#a08)
- [ ] **A10 — API de cartas por classes e passos genéricos.** Status: `Em andamento`. Buscadores (Sangan, Witch) e quatro armadilhas normais como classes; guia em card-api.md. [Detalhes](docs/plans/ACTIONS.md#a10)
- [ ] **A11 — Replays `.ydr` do original como gabarito.** Status: `Em andamento`. Os 8 replays de `scratch/replays/` fecham em Match no `ydr-replay`. No mesmo replay em Classic, turno, fases, ataque, LP, compra/descarte/destruição e reações do Joey seguem o original (totais chainlink −806, jam −1511 updates). Próximo: `0xE6`, reaction10 (código 13, precisa de quadros nativos), IDs especiais e a animação de revelar. [Detalhes](docs/plans/ACTIONS.md#a11)
- [ ] **A09 — Laboratório diferencial de duelos.** Status: `Parcial`. Trace C# registra cálculo de batalha por ocorrência. Comparar atributos nativos e C# em pares explícitos e validar um duelo real equivalente. O original roda no Linux via Proton (mantenedor, 28/11/2026); adaptar o roteiro de captura antes de exigir Windows. [Detalhes](docs/plans/ACTIONS.md#a09)

## Trilha CARDS

> Novos efeitos somente pela fila em Joey.Cards; C12.1 não bloqueia expansão. DAT primeiro, validação diferencial posterior. [Histórico](docs/plans/CARDS.md#histórico-concluído-sem-id)

- [x] **C01 — Taxonomia de efeitos por texto local.** Status: `Concluído`. Taxonomia local concluída: 264 sem efeito, 433 fila/resposta, 72 revisão, duas candidatas triviais. [Detalhes](docs/plans/CARDS.md#c01)
- [ ] **C02 — Lotes triviais por família.** Status: `Pronto`. Selecionar famílias independentes de risco baixo/médio (C18) com produtor na fila. [Detalhes](docs/plans/CARDS.md#c02)
- [ ] **C03 — Monstros de efeito restantes (193 Effect).** Status: `Parcial`. Priorizar gatilhos independentes com comandos disponíveis. Dano de batalha depende de A06/A07. [Detalhes](docs/plans/CARDS.md#c03)
- [ ] **C04 — Equipamentos `P025`.** Status: `Parcial`. Equipamentos P025 completos (C04.7, C04.8); resta migrar fluxos legados de mão (C12). [Detalhes](docs/plans/CARDS.md#c04)
- [ ] **C05 — Curas/danos adicionais em tabelas de efeitos.** Status: `Parcial`. Ampliar efeitos independentes de LP pela triagem C18; dano por armadilha e FLIP depende do gatilho na fila. [Detalhes](docs/plans/CARDS.md#c05)
- [ ] **C06 — Demais armadilhas e janelas de resposta/correntes.** Status: `Em andamento`. Armadilhas, respostas e correntes pela API de classes: janela nativa de eventos (`00597A00`), corrente LIFO com perguntas nativas, magias rápidas como elos e a maior parte das armadilhas e magias com efeito como classes (lista no detalhe). Lote 11/12: Jam Defender, Tailor of the Fickle, Collected Power, Painful Choice, Penguin Knight, trava do Spellbinding Circle; Kunai with Chain completo com a janela de 3 opções; 7 Completed (janela de 2 opções), Magic-Arm Shield e Dark Spirit of the Silent; Light of Intervention, Chain Energy, Dimensionhole, Mask of Dispel, Soul Exchange, Major Riot, Chain Destruction, Big Shield Gardna, Drill Bug, Thunder Dragon (efeito ativado da mão), Destruction Punch, Fairy's Hand Mirror e Dimensional Warrior completas (731/771). Próximo: Ultimate Offering (Normal Summon dentro do efeito), Armored Glass (janela de equipamento); Gust, Driving Snow e Fake Trap aguardam observação nativa. [Detalhes](docs/plans/CARDS.md#c06)
- [ ] **C07 — Gatilhos de cemitério/batalha e refinamento de FLIP.** Status: `Parcial`. Integrar gatilhos já implementados à fila em C12; novos efeitos depois. [Detalhes](docs/plans/CARDS.md#c07)
- [ ] **C08 — Ampliar Morphing Jar #2.** Status: `Pronto`. Fusion/Extra Deck, tokens, controle e seleção >5; depois de C12. [Detalhes](docs/plans/CARDS.md#c08)
- [ ] **C09 — Rituais (`P269`).** Status: `Parcial`. Revisar restrições, interações e efeito próprio de Relinquished após o gate C12.1. Produtores UI/CPU de Ritual já feitos pertencem a C09, não ao C12. [Detalhes](docs/plans/CARDS.md#c09)
- [ ] **C10 — Fusões restantes.** Status: `Pronto`. Confirmar migração das fusões existentes em C12; novos efeitos depois. [Detalhes](docs/plans/CARDS.md#c10)
- [ ] **C11 — Casos emblemáticos.** Status: `Pronto`. Exodia, Relinquished, Destiny Board, Scapegoat e condições especiais; ampliação após C12. [Detalhes](docs/plans/CARDS.md#c11)
- [x] **C12 — Eliminar toda resolução legada de duelo.** Status: `Concluído` (29/11/2026). Nenhuma resolução legada nem segunda fila de regras. Os produtores por catálogo de ID que restam migram para classes em A10. [Detalhes](docs/plans/CARDS.md#c12)
- [x] **C13 — Conferir os 264 Normal com o DAT real.** Status: `Concluído`. 264 Normal validados com DAT real. [Detalhes](docs/plans/CARDS.md#c13)
- [ ] **C14 — Confirmar Sea Serpent `classCode=5` e testar P036 em duelo real.** Status: `Adiado`. Sea Serpent confirmado no DAT; comparação P036 em duelo nativo preservada, sob demanda. [Detalhes](docs/plans/CARDS.md#c14)
- [ ] **C15 — Fatias `Verified`.** Status: `Adiado`. Comparações por família e interações em duelos dirigidos após massa crítica; antecipar divergências materiais. [Detalhes](docs/plans/CARDS.md#c15)
- [ ] **C16 — Seletor de custo de invocação especial por banimento.** Status: `Parcial`. Comparar o seletor do tabuleiro com o original; efeitos pós-invocação restantes depois. Produtores UI/CPU/console já feitos pertencem a C16, não ao C12. [Detalhes](docs/plans/CARDS.md#c16)
- [ ] **C17 — Controle de Dark Necrofear e Prohibition.** Status: `Aguardando evidência`. Dark Necrofear/Prohibition dependem de evidência; não implementar por aproximação. [Detalhes](docs/plans/CARDS.md#c17)

- [ ] **C18 — Triagem de risco por slots de callback e mecânica.** Status: `Parcial`. Aplicar o cruzamento C01 local na revisão semântica por família. [Detalhes](docs/plans/CARDS.md#c18)

## Trilha VISUALS

> Assembly-first; apresentação das ações ligada à fila, sem confundir Draws independentes com comandos. [Histórico](docs/plans/VISUALS.md#histórico-concluído-sem-id). [Cobertura visual](docs/architecture/VISUAL_COVERAGE.md).

- [ ] **V01 — Instrumentação Frida: tabela de cosseno e log de Draw.** Status: `Parcial`. Validar coleta 34 dos blits da espada no Windows e ampliar para as demais famílias. [Detalhes](docs/plans/VISUALS.md#v01)
- [ ] **V02 — Contrato nativo de renderização da carta.** Status: `Parcial`. Fechar lados, rotação, pivô e posição ATK/DEF. [Detalhes](docs/plans/VISUALS.md#v02)
- [ ] **V03 — Sprites originais no lugar de placeholders.** Status: `Parcial`. Validação DAT passa. Investigar os controles transitórios de seleção e descarte. [Detalhes](docs/plans/VISUALS.md#v03)
- [ ] **V04 — Troca de sprite da espada de ataque.** Status: `Parcial`. Comparar pixels e verificar o recorte superior. Correlacionar a sequência inteira com o perfil battle. [Detalhes](docs/plans/VISUALS.md#v04)
- [ ] **V05 — ATK/DEF em monstros no campo.** Status: `Parcial`. Chave e intensidade RGB565 ligadas ao renderer; validar frames pareados e retorno à base. [Detalhes](docs/plans/VISUALS.md#v05)
- [ ] **V06 — LP flutuante por origem do dano/cura.** Status: `Parcial`. Slot do combate comum ligado à fila. Mapear flags do dano especial, integrar hold e comparar gráficos/cadência. [Detalhes](docs/plans/VISUALS.md#v06)
- [ ] **V07 — Aviso de mudança de jogador/turno.** Status: `Parcial`. Texto e giro integrados; alpha do YGA e cor pela perspectiva como no original (V07.3). Próximo: rasterizador `0051EBD0` e compositor. [Detalhes](docs/plans/VISUALS.md#v07)
- [ ] **V08 — Ícones e indicadores sobre cartas (`00419B70`, `0041A070`, `0041A3B0`).** Status: `Parcial`. Banco DAT confirmado; semântica A/B, compositor, integração e validação. [Detalhes](docs/plans/VISUALS.md#v08)
- [ ] **V09 — Cursor `Attack` na Battle Phase.** Status: `Parcial`. Elegibilidade conferida no duelo contra a CPU. Comparar precedência, hotspot e seleção de alvo com o original. [Detalhes](docs/plans/VISUALS.md#v09)
- [ ] **V10 — Cursores `SetAttack`/`SetDefense`.** Status: `Parcial`. Pulso próprio do cliente e hotspots integrados. Validar a escala e as variantes em janela. [Detalhes](docs/plans/VISUALS.md#v10)
- [ ] **V11 — Janela de seleção e fusão (foco de cobertura).** Status: `Parcial`. Chave RGB565 ligada aos fundos; validar capturas pareadas, ambos os lados, scroll e outras famílias. Validar as duas rotas de fusão. [Detalhes](docs/plans/VISUALS.md#v11)
- [ ] **V12 — Indicador de corrente desativada (`004531C0`).** Status: `Parcial`. Jinzo normal/especial ligado à fila; validar captura, demais gatilhos e compositor. [Detalhes](docs/plans/VISUALS.md#v12)
- [x] **V13 — `DebugOverlayEnabled` na UI.** Status: `Concluído`. [Detalhes](docs/plans/VISUALS.md#v13)
- [ ] **V14 — Auditoria visual da Alpha em 800×600.** Status: `Parcial`. Respostas e descarte auditados. Fechar composição da seleção e revisar sobreposição dos controles provisórios. [Detalhes](docs/plans/VISUALS.md#v14)
- [ ] **V15 — Matriz de comparação por elemento visual.** Status: `Parcial`. Comparações pareadas com executável e log V01. [Detalhes](docs/plans/VISUALS.md#v15)
- [ ] **V16 — Demais Draws do inventário.** Status: `Parcial`. Validar a rota de saída após vitória e os gatilhos das demais famílias pendentes. [Detalhes](docs/plans/VISUALS.md#v16)
- [ ] **V17 — Cadência nativa de update/draw e blending.** Status: `Parcial`. Manter como pendências o caminho base 11→4, os recortes lateral e superior e a entrega do buffer no Windows. [Detalhes](docs/plans/VISUALS.md#v17)
- [ ] **V18 — Áudio e vozes.** Status: `Parcial`. Reação local de ativação ligada ao gate de voz. Validar reprodução com Voice.dat e comparar a ordem em execução. [Detalhes](docs/plans/VISUALS.md#v18)
- [ ] **V19 — Fidelidade sistemática das demais telas/efeitos.** Status: `Pronto`. Demais telas e efeitos depois de carta/ATK/DEF. [Detalhes](docs/plans/VISUALS.md#v19)
- [ ] **V20 — Banco coin (00457520).** Status: `Parcial`. Ponte A03 no console lab; ligar produtores reais, verificar reflexão, remap e blend. [Detalhes](docs/plans/VISUALS.md#v20)
- [ ] **V21 — Banco dice (00456B90).** Status: `Parcial`. Graceful Dice aciona o dado em duelo. Coletar comparação do produtor E2 e seguir com Skull Dice e Blind Destruction. [Detalhes](docs/plans/VISUALS.md#v21)
- [ ] **V22 — Remoção break (00450FD0).** Status: `Parcial`. Validar a apresentação do tributo e as exceções, caudas e composição das remoções. [Detalhes](docs/plans/VISUALS.md#v22)
- [ ] **V23 — Corrente (0041F870).** Status: `Parcial`. Indicadores CHAIN LINK seguem a corrente real do Core com o gate nativo; 5 updates por elo confirmados em Proton. Próximo: comparação pixel a pixel. [Detalhes](docs/plans/VISUALS.md#v23)
- [ ] **V24 — Destaque contextual affect (0040E260).** Status: `Parcial`. Affect no duelo para equipamento, campo, aura e restrições modelados; máscara aproximada. Completar contínuos e seletor 58. Viagem Equip em V32. [Detalhes](docs/plans/VISUALS.md#v24)
- [ ] **V25 — Ativação alternativa (00450AD0).** Status: `Parcial`. Cadência 73 observada em replay; produtores específicos de Graverobber/Crush Card identificados. Ligar eventos específicos A03, confirmar gatilhos ao vivo e rotas 72/1E. [Detalhes](docs/plans/VISUALS.md#v25)
- [ ] **V26 — Exclusão (0043DBE0).** Status: `Parcial`. Efeito ligado a BanishCommand aplicado; confirmar transferência real à zona `0x0F` e despacho, variantes e som. [Detalhes](docs/plans/VISUALS.md#v26)
- [ ] **V27 — Layerfont A (00455FF0).** Status: `Parcial`. Compositor e integração em modo nativo. [Detalhes](docs/plans/VISUALS.md#v27)
- [ ] **V28 — Layerfont B (00456360).** Status: `Parcial`. Compositor, dimensões provisórias e integração. [Detalhes](docs/plans/VISUALS.md#v28)
- [ ] **V29 — Ajuda (0045E4A0).** Status: `Parcial`. As 24 mensagens vêm do manifesto; o clique sem ação mostra a mensagem do motivo do Core (`RefusalReason`). Sem produtor: 10, 13–16, 21. Próximo: comparar a precedência com captura nativa. [Detalhes](docs/plans/VISUALS.md#v29)
- [ ] **V30 — Vija / Destiny Board (004584C0).** Status: `Parcial`. Fechar Draw (+4 por Draw; flag final diverge do predicado inclusivo). [Detalhes](docs/plans/VISUALS.md#v30)
- [ ] **V31 — Bust-up de reações do Joey.** Status: `Parcial`. Abertura, resultado e reações do Joey (seletores `00402BE0`/`004030F0`, Set `00403700`, Draw `00416BC0`, voz pelo WAV) no duelo contra a CPU. Próximo: reaction10 (código 13) e IDs especiais. [Detalhes](docs/plans/VISUALS.md#v31)
- [ ] **V32 — Viagem de equipamento (00456740).** Status: `Parcial`. Validar gate/despacho de equipamento (57) e comparar em janela a viagem de transferência e retorno de controle. [Detalhes](docs/plans/VISUALS.md#v32)
- [ ] **V33 — Prompt nativo de ativação (sim/não).** Status: `Parcial`. Caixa sim/não nativa no lugar do painel provisório, conferida em Proton, também nas respostas a invocação/ataque. Próximo: avanços de glifo do GDI e deslizar do cursor. [Detalhes](docs/plans/VISUALS.md#v33)
- [ ] **V34 — HUD de LP e carta em destaque.** Status: `Parcial`. Dígitos e barras de LP pelo `lifepoint.txt`; carta em destaque em (2,74). Próximo: placar de partida, efeitos de dano e transparência dos dígitos. [Detalhes](docs/plans/VISUALS.md#v34)
- [ ] **V35 — Ritmo entre ativação e resolução de uma resposta.** Status: `Parcial`. O brilho da ativação clareia a carta (`00450260`) e segura a fila pelos 20 updates do opcode 72. Próximo: mistura exata e comparação quadro a quadro. [Detalhes](docs/plans/VISUALS.md#v35)
- [ ] **V36 — Contagem e altura das pilhas (0043C980).** Status: `Parcial`. Contagem, sombra, degraus, topo deslocado, pilhas giradas do adversário e embaralhamento como no original. Próximo: comparação de pixels. [Detalhes](docs/plans/VISUALS.md#v36)
- [ ] **V37 — Consulta do cemitério e carta do topo no painel.** Status: `Parcial`. O clique na pilha abre a lista nativa do cemitério em modo consulta; o hover leva a carta ao painel. Próximo: rota nativa do hover da pilha e barra de rolagem original. [Detalhes](docs/plans/VISUALS.md#v37)
- [ ] **V38 — Ordem da destruição em batalha.** Status: `Parcial`. Dano e LP antes da explosão, FLIP e efeitos de dano antes dela, roleta do descarte aleatório, como no original. Próximo: reação do Joey e compra por dano. [Detalhes](docs/plans/VISUALS.md#v38)
- [x] **V39 — Pergunta de ataque direto (dlg 0xDF).** Status: `Concluído no sandbox`. Pergunta de ataque direto (`005A1580`) com a janela sim/não nativa; a CPU declara direto sem pergunta. Falta comparação com o original. [Detalhes](docs/plans/VISUALS.md#v39)
- [x] **V40 — Pilha de cartas banidas.** Status: `Concluído no sandbox`. Pilha de banidas na região 0F com contagem, piscar, realce, lista `excludelist`, animação e som de exclusão. Falta comparação lado a lado. [Detalhes](docs/plans/VISUALS.md#v40)
- [x] **V41 — Cartas com arte de placeholder fora do pool.** Status: `Concluído`. Cartas com a arte de uma ficha sem serem ficha saem do pool (`CardArtwork.WithoutPlaceholders`): 775 cartas, as 771 dos packs mais 4 fichas.
- [ ] **V42 — Janela nativa de posição da invocação especial (dlg 0xF7).** Status: `Parcial`. Janela tipo 6 de posição (`004404E0`) nas invocações especiais que perguntam (passo `SpecialSummonAskingPosition`). Próximo: CPU nativa (`005AE270`/`005AE0A0`), setas do teclado, sobreposição branca exata e comparação. [Detalhes](docs/plans/VISUALS.md#v42)
- [ ] **V43 — Giro e virada de carta assentada no campo.** Status: `Parcial`. Giro e virada pelo Update `00418B60` (8 updates, `card_open.wav`) em toda mudança de posição. Próximo: sprite durante a virada, revelação de defensor em batalha e comparação quadro a quadro. [Detalhes](docs/plans/VISUALS.md#v43)
- [x] **V44 — Janela nativa de cara ou coroa (tipo 7).** Status: `Parcial`. Janela tipo 7 portada (moldura da V33 sem botões, dlg 0x38, duas moedas de `coin_rotate.bmp`, hover/piscar/fecho); Time Wizard já a usa. Próximo: captura Proton para conferir pixels e o lado da cara. [Detalhes](docs/plans/VISUALS.md#v44)
- [ ] **V45 — Escolha pela própria mão e sem destaque de elegíveis.** Status: `Parcial`. Descarte e escolhas da própria mão por clique na carta, sem painel; sem bordas de elegibilidade no campo. Próximo: cursor nativo da escolha e diálogo do prompt. [Detalhes](docs/plans/VISUALS.md#v45)
- [x] **V46 — Pilha do Fusion Deck e consulta.** Status: `Parcial`. Terceira pilha (região 0C, `005DB5D0`) desenhada pelo Draw `0043C980` sem contagem; o clique na própria abre `fusionlist` (modo 1). Próximo: confirmar se a do adversário é consultável e comparar pixels. [Detalhes](docs/plans/VISUALS.md#v46)
- [x] **V47 — Janelas nativas arrastáveis.** Status: `Parcial`. `NativeWindowDrag` (0043E140) no sim/não, posição, moeda e listas nativas: clicar e segurar no corpo, fora dos controles, move a janela; limite de ¼ além da tela; cada janela nasce no meio. Próximo: conferir sob Proton se um clique sobre botão/carta também arrasta, e levar os botões provisórios das listas junto (V48). [Detalhes](docs/plans/VISUALS.md#v47)
- [ ] **V48 — Substituir UI simples do raylib no modo fiel.** Status: `Parcial`. Barra de rolagem nativa das listas portada (`NativeListScrollBar`: setas, trilha, caixa arrastável, repetição após 16 updates); listas com até 5 cartas ficam sem navegação, como no original. Confirmação das listas nativas sem botões (0043AD90): termina na última escolha, clique na escolhida desfaz, botão direito encerra listas "até N", posição pela janela tipo 6. Descarte de fim de turno: janela tipo 8 (00441210) com "Discard from your hand." e um verso mini por descarte pendente, escolha direto na mão (legenda e bolha removidas). Janela de OK (tipo 0) antes das listas de efeito do Cemitério, com a lista no modo de seleção (captura 94). Tributo: sim/não (dlg 0x01/0x02) e escolha no campo sem legenda; equipamento: OK (dlg 0x65) e escolha no campo. Textos de alvo por carta (`00592BB0`, 63 cartas de `00593440`) na janela de OK antes da escolha no campo. Botão direito do OK confirmado sem efeito (`0043F4D0`). Polymerization/Fusion Gate pelo fluxo nativo (`005921C0`): OK 0x5B, lista modo 6, OK 0x5C/0x5D, materiais clicados na mão/campo, botão direito recomeça. Materiais escolhidos levam o marcador vinculado de `fusion.txt` (`004874C0`/`004877F0`). Ordem do original: marcadores se soltam, materiais saem e só então a janela de posição (decisão `SummonPosition` do Core). Tributos: aura de `sacrifice.txt` segura em 128 (`004879A0`), clique repetido ignorado, botão direito repergunta o sim/não, liberada pela invocação (`00487B00`); Draw `004870B0` refeito (aura, brilho, estrelas, sem cópia da carta). Fusion Gate pelo cursor Activate (`005A08F0`, opção 8), sem legenda. Ritual pelo fluxo nativo (`005999D0`): magia ao Cemitério, janela tipo 9 com dlg 0xCF e estrelas (`00441B10`), cada clique legal paga na hora (`005995E0`), depois a posição. Cursor Activate sobre cartas baixadas ativáveis (mesmos predicados do clique). Descartes por efeito na janela tipo 8 (`005BCC70`), Cheerful Coffin com OK 0x29 e sim/não 0x28. Pedidos por carta das escolhas da mão (Chosen One, Yado Karu, Flute, Dust Tornado) pelo texto nativo com OK/sim-não, sem legenda. Elegant Egotist pela lista única mão+deck (OK 0x19, modo 6). Sorteio do Chosen One anunciado (dlg 0x108, passo `Announce`). Textos nativos das escolhas no campo de 13 cartas (`ChooseMonster.Prompt`) e sim/não de Penguin Soldier, Beast of Gilfer e Axe of Despair. Tributo por efeito (`005BCF00`, OK 0xEC) e Set do Dust Tornado (`005BCEE0`, OK 0x2E). Escolha na mão do oponente (Confiscation, Forceful Sentry) como no original: OK 0xF4 e a mão de face no lugar (captura Proton). Escolhas sem texto no original sem legenda; Greenkappa/Tornado Bird (0x71/0xA1) e espíritos elementais (sim/não 0xFA) sem o botão Done. Fissure em empate (OK 0x62). Kunai with Chain (equipar o próprio monstro, +500) e Skull Lair (sim/não 0x10E, contagem pela lista 0xA4, alvo 0x6D) na ordem do original. Oferta do início do turno não trava mais com a fase. Rigras Leever como o original (cada jogador descarta da própria mão). Kunai with Chain contra ataque com a janela de 3 opções (tipo 3, `0043FD20`) para humano e CPU, passo `ChooseOption`. Próximo: listas raylib de banimento fora do fluxo nativo; Unfriendly Amazon sem rotina nativa achada (precisa de captura); setas do teclado na janela de opções. [Detalhes](docs/plans/VISUALS.md#v48)
- [x] **V49 — Look and feel Enhanced: cartas em alta definição.** Status: `Movido para ENHANCEMENTS` (11/12/2026). Ver E1–E4. [Detalhes](docs/plans/VISUALS.md#v49)
- [ ] **V50 — Pedra, papel e tesoura antes do duelo.** Status: `Parcial`. Cena nativa (vtable `005DBB80`, Init `0045E670`, Update `00460640`) entre a abertura do Joey e o duelo contra a CPU: esteiras, caixas com o cursor, mãos, WIN, mão perdedora escurecida, empate repete, First/Second escolhido pelo vencedor (CPU sorteia), música `m_jyank.wav`, `cursor.wav`/`decide.wav`. O resultado vai para `Duel.ChooseFirstPlayer`; a CPU começa quando sai Second. Próximo: captura nativa sob Proton para comparar pixels/tempo; ramo de revanche e gate do warp `0047FC80` (saída: V51). [Detalhes](docs/plans/VISUALS.md#v50)
- [ ] **V51 — Transição do janken para o duelo e escurecimento do Duel Start.** Status: `Parcial`. Confirmado sob Proton: a saída offline `00461080` faz a persiana 0x2A do último quadro do janken para o tabuleiro do duelo (cena parada); o Duel Start liga o dim da cena do duelo (`00486290`/`004246F0`, velocidade 0x20): faixa escura cresce do meio até cobrir a tela, o logo roda só no escuro e, no contador 0x140, o dim sai e o deal começa. Portado (`NativeSceneWipe`, `NativeDuelDim`, `JankenScreen`, `DrawDuelOpening`). Quadros do App conferidos contra as capturas nativas (mesma sequência). Próximo: borda inferior exata da faixa (`004246F0`). [Detalhes](docs/plans/VISUALS.md#v51)
- [ ] **V52 — Transições menu → abertura e abertura → janken.** Status: `Parcial`. Tipos vistos sob Proton, passo 0x10: 0x20 (`00555570`, íris circular do centro, diâmetro (W+H)·nível>>8) ao sair do menu e 0x4B (`00557DE0` → `00558880`, faixas de 16 linhas de cima para baixo, escalonadas) da abertura para o janken. Portado (`NativeSceneWipe`, `SceneTransitionScreen`); a cena nova faz um Update/Draw e espera o fader. Conferido sob Proton (capturas privadas em `scratch/v52-proton/`): íris e faixas iguais, e o primeiro quadro do janken na transição já tem as caixas (não é preto). Próximo: o original sai do submenu Duel Mode (V53), não do menu principal. [Detalhes](docs/plans/VISUALS.md#v52)
- [ ] **V53 — Submenu Duel Mode.** Status: `Pendente`. No original, Duel Mode abre um submenu (Single Duel, Match Duel, uma linha desabilitada, Replay Mode, 2-Player Duel) na mesma tela; a íris 0x20 parte dele. O App vai direto ao duelo. Próximo: ler a cena do menu no assembly (troca de botões, transição entre os dois menus). [Detalhes](docs/plans/VISUALS.md#v53)

## Trilha AI

- [ ] **I01 — Corpus de decisões nativas IA vs IA.** Status: `Pronto`. Capturar estado pré-decisão, escolhas, RNG/contexto e resultado. [Detalhes](docs/plans/AI.md#i01)
- [ ] **I02 — Extrair Joey.AI.** Status: `Pronto`. API legal comum e estado somente leitura, sem fila própria. [Detalhes](docs/plans/AI.md#i02)
- [ ] **I03 — Comparador de decisões.** Status: `Pronto`. Comparar snapshots independentes; medir equivalência, divergências e inconclusivos. [Detalhes](docs/plans/AI.md#i03)
- [ ] **I04 — Validação IA vs IA ponta a ponta.** Status: `Pronto`. Duelos equivalentes, corpus separado de ajuste e validação. [Detalhes](docs/plans/AI.md#i04)
- [ ] **I05 — Battle Phase só para atacar.** Status: `Parcial`. Sem ataque planejado, a CPU encerra o turno da Main Phase 1. Próximo: confirmar no despachante nativo da CPU. [Detalhes](docs/plans/AI.md#i05)

## Trilha ONLINE

> Duelo online com servidor autoritativo (pedido de 04/12/2026), sem informação oculta por ora. WebSocket + JSON, intents tipados e espelho verificado por hash. [Arquitetura](docs/architecture/online-mode.md)

- [x] **O01 — `DuelSnapshot` + `StateHash`.** Status: `Concluído`. Snapshot observável + digest dos campos privados; hash igual entre processos em 30 duelos reais. [Detalhes](docs/plans/ONLINE.md#o01)
- [x] **O02 — Protocolo + `MatchSession` em processo.** Status: `Concluído`. `Joey.Online`; CPU joga por intents; 60/60 partidas reais pelo protocolo iguais ao duelo direto. [Detalhes](docs/plans/ONLINE.md#o02)
- [x] **O03 — `Joey.Server` WebSocket + lobby.** Status: `Concluído`. Handshake, salas, W.O. por desconexão; 10 partidas reais entre processos sem divergência. [Detalhes](docs/plans/ONLINE.md#o03)
- [ ] **O04 — Cliente online no App.** Status: `Parcial` (10/12/2026). O App joga online por argumentos (`--online= --name= --room= --deck=`), espelho verificado por hash, em qualquer assento. Validado em Xvfb (16 App × bot, 4 App × App com espectador). Próximo: o mantenedor jogar com cliques humanos contra o `online-bot`; item de menu depois. [Detalhes](docs/plans/ONLINE.md#o04)
- [ ] **O05 — Resync, reconexão e desconexão.** Status: `Parcial`. Tempo de jogada de 5 min no `appsettings.json` (quem estoura perde). Log legível por partida em `match-logs/`. Falta resync e retomada. [Detalhes](docs/plans/ONLINE.md#o05)
- [ ] **O06 — CPU com persona como participante de rede.** Status: `Parcial` (rede feita: `persona` no `join`/assentos, `online-bot --persona`; faltam bustos). Joey, Kaiba e Yugi com a mesma IA; CPU de qualquer lado, CPU × CPU. [Detalhes](docs/plans/ONLINE.md#o06)
- [ ] **O07 — Bustos decididos pelo servidor.** Status: `Bloqueado por O04`. Reações por persona, sorteadas no servidor, iguais para jogadores e espectadores. [Detalhes](docs/plans/ONLINE.md#o07)
- [ ] **O08 — Assistir partidas.** Status: `Parcial` (servidor e espectador headless `online-watch` feitos; falta a tela, após O04). `watch` com log completo da partida; lado de vista livre. [Detalhes](docs/plans/ONLINE.md#o08)

## Trilha ENHANCEMENTS

> Melhorias opt-in (`--enhanced`), fora da fidelidade nativa por definição; o Classic não muda. Criada em 11/12/2026 a partir do V49. [Detalhes](docs/plans/ENHANCEMENTS.md)

- [x] **E1 — Assembly Enhanced e canvas escalado.** Status: `Concluído`. `Joey.LookAndFeel.Enhanced` por herança; canvas 800k×600k com `Camera2D`; Fast por padrão; `--window-scale`. [Detalhes](docs/plans/ENHANCEMENTS.md#e1)
- [x] **E2 — Cartas em alta definição.** Status: `Concluído`. Frame em código com dados do DAT e arte quadrada do ygoprodeck (`hd-art map/fetch`, 1109/1110, arte mais antiga); faltam efeitos que ainda usam a miniatura DAT. [Detalhes](docs/plans/ENHANCEMENTS.md#e2)
- [x] **E3 — Sprites de `data/` com precedência sobre o data.dat.** Status: `Concluído`. `ResourceOverlay` no `Archive.Read`, `--data-overlay`. [Detalhes](docs/plans/ENHANCEMENTS.md#e3)
- [x] **E4 — Sprites ampliados e pipeline reproduzível.** Status: `Concluído`. PNG 2×–4× na geometria nativa; `tools/upscale/` (sh/ps1, Real-ESRGAN fixado); YGA e `AffectTexture` fora; ps1 não executado. [Detalhes](docs/plans/ENHANCEMENTS.md#e4)

## Arquitetura-alvo (propostas, não funcionalidades já existentes)

- **Fila de ações** no `Joey.Core` (ACTIONS `A02`): comandos tipados, um ativo por vez, gate de apresentação injetável.
- **Cálculo de atributos efetivos** a partir do estado: bases, magia de campo, equipamento, efeitos contínuos e temporários. Evitar aplicar bônus permanentes ao valor base.
- **Efeitos declarativos simples** para dano/cura, compra/descarte, busca, destruição, retorno e mudanças de posição — emitindo comandos.
- **Eventos de duelo/janelas de resposta** (futuros): summon, flip, ataque, dano, destruição, cemitério e transição de fase. Separar gatilho, condição, custo, alvo e resolução.
- **Eventos de apresentação** (A03): `Joey.Core` emite consequências de estado como comandos; `Joey.App` anima sem alterar a regra.
- **Console de duelo** (A04): ponto único para spawnar/mover cartas e testar efeitos, usando as mesmas interfaces das cartas.
- **Testes diferenciais por duelo**: decisões legais, decks/ordem inicial, RNG, trace e checkpoints; fixtures sintéticas para infraestrutura.
- **Horizonte de extensão** (pedido do mantenedor em 04/12; refatoração futura, nada implementado):
  - apresentação sobrescrevível por herança, com uma base por pasta do LookAndFeel;
  - Core funcional `Next(estado, comando)`;
  - modo online com participantes local/CPU/replay/remoto que produzem os mesmos comandos.
  [Proposta](docs/architecture/extension-horizon.md); online detalhado em [online-mode.md](docs/architecture/online-mode.md) (trilha ONLINE)

## Como validar com pouco atrito

### Teste local rápido de desenvolvimento

```powershell
dotnet build YugiRE.sln
dotnet run --project src/tests/Joey.Tests
```

### Tocar um replay `.ydr` do original no App

```bash
dotnet run --project src/Joey.App -- ../passion/data.dat --replay-timing=scratch/replays/jam.ydr --timing-out=scratch/replay-timing.json
```

Visto do lado 1, como o Replay Mode do original; grava o tempo por comando no JSON. Sem janela (Xvfb): `RE/scripts/app_replay_timing.sh X.ydr out.json`; comparação: `RE/scripts/replay_timing_compare.py`.

### Fumaça local de duelos (Linux/Windows, DAT local)

```bash
RE/scripts/duel_smoke.sh 1 60   # CPU vs CPU sem janela; falha se algum duelo abortar
```

A captura nativa usa padrão `deck0_deck1_HHMMSSffffff-YYYYMMDD_v2.jsonl` (horário local, microssegundos para unicidade). `v2` se refere ao `metadata.formatVersion` do envelope JSONL, **não** às versões internas dos schemas de observação. O PID continua em `metadata.processId`. Capturas antigas mantêm seus nomes válidos.

Use `Joey.Lab summarize` ou ferramentas `yugilab` somente quando houver uma pergunta; não exigir uma campanha de captura antes de implementar uma carta simples.

## Evidência nativa e colaboração

- Captura nativa, SQLite compartilhado e roteiros pendentes: [evidência nativa e roteiros](docs/agents/native-evidence-and-scripts.md#evidência-compartilhada--actions-cards-visuals-e-ai).
- Um escritor por vez na main; paralelismo só excepcional: [autonomia e Git](docs/agents/autonomy-and-git.md#colaboração).
