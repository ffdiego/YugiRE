# Engenharia reversa (RE)

Tudo o que serve para estudar o `joey_pc.exe` original fica aqui: hooks nativos, o laboratório Python,
scripts de análise, capturas e a documentação da investigação. O aplicativo novo está em [`../src`](../src) e
o seu uso está no [README da raiz](../README.md).

Esta pasta repete o layout antigo da raiz do repositório. Por isso os comandos de RE rodam **a partir de
`RE/`**: `python -m yugilab`, `from scripts.x import …` e caminhos como `docs/evidence/…` resolvem a partir
daqui. Os scripts encontram sozinhos o que fica fora de `RE/`: `src/`, `PLANS.md`, `docs/cards`, o
`scratch/` da raiz, `ghidra-projects/` e `../passion` (o jogo, ao lado do repositório).

| Pasta | Conteúdo |
| --- | --- |
| [`native_hooks/`](native_hooks/README.md) | DLL C++ x86 e hooks Frida no Joey original, console nativo e decks de captura. |
| [`yugilab/`](yugilab/README.md) | Laboratório Python: duelos automáticos entre IAs, captura e comparação. |
| [`scripts/`](scripts/README.md) | Ghidra headless, extratores do DAT/EXE, capturas sob Proton e publicadores de badges. |
| [`scripts/pending/`](scripts/pending/README.md) | Coletas que dependem de outra máquina (Windows/Ghidra), ainda não feitas. |
| [`scripts/completed/`](scripts/completed/README.md), [`scripts/regression/`](scripts/regression/README.md) | Coletas encerradas e smokes reaproveitáveis. |
| [`tests/`](tests) | Testes offline dos scripts (Python, sem EXE nem DAT). |
| [`docs/`](docs/00-overview.md) | Relatórios numerados, [pesquisa](docs/research), [evidências](docs/evidence), [cobertura](docs/coverage) e [pedidos de evidência](docs/evidence-requests/README.md). |

## Testes

```sh
cd RE
for t in tests/test_*.py; do python -m unittest discover -s tests -p "$(basename "$t")"; done
python -m unittest discover -s yugilab/tests
python -m unittest discover -s native_hooks/tests
node native_hooks/tests/test_loader.cjs
```

Os testes de cobertura dependem do `Joey.Coverage` compilado
(`dotnet build ../src/Joey.Coverage/Joey.Coverage.csproj`). Alguns deles leem commits antigos do histórico,
então o clone precisa do histórico completo. O CI roda tudo isso em `.github/workflows/lab-ci.yml`.

## Onde consultar primeiro

- **Banco SQLite de conhecimento**: snapshot privado com funções, strings, decompilação e callbacks do
  original. Veja o [guia de consultas](docs/research/joey-knowledge-sqlite.md) antes de pedir uma coleta nova.
- [Visão geral da análise](docs/00-overview.md) e [questões abertas](docs/07-open-questions.md).
- [Evidência nativa e roteiros](../docs/agents/native-evidence-and-scripts.md): como coletar, registrar e
  promover evidências.

## Estado da investigação

### Seleção de decks da CPU

Documentação:
- [algoritmo, estrelas, pools e RNG](docs/research/cpu-deck-selection.md);
- [checkpoint operacional](docs/research/cpu-deck-selection-checkpoint.md);
- [validação passiva no Windows](docs/research/cpu-deck-selection-windows-validation.md).

O seletor, o RNG compartilhado e a progressão têm transcrições isoladas em C#. A comparação dinâmica completa
de um duelo normal ainda está pendente.

Há também uma implementação isolada do `rand`/shuffle nativo em
[NativeRng.cs](../src/Joey.Core/Random/NativeRng.cs), testada contra hashes de decks capturados. O `Duel`
continua usando o seu próprio shuffle.

### Registro de cobertura de cartas (snapshot antigo)

Estado do [Card Coverage Registry](docs/coverage/integration-report.md) no baseline revisado `12f560f`:

| Medida | Cartas |
| --- | ---: |
| Catalogadas (todos os registros não sentinela) | 1.114 |
| Com anotações revisadas | 11 |
| Com implementação parcial documentada | 9 |
| Dos pilotos com efeitos específicos disponíveis no demo | 8 |
| Integralmente validadas | 0 |

As oito cartas dos pilotos são:
- cinco magias P045: Sparks, Hinotama, Final Flame, Ookazi e Raimei;
- três equipamentos P025: Legendary Sword, Beast Fangs e Sword of Dark Destruction.

Axe Raider completa as nove implementações parciais, pelo escopo de atributos de IA.

Cartas e mecânicas são contagens diferentes: o snapshot registra nove mecânicas e 27 vínculos entre cartas e
mecânicas. Os pilotos têm cobertura **sintética** em escopos limitados, o que não demonstra **paridade
nativa**. A cobertura de cartas do aplicativo é medida pela badge CARDS
([painel](../docs/cards/PLAYABILITY.md)), não por este registro.

Para aprofundar:
- [Painel de progresso por carta](docs/coverage/progress.md).
- [Relatório de integração](docs/coverage/integration-report.md) e [contrato do gerador](docs/coverage/generator.md).
- [Observação passiva de Sparks (14/11/2026)](docs/evidence/sparks-2026-11-14-passive-observation.md).
- [Piloto diferencial Sparks/Legendary Sword](docs/research/handoffs/native-sparks-sword-pilot.md).

### Captura do original: native hooks e YugiLab

Os efeitos nativos de Sparks e Raimei e o console interativo de duelo estão em
[native_hooks](native_hooks/README.md). O módulo compila como DLL Win32 (CMake/Visual Studio); o host Python
usa Frida para carregar a DLL no Joey e instalar os callbacks.

O [YugiLab](yugilab/README.md) grava duelos entre IAs no Windows:
1. inicia um Joey próprio;
2. vincula a captura ao PID recém-criado e salva o trace continuamente;
3. **fecha somente esse processo** ao alcançar a meta.

```powershell
cd RE
.\native_hooks\.venv-frida\Scripts\python.exe -m yugilab `
  --exe "..\..\passion2\joey_pc.exe" `
  --duels 100 --workers 10 `
  --deck-0 ".\native_hooks\decks\demo-A.json" `
  --deck-1 ".\native_hooks\decks\demo-B.json" `
  --trace-ai
```

Para medir desempenho, comece com `--duels 6 --workers 2`. O `manifest.json` de cada rodada paralela não
garante ausência de interferência em saves, registro ou replays compartilhados.

**Reprodutibilidade.** `--seed 12345` gera duelos controlados. Duas capturas se comparam independentemente
dos PIDs:

```powershell
.\native_hooks\.venv-frida\Scripts\python.exe -m yugilab.compare ".\primeira.zip" ".\segunda.zip" `
  --output "..\scratch\comparison.json"
```

A comparação confere decks completos, eventos de IA, comandos nativos e checkpoints de estado. Diferenças nos
bits superiores de argumentos são preservadas e reportadas
([relatório](docs/evidence/joey-command-highword-drift-2026-11-08.md)).

### Fixtures diferenciais

O YugiLab registra de forma passiva as invocações normais observadas. O `python -m yugilab.export_summons`
converte capturas novas e completas em JSON de regressão para o `Joey.Tests`, com confirmação cruzada dos
eventos do executor e do comando `0xCE`. A entrada no C# é opcional, via `YUGIRE_DIFFERENTIAL_FIXTURES`
([procedimento](docs/evidence/yugilab-automatic-summon-fixtures-2026-11-08.md)).

O `Joey.Tests` também traz dois fixtures parciais de invocação normal observados no original. Eles comparam
a mão, o índice interno, o slot e, quando medidos, os LP. O executor não reexecuta um duelo completo
([limites](docs/evidence/joey-first-differential-normal-summon-2026-11-08.md)).

### Análise offline no .NET

O `Joey.Lab` importa as capturas JSONL sem Frida, Windows ou DAT:
- `summarize`, `compare` e `combat-contexts` analisam e comparam capturas;
- `experiment` delega a execução ao YugiLab.

```sh
dotnet run --project ../src/Joey.Lab -- summarize caminho/captura.jsonl --json --expected-sha256 HASH
```

[Arquitetura e formatos](docs/research/joey-lab-migration.md).
O `duel-sim` roda duelos determinísticos no sandbox C#, com saída marcada `nativeParity:false`
([procedimento](docs/research/headless-sandbox-duels-v1.md)).

### Original sob Linux

O `joey_pc.exe` roda sob Proton com Xvfb. O `scripts/proton_capture.sh` captura sem janela, com GDB, e o
`scripts/native_replay_play.py` toca o Replay Mode com o tempo de cada comando
([validação](docs/research/joey-proton-validation.md),
[tempo de playback](docs/research/native-replay-playback-timing.md)).

## Relatórios numerados

| Doc | Assunto |
| --- | --- |
| [00](docs/00-overview.md) | Reconhecimento inicial |
| [01](docs/01-executable.md) | Executável |
| [02](docs/02-file-formats.md) | Estruturas dos arquivos (DAT, LZSS, decks) |
| [03](docs/03-functions.md) | Catálogo inicial de funções |
| [04](docs/04-duel-engine.md) | Motor de duelos: primeiros dados de cartas |
| [05](docs/05-card-effects.md) | Efeitos das cartas |
| [06](docs/06-ai.md) | IA do Joey |
| [07](docs/07-open-questions.md) | Prioridades e questões abertas |
| [08](docs/08-fedora-environment.md), [09](docs/09-development-workflow.md) | Ambiente Fedora e fluxo de trabalho |
| [10](docs/10-parasite-association.md)–[16](docs/16-parasite-continuation.md) | Parasite Paracide, comando 0x4D e associações |
| [17](docs/17-card-callback-catalog.md) | Catálogo da tabela de callbacks |
| [18](docs/18-battle-snapshot-removal.md), [22](docs/22-battle-core.md) | Batalha: retirada de cópias e núcleo de comparação |
| [19](docs/19-temporary-state-cleanup.md), [20](docs/20-turn-scheduling.md) | Estado temporário e agendamento de turno |
| [21a](docs/21-batch-capture-and-single-instance.md), [21b](docs/21-native-card-draw.md) | Rotação de capturas; compra nativa e mão inicial |
| [23](docs/23-terminal-conditions.md) | Condições de encerramento |
| [24](docs/24-dat-graphics.md) | Gráficos lidos do DAT |
| [25](docs/25-end-turn-hand-limit.md), [26](docs/26-normal-summon-tributes.md) | Limite da mão; invocação normal e tributos |
| [27](docs/27-save-and-collection.md), [28](docs/28-all-cards-executable-patch.md) | Save, coleção e patch de coleção completa |
| [29](docs/29-replay-ydr.md) | Formato de replay `.ydr` |
| [30](docs/30-joeytrace.md)–[32](docs/32-joeytrace-special-win-validation.md) | JoeyTrace: evidência contínua de duelos reais |
| [Referências](docs/external-references.md) | Referências externas |

Os demais relatórios estão em [`docs/research`](docs/research) (contratos nativos, IA, visual e campanhas de
cartas) e [`docs/evidence`](docs/evidence) (saídas de Ghidra, capturas resumidas e validações datadas).
