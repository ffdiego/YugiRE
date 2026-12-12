# ENHANCEMENTS — histórico dos itens

Relatos de fatia da trilha [ENHANCEMENTS](../ENHANCEMENTS.md). O estado atual de cada item fica lá. Os relatos abaixo foram escritos como V49 (trilha VISUALS) e movidos para cá quando a trilha foi criada (11/12/2026).

<a id="e1"></a>

### 11/12/2026 — E1/E2 — assembly Enhanced, canvas escalado e cartas HD

Novo assembly `Joey.LookAndFeel.Enhanced` (referencia LookAndFeel, Core e Raylib-cs) com `EnhancedLookAndFeel` e
`CardFaceRenderer`; App: `--enhanced`, `--hd-art=DIR`, `--window-scale=N` e `--hd-card-review=OUT.png
[--hd-card-ids=...]` (folha de faces, sem tela). `Joey.Tools hd-art map/fetch`; `MonsterSubtypeCatalog` passou a
público para o Enhanced. Download: 1097 passcodes distintos, 0 falhas (118 MB no cache local). Validação: build Release
da solução, 51528 checks C# (5 novos em `HdCardFaceChecks`: normalização de nomes, mapa embutido, queda para a arte DAT,
decodificação de um Warrior de Efeito e de uma Equip), `--check-console-startup`; sob Xvfb a folha de revisão (13
famílias: Normal, Efeito, Fusão, Ritual, Magias normal/Equip/Campo/Contínua/Rápida/Ritual, Armadilhas normal/Contínua/
Contador) e um duelo a 2× (mão HD, tabuleiro e HUD intactos). Sem comparação de pixels do Classic antes/depois: o
caminho Classic não cria câmera nem renderer e mantém o canvas 800×600 com filtro point (inspeção de código).

<a id="e2"></a>

### 11/12/2026 — E2/E1 — arte mais antiga e Fast por padrão

O mantenedor notou Dark Magician e Red-Eyes com arte diferente. Causa: no `cardinfo.php?misc=yes` o `id` de 15 cartas é
uma arte alternativa (Dark Magician 46986420 em vez de 46986414). `hd-art map` agora lê o passcode canônico do banco
simples (primeira impressão = arte mais antiga) e o `misc` só para nomes beta; o mapa lista todas as variantes e o
`fetch` baixa todas (80 novas, 1177 no total, 0 falhas), referenciando só a canônica. 8 cartas trocaram de arte
(Dark Magician ×3, Red-Eyes, Flame Swordsman ×2, Blue-Eyes Ultimate, Parasite Paracide), conferidas na folha de revisão.
`EnhancedLookAndFeel` passa a Speed 2 (Fast) e tem precedência sobre os perfis de tempo (respeita `--mute-joey`, avisa
que ignora `--instant`); `--check-console-startup` cobre os casos. Validação: build Release, 51528 checks,
console OK. Replay Classic `chainlink-replay.ydr` pelo harness do App (antes desta troca): Match, 143 comandos.

<a id="e3"></a>

### 11/12/2026 — E3 — sprites de data/ com precedência sobre o data.dat

`ResourceOverlay` (Core) ligado ao `Archive.Read`; `EnhancedLookAndFeel.SpriteOverlayDirectory`/`OverridesResource`/
`CreateResourceOverlay` (virtuais; padrão `data`, `.bmp`/`.yga`); App: `--data-overlay=DIR`, relatório na partida.
`/data/` no `.gitignore`. Validação: 51530 checks (2 novos: troca de sprite por caminho sem caixa, manifesto e caminho
novo ignorados, leitura pausada), console OK; sob Xvfb a 2×, `fie_normal.bmp` extraído, alterado e posto no overlay
substituiu o tabuleiro no duelo ("1 sprite(s) ... replace data.dat entries").

<a id="e4"></a>

### 11/12/2026 — E4 — sprites ampliados e pipeline reproduzível

`HighResolutionSprite` (Enhanced: fator, sangria, alpha nativo reamostrado), `ResourceOverlay.HighResolutionPathFor`,
`DatGraphics.UploadHighResolution` (dimensões nativas no `Texture2D`, mipmaps, trilinear) e
`--export-upscale-input=DIR --sprite-prefix=P` (sem janela; 419 sprites de `j/duel`, 0 falhas).
`tools/upscale/upscale_sprites.sh` + `pinned.env` (Real-ESRGAN ncnn Vulkan v0.2.5.0, SHA-256 e5aa6eb1…0c96) +
`sprites.conf`. Primeiro uso: tabuleiro `fie_normal` 4× (`realesrgan-x4plus`, 2280×2400) e `j/duel/life/` 2×
(anime, 18 sprites); 1 min 29 s numa Intel ADL-N. Duas execuções independentes: mesmos SHA-256 nos 19 arquivos.
Sob Xvfb a 2×: HUD de LP com bordas limpas e sem halo verde, mesma geometria; o modelo geral alisa demais o granulado
da pedra do tabuleiro (escolha estética em aberto). Validação: build Release, 51535 checks (5 novos).

### 11/12/2026 — E4 — upscale no Windows

`tools/upscale/upscale_sprites.ps1` (Windows PowerShell 5.1 / PowerShell 7): mesmo pipeline, `pinned.env`,
`sprites.conf` e manifesto do `upscale_sprites.sh`, com o build Windows da mesma versão do Real-ESRGAN. O hash desse
zip é fixado no primeiro uso (o script baixa, mostra o SHA-256 e para até `ESRGAN_WINDOWS_SHA256` ser preenchido);
nada foi baixado nesta máquina, a pedido do mantenedor. Não executado: sem PowerShell aqui, o primeiro uso no Windows
é o teste.

### 11/12/2026 — Criação da trilha

A pedido do mantenedor, o V49 virou a trilha ENHANCEMENTS, só com o que já estava feito: E1 (assembly e canvas), E2 (cartas HD), E3 (overlay de `data/`) e E4 (sprites ampliados e pipeline). O V49 continua na VISUALS como ponteiro, sem renumeração.
