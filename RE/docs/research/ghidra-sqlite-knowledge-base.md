# Base SQLite de engenharia reversa — Joey

A ferramenta indexa **todo o programa já analisado no projeto Ghidra** e decompila
as funções por lotes. Não executa o EXE. A indexação é somente leitura e fixa o
SHA256 do `joey_pc.exe`. Os artefatos ficam exclusivamente em `scratch/`.

## Como gerar no Fedora

Na raiz de `~/prj/joeyre/yugire`:

```bash
git pull --ff-only

# 1. Criar um SQLite com todas as funções, chamadas/referências,
#    strings/símbolos/pointers reconhecidos e o catálogo de callbacks:
python3 scripts/build_ghidra_db.py --index-only

# 2. Testar a decompilação de apenas 50 funções:
python3 scripts/build_ghidra_db.py --max-functions 50

# 3. Decompilar todas as funções identificadas, em lotes de 100:
python3 scripts/build_ghidra_db.py
```

Resultado: `scratch/joey-knowledge.sqlite`. Executar o mesmo comando novamente
**retoma** os lotes faltantes. Para tentar novamente decompilações com erro:

```bash
python3 scripts/build_ghidra_db.py --retry-errors
```

Se o Ghidra estiver em outro diretório:

```bash
export GHIDRA_INSTALL_DIR=/caminho/para/ghidra_12.2_PUBLIC
python3 scripts/build_ghidra_db.py --index-only
```

A ferramenta usa `ghidra-projects/Joey`, programa `joey_pc.exe` e o
`analyzeHeadless -noanalysis -readOnly`; não reaplica a análise automática.
O código Java `scripts/ExportJoeyKnowledge.java` faz a extração; Python grava
no SQLite e importa `docs/evidence/card-callback-catalog.json`.

## Verificação rápida

```bash
python3 - <<'PY'
import sqlite3
with sqlite3.connect('scratch/joey-knowledge.sqlite') as db:
    for table in ('functions', 'refs', 'strings', 'pointers', 'symbols',
                  'decompilations', 'card_callbacks', 'card_callback_slots'):
        print(table, db.execute(f'SELECT COUNT(*) FROM {table}').fetchone()[0])
PY
```

Exemplo: localizar todas as cartas cujo callback primário é uma função específica:

```sql
SELECT cc.resource_id, ci.name, cs.callback_address, d.code
FROM card_callbacks cc
JOIN card_callback_slots cs USING(resource_id)
LEFT JOIN card_identities ci USING(resource_id)
LEFT JOIN decompilations d ON d.address = cs.callback_address
WHERE cs.slot = 'primary' AND cs.callback_address = '005835F0';
```

Exemplo: encontrar os chamadores da função de desenho da explosão:

```sql
SELECT source_function, from_address, reference_type
FROM refs
WHERE target_function = '004514B0';
```

O catálogo contém os cinco slots de callbacks e os IDs de recursos das cartas;
**não** garante que uma função compartilhada seja uma regra compartilhada.
As referências indiretas podem ficar sem destino resolvido e strings existentes
em bytes não definidos como texto no Ghidra não aparecem no índice.
As decompilações são hipóteses estáticas: não são prova de comportamento em
runtime nem de equivalência com as regras implementadas em C#.

## Compartilhar para análise por chat

Não versione esse arquivo no GitHub: pode conter decompilações e dados
extraídos de software proprietário. Depois que o gerador terminar, feche os
processos que utilizam a base e envie `scratch/joey-knowledge.sqlite` ao chat.
Se for grande, compacte:

```bash
python3 - <<'PY'
from pathlib import Path
import zipfile
source = Path('scratch/joey-knowledge.sqlite')
with zipfile.ZipFile('scratch/joey-knowledge.zip', 'w',
                     compression=zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
    archive.write(source, arcname=source.name)
print('scratch/joey-knowledge.zip')
PY
```

Não inclua `joey_pc.exe`, `data.dat` nem a pasta completa do Ghidra. Se o banco
ultrapassar o limite de anexos, exporte primeiro subconjuntos relacionados aos
callbacks ou ao subsistema visual.

## Cuidados operacionais

- O projeto Ghidra precisa já estar analisado. `getFunctions(true)` exporta as
  funções **reconhecidas**, não descobre automaticamente toda rotina não marcada.
- O indexador registra funções, referências de instruções, símbolos, strings
  reconhecidas e ponteiros de função tipados. Não é uma reconstrução completa
  de todas as vtables, chamadas indiretas ou relacionamentos com o DAT.
- O índice pode ficar grande. Os lotes de decompilação usam um limite de tempo
  por função (padrão 15 s), relatam erros e retomam após interrupção.
- Os logs e JSONLs intermediários ficam em `scratch/ghidra-knowledge-export/`.
  Não os remova durante uma extração interrompida que será retomada.
- A versão Java precisa ser testada no Ghidra real do usuário; o teste local
  disponível cobre apenas a importação Python/SQLite com amostras sintéticas.
