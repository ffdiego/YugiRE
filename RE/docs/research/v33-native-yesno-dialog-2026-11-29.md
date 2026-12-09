# V33 — caixa nativa de sim/não (29/11/2026)

**Alvo:** `joey_pc.exe`, SHA256 `db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de`.
Endereços são VAs (base `00400000`). **Fontes:**

- Análise estática: Ghidra 12.2 headless via `scripts/run-archive-query.sh`. Os relatórios locais `docs/evidence/v33-*.txt` não são versionados, como no P002, e são reproduzíveis com os mesmos VAs.
- Recursos DAT: `j\duel\dialog\dialog.txt` e `button_e.txt`.
- Capturas Proton: roteiro [81](../../scripts/regression/README.md#81--v33-caixa-nativa-de-simnão-em-proton), com 45 Draws por execução e PNGs a 800×600 em `scratch/`, que não são versionados.

## Construção e despacho

O despachante `005BF9C0` só é chamado pelo construtor de prompt humano `0040BE00`. A demonstração CPU × CPU nunca o alcança. O caso 1 constrói `0043F740`, cuja vtable final é `005DAD68`. A classe base usa o layout `duel/dialog/dialog.txt` e é centrada em (525, 300): `DAT_005DB570` e 300 em `00487E70`. Os dois botões (`0043E2D0`, vtable `005DACC4`) usam `duel/dialog/button_?.txt`, com `e` para o Joey inglês.

| Slot | Função | Papel |
| --- | --- | --- |
| +08 | `0043FB80` | Update: teclas, clique Yes→1 / No→0, pendente em +19h |
| +0C | `0043FCE0` | Draw: base `00488100`; botões só com contador 0 |
| +14 | `0043E140` | arrastar a janela com o mouse (limitado à tela) |
| +1C | `0043FB60` | fechar quando as duas animações de botão chegam a 0 |
| +20 | `0043FAF0` | entrada; cancelamento (0x14) chama `0043E0A0(0)` |
| +24 | `0043FAA0` | ao assentar, desliza o cursor para o "yes" (`0047FCB0`) |
| +30/+34 | `00488350` / `004884C0` | quadro estático / quadro em transição |

## Geometria (assembly confirmado e captura)

- Altura `+30h` = altura do texto + 0x0C + 0x28 (com botões), arredondada para par (`00488140`). Uma linha dá 74 e duas linhas dão 96, nos dois casos capturados. A largura `+2Ch` é a largura da base menos 2×16, ou seja 380. O texto quebra em 372 px.
- O `dial_base.bmp` é recortado na altura H+36 e desenhado em (cx − w/2, topo − 36). O `dial_bott.bmp` é desenhado em (cx − w/2, base − 22). Os valores vêm do `dialog.txt` (`016036`: X=16, Y=36; e `22`). Os dois BMPs usam chave verde. O primeiro quadro assentado mostra a base em (319, 227), igual à captura.
- O bitmap de texto fica em (cx − largura do bloco / 2, topo + 6) (`00488080`).
- O centro de cada botão é (cx + X, cy + H/2 + Y), com X/Y nas entradas id×4 e id×4+1 do `button_e.txt`: "yes" (−64, −19), "no" (64, −22). A captura confirma (461, 318) e (589, 315).
- Faces (`0043E9C0`): normal = `*_out`, foco e pressionado = `*_over`. O círculo `y_n_cir1..4` é desenhado no quadro 0x11 + min((0xE0 − c)/32, 3), deslocado em X pela entrada id×4+2 (−10).

## Linha do tempo (assembly e captura, idêntica em três execuções)

- O Update precede o Draw, então o primeiro Draw tem contador 224. A abertura vai de 224 a 32 (7 Draws) e assenta no oitavo. O deslocamento vertical exato vem de `004884C0`: queda linear a partir de −600 e um salto em cosseno de 32 px. Os Draws de 192, 160, 96, 64 e 32 posicionam a base em −73, 77, 204, 195 e 204.
- O clique arma +2Ch = 0x100 no botão. O Draw do botão consome 0x20 por vez, em 8 Draws (256 a 32). Só então `0043E0A0` grava a resposta (`005BFCC0`) e o fechamento começa em −1.
- O fechamento vai de −1 a −225 (8 Draws) subindo em cosseno, e o objeto desativa abaixo de −0xFF. Durante a transição só a moldura vazia é desenhada.
- O cancelamento com o botão direito fecha no **soltar**, sem animar o botão "no", com resposta 0. Como a entrada é lida antes do Update do mesmo quadro, o primeiro Draw de fechamento já é −33.
- O texto aparece um token por Update com contador 0 (`004880E0` → objeto de texto +10h(1)), começando no Update que assenta a caixa. Os tokens terminam em espaço ou depois de hífen ("Quick-" e depois "play").
- Não há som: `0044EF40` ignora os códigos 0, 1 e 2 que a caixa envia.

## Texto e cores

`005BF590` troca `@n` pela entrada n da tabela `005DD9AC` (`@0` = `</FONT>`, `@1` = `#ffffff`, `@2` = `#8cffd8`, `@3` = `#fa8fe2`, `@4` = `#ff00ff`, `@5` = `#00ff00`, `@6` = `#ffff00`, `@7` = `#3560dc`, `@8` = `#000000`, `@9` = `#808080`) e `\n` por `<BR>`. Pela captura do dlg 0xCC pelo caminho real (`FUN_005BF800`), `@2` aparece como (140, 255, 222), que é `#8cffd8` na superfície RGB565. Então a ordem dos bytes está confirmada. O texto sem tag é branco. A fonte é `0040F650(1)`, Arial no locale inglês, com 18 px. Os glifos saem em negrito e sem antialiasing. As linhas ficam alinhadas à esquerda dentro do bloco centralizado.

## Implementação C#

- `Joey.LookAndFeel/Dialogs/NativeYesNoDialog.cs`: contadores, faces, círculo e geometria.
- `NativeDialogText.cs`: tags, paleta, quebra de linha e revelação por token.
- `Joey.App/Dialogs/EffectDecisionScreen.cs` substitui o painel provisório pelas três perguntas: 0xFA opcional, 0xCC de ativação e 0x48 de pagar LP.
- A resposta vai para o Core quando o fechamento começa, como em `0043E0A0`. O fechamento continua desenhando depois que a decisão sai da fila.
- Sem os recursos do DAT, o painel antigo fica como fallback de diagnóstico.

## Janelas de resposta (invocação e ataque)

O `0040BE00` monta o texto do evento (dlg 0xA9–0xCB), `\n` e dlg 0xCC na mesma caixa tipo 1. A quebra forçada vira `<BR>` no `005BF590`. O App usa 0xA9–0xAC para Normal e Flip Summon. Para a declaração de ataque usa 0xB6/0xB7, o que ainda é inferência.

Comportamento observado pelo mantenedor no original:

- Depois do "yes", nada fica destacado nem em foco. O jogador clica na carta baixada, sem lista.
- O botão direito nesse estado reabre a pergunta, com a animação de queda.
- Com a caixa aberta, o botão direito continua respondendo "no".

## Limitações

- **Fonte:** o Proton usa uma Arial com as métricas da Liberation. Com a mesma altura de maiúscula (12 px), os avanços do GDI saem cerca de 5% mais largos que os do raylib, que trunca os avanços sem hinting. A paridade horizontal do texto continua pendente, e a quebra de nomes longos pode divergir.
- O deslizar do cursor até o "yes" ao assentar (`0047FCB0`, gate `+1068h`) não está implementado.
- O hover usa o retângulo do sprite. O original testa o pixel da máscara (`0043E5F0` +6Ch).
- Setas e Enter: o Enter pressiona o botão em foco, ou o "yes" se nenhum estiver em foco. O movimento do cursor por teclado (códigos 3/4) e o arrasto da janela ficam pendentes.
- A contagem exata de Updates por token com tags de cor (0xCC mostrou 7 tokens em 8 Updates) não foi isolada.
