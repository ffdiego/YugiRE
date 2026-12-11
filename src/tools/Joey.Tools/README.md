# Joey.Tools

Utilitários de linha de comando para o YugiRE (.NET 10, Windows/Linux).
Não precisam do jogo em execução, Raylib, Ghidra ou Frida.
Execute a partir da raiz do repositório.

## DAT

```sh
dotnet run --project src/tools/Joey.Tools -- --help
# Listar todos os recursos (tamanho descomprimido, tamanho armazenado, caminho):
dotnet run --project src/tools/Joey.Tools -- dat list ../passion/data.dat
# Listar somente BMPs em uma pasta recursivamente:
dotnet run --project src/tools/Joey.Tools -- dat list ../passion/data.dat --folder j/duel --ext bmp
# Extrair pelo nome completo:
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/data.dat --name j/duel/field/fie_normal.bmp
# Pelo nome do arquivo (todos os caminhos que correspondem):
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/data.dat --name title_1_e.bmp
# Toda uma pasta (inclui subpastas):
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/data.dat --folder j/title
# Todos os BMPs do duelo:
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/data.dat --folder j/duel --ext bmp
# Busca por trecho do caminho:
dotnet run --project src/tools/Joey.Tools -- dat list ../passion/data.dat --match fie_
# Todo o arquivo (incluindo binários, áudio e YGA):
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/data.dat --all
# Voice.dat: escolha um destino próprio para outro lote:
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/Voice.dat --ext wav --output scratch/voices
```

Os filtros são combinados por AND, sem distinção de maiúsculas/minúsculas.
Aceitam barras normais ou invertidas; prefira barras normais no shell.
`--name` é exato: se for só o nome base, seleciona todos os recursos com
esse nome; se tiver diretórios, seleciona o caminho interno completo.
`--folder` respeita fronteiras de pasta. `--match` procura uma substring.
`list` sem filtros lista tudo. `extract` exige filtros ou `--all` explícito.

Por padrão os resultados ficam em `scratch/dat-extracted/<nome-do-DAT-sem-extensão>/`,
por exemplo `scratch/dat-extracted/data/j/duel/field/fie_normal.bmp`.
O caminho interno e os bytes dos recursos são preservados após a descompressão
LZSS do arquivo. Não modifica o DAT, não converte YGA em PNG nem aplica máscaras
ou color keys de renderização. Limite de 256 MiB por recurso armazenado sem
compressão; recursos comprimidos conservam o limite de 16 MiB do Archive.
A ferramenta rejeita caminhos perigosos, links/reparse points existentes no
destino e colisões; nunca sobrescreve arquivos. Se quiser repetir uma extração,
use outro `--output` ou remova os resultados antigos manualmente.
Se ocorrer erro de leitura/escrita durante a extração, arquivos anteriores do
lote podem permanecer; não é uma operação transacional. Use diretório local
privado, não modificado simultaneamente por outro processo.

Para testes HD, comece por `j/title/title_1_e.bmp`,
`j/list/list_bg.bmp`, `j/duel/field/fie_normal.bmp` e
`j/duel/detail/detail.bmp`. Não versione recursos originais ou processados;
`scratch/` é ignorado pelo Git.

Leitura do DAT compartilhada com [Joey.Core/Data/Archive.cs](../../Joey.Core/Data/Archive.cs).
Testes sintéticos no runner Joey.Tests, sem precisar de um DAT proprietário.

## Decks (.ydc)

```sh
# Spec: [main]/[fusion]/[side]; lines "3 Card Name", "Name x2" or "#resourceID"; order in [main] is kept.
python3 RE/scripts/extract_joey_banlist.py --exe ../passion/joey_pc.exe --output scratch/joey-banlist.json
dotnet run --project src/tools/Joey.Tools -- deck build spec.txt ../passion/data.dat --output scratch/my.ydc \
    --pad "Gemini Elf" --limits scratch/joey-banlist.json
dotnet run --project src/tools/Joey.Tools -- deck show scratch/my.ydc ../passion/data.dat
dotnet run --project src/tools/Joey.Tools -- deck find ../passion/data.dat sangan
# Demo duel with your decks; --deck-ordered = file order is draw order (first 5 = opening hand):
dotnet run --project src/Joey.App -- --deck=scratch/my.ydc --deck-1=scratch/other.ydc --deck-ordered
```

Limits come from the candidate native table (RE/docs/research/joey-native-banlist.md, not Verified): over-limit
cards are reported, `--strict` fails. The 8-byte header is copied (default or `--header-from`); whether the
original game's deck editor accepts a generated header is not yet validated.

## Arte HD (look and feel Enhanced)

O `--enhanced` do App desenha o frame da carta em código e usa só a arte quadrada do ygoprodeck, em cache local
(nunca versionado). O mapa DAT → passcode já está em `docs/cards/hd-art-passcodes.json`; para baixar as imagens:

```sh
dotnet run --project src/tools/Joey.Tools -- hd-art fetch
# Regenerar o mapa (após baixar o banco uma vez):
curl -o scratch/cardinfo.json "https://db.ygoprodeck.com/api/v7/cardinfo.php"
curl -o scratch/cardinfo-misc.json "https://db.ygoprodeck.com/api/v7/cardinfo.php?misc=yes"
dotnet run --project src/tools/Joey.Tools -- hd-art map ../passion/data.dat scratch/cardinfo.json scratch/cardinfo-misc.json
# Jogar:
dotnet run --project src/Joey.App -- ../passion/data.dat --enhanced
```

No `--enhanced`, sprites em `data/` (ou `--data-overlay=DIR`) com o mesmo caminho de uma entrada BMP/YGA do DAT têm
precedência. Extraia, edite e coloque no mesmo caminho:

```sh
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/data.dat --name j/duel/field/fie_normal.bmp --output data
```

Correções de nomes que não casam ficam em `docs/cards/hd-art-overrides.json` (ID de recurso → passcode).
