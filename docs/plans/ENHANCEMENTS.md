# ENHANCEMENTS — look and feel Enhanced

**Objetivo:** melhorias opt-in de apresentação (`--enhanced`). Por definição ficam **fora da fidelidade nativa**: nunca são o padrão e o Classic não muda. A ordem dos comandos e o resultado lógico são os mesmos; só mudam os recursos, a resolução e a velocidade de apresentação.

O assembly `Joey.LookAndFeel.Enhanced` sobrescreve, por herança, os recursos do look and feel original. A trilha foi criada em 11/12/2026, a pedido do mantenedor, a partir do V49 da trilha VISUALS, que agora só aponta para cá. O histórico das fatias fica em [history/ENHANCEMENTS.md](history/ENHANCEMENTS.md).

Decisões do mantenedor (11/12/2026):
- canvas escalado, não overlay;
- o Enhanced referencia Raylib;
- atributo e tipo do frame são decodificados do DAT, não do JSON do ygoprodeck.

## E1

<a id="e1"></a>

**Assembly Enhanced e canvas escalado.**

`EnhancedLookAndFeel : DuelLookAndFeel` tem `Name` "Enhanced" e `Speed` 2 (Fast por padrão, pedido do mantenedor). `MaxCanvasScale`, `ArtworkDirectory`, `SpriteOverlayDirectory`, `OverridesResource`, `CreateResourceOverlay` e `CreateCardFaces` são virtuais.

No App:
- `--enhanced` tem precedência sobre `--fast`, `--instant` e `--mute-joey`: respeita o mute e avisa que ignora `--instant`;
- `--window-scale=N` escala a janela;
- o canvas passa a 800k×600k, onde k é a escala da janela, até 4, com `Camera2D`;
- coordenadas lógicas, mouse e assets DAT (filtro point) não mudam;
- a tesoura passa por `BeginLogicalScissor`;
- `--check-console-startup` cobre o tipo, os 60 ups, a precedência e o mute.

O caminho Classic não cria câmera nem renderer.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e1)

## E2

<a id="e2"></a>

**Cartas em alta definição: frame em código e arte do ygoprodeck.**

`CardFaceRenderer` desenha o frame da carta. Cada etapa é virtual:
- frame;
- nome;
- atributo (kanji);
- estrelas;
- linha de Magia/Armadilha com o ícone do subtipo;
- arte (cover-fit);
- caixa de texto, com ajuste de fonte e ATK/DEF.

Os dados vêm só do DAT. `CardFaceModel` usa:
- a classe (tipo e `NativeDetailPanel.TypeLine`);
- o subtipo, nos bits 17-19;
- o atributo, nos bits 29-31 (00402650);
- nível, ATK/DEF e texto;
- `monster-subtypes.json`, para Normal, Efeito, Fusão e Ritual.

"Token" no nome dá o frame de ficha.

Cada face é composta uma vez:
- numa textura 472×688 com mipmaps;
- fora do passe do canvas (`ComposePending` antes de `BeginTextureMode`, orçamento de 8 ms);
- com cache LRU de 160 faces.

A face HD aparece na mão, no campo, no painel de detalhe, na lista de cartas e na viagem de invocação. Sem arte HD, a carta mostra a imagem DAT. Fontes só do sistema: Liberation, Times ou Arial; o kanji do atributo usa uma fonte japonesa do sistema ou, na falta dela, o nome em inglês.

Arte, pela ferramenta `Joey.Tools hd-art`:
- `hd-art map` casa os nomes do DAT com o `cardinfo.php` e grava `docs/cards/hd-art-passcodes.json`;
  - o `?misc=yes` só fornece os nomes beta;
  - 1109 de 1110 cartas mapeadas, com 21 correções manuais em `hd-art-overrides.json`.
- A face usa o passcode canônico, que é a primeira impressão e a arte mais antiga. Todas as variantes estão no mapa e no cache (1177 imagens).
- `hd-art fetch` baixa `cards_cropped/<passcode>.jpg` para `<LocalApplicationData>/YugiRE/hd-art`, a no máximo 10 req/s; o cache nunca é versionado.
- `--hd-art=DIR` troca o cache.
- `--hd-card-review=OUT.png [--hd-card-ids=...]` gera uma folha de revisão sem abrir tela.

Limitações:
- Alguns efeitos ainda desenham a miniatura DAT: pose de campo, quebra, banimento, equipamento, fusão, lista de seleção e banco aleatório.
- Os IDs alternativos do Joey (+2000, 1210) usam a arte mais antiga.
- 1903 "Glory of the King's Hand" fica sem arte HD.
- Os ícones e rótulos dos tipos de Magia/Armadilha não foram conferidos contra cartas reais.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e2)

## E3

<a id="e3"></a>

**Sprites de `data/` com precedência sobre o data.dat.**

`ResourceOverlay` (Core) está ligado ao `Archive.Read`. Com `--enhanced`, o diretório `data/` vale sobre as entradas `.bmp`/`.yga` do data.dat que tenham o mesmo caminho, sem diferenciar caixa:
- `data/` fica no diretório de trabalho; `--data-overlay=DIR` troca o diretório;
- o arquivo é a entrada decodificada, como `Joey.Tools dat extract` grava, então as chaves de cor, as intensidades e o decodificador YGA nativos continuam valendo;
- manifestos e caminhos que não existem no DAT não são trocados.

Na partida, o App lista os sprites trocados e avisa quando um BMP tem tamanho diferente do original; ele é desenhado no próprio tamanho. `/data/` está no `.gitignore`.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e3)

## E4

<a id="e4"></a>

**Sprites ampliados na geometria nativa e pipeline reproduzível.**

Um PNG no caminho de um BMP do overlay troca a textura quando é um múltiplo uniforme inteiro ≥ 2 do original (±1 px):
- O `Texture2D` informa as dimensões nativas. Como o raylib normaliza o UV por Width/Height, retângulos, células de atlas e vértices continuam nativos e só a densidade de texels cresce.
- O alpha é a máscara nativa reamostrada (bilinear), salvo se o PNG tiver alpha próprio.
- A intensidade dos números de campo é reaplicada.
- Mipmaps com filtro trilinear.
- As máscaras de clique continuam nativas.

Pipeline em `tools/upscale/` (ver o [README](../../tools/upscale/README.md)):
- `upscale_sprites.sh` (Linux) e `upscale_sprites.ps1` (Windows);
- Real-ESRGAN ncnn Vulkan v0.2.5.0 fixado por SHA-256; o hash do zip Windows é fixado no primeiro uso;
- a entrada é exportada pelo próprio App (`--export-upscale-input=DIR --sprite-prefix=P`), com as regras de transparência do jogo e sangria das bordas;
- regras por sprite em `sprites.conf`;
- 4× uma vez por modelo, depois redução Lanczos ao múltiplo exato;
- manifesto com hashes. Duas execuções deram hashes iguais.

Limitações:
- YGA ampliados (animações empacotadas) e texturas compostas em tempo de execução (`AffectTexture`) não são cobertos.
- O `realesrgan-x4plus` alisa demais o granulado da pedra do tabuleiro; a escolha estética está em aberto.
- O script `.ps1` ainda não foi executado.

Status: `Concluído` (11/12/2026). [Relato](history/ENHANCEMENTS.md#e4)
