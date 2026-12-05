# YugiRE

[![ACTIONS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Farchitecture%2Fbadges%2Factions.json)](PLANS.md#itens-da-trilha-actions)
[![CARDS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Fcards%2Fbadges%2Fall-packs.json)](docs/cards/PLAYABILITY.md)
[![VISUALS](https://img.shields.io/endpoint?url=https%3A%2F%2Fraw.githubusercontent.com%2Fffdiego%2FYugiRE%2Fmain%2Fdocs%2Farchitecture%2Fbadges%2Fvisual.json)](docs/architecture/VISUAL_COVERAGE.md)


Engenharia reversa e protótipo de Yu-Gi-Oh! Power of Chaos: Joey the Passion.

Abra `YugiRE.sln` no Visual Studio e escolha `Joey.App` como projeto de
inicialização. Na raiz do repositório:

```sh
dotnet restore YugiRE.sln
dotnet build YugiRE.sln --no-restore
dotnet run --project src/Joey.App -- /caminho/para/data.dat
```

Requer SDK .NET 10 e uma cópia local dos dados do jogo.
[Execução no Windows, controles e limitações](src/README.md).
[Documentação da análise](RE/docs/00-overview.md).

Seleção de decks da CPU: [algoritmo, estrelas, pools e RNG](RE/docs/research/cpu-deck-selection.md),
[checkpoint operacional](RE/docs/research/cpu-deck-selection-checkpoint.md) e
[validação passiva no Windows](RE/docs/research/cpu-deck-selection-windows-validation.md).
O seletor, o RNG compartilhado e a progressão têm transcrições isoladas em C#;
a comparação dinâmica completa de um duelo normal ainda está pendente.

## Progresso das três frentes

As badges independentes representam [ACTIONS, CARDS e VISUALS](PLANS.md):

- **ACTIONS:** marcos numerados concluídos da trilha A no PLANS.md (checkbox `[x]` e status `Concluído`); mede o roadmap do scheduler, não a porcentagem de opcodes ou regras do motor.
- **CARDS:** cartas jogáveis na trilogia (Done+Verified, 771 cartas), com contagem de Partial separada; migrações C12 de cartas já Done não aumentam esse percentual.
- **VISUALS:** funções Draw nativas com implementação C# (Partial+Done+Verified, dentre as identificadas); mede cobertura de implementação, **não fidelidade nativa comprovada**.

Os denominadores de ACTIONS e VISUALS podem aumentar conforme novos marcos ou rotinas forem identificados. Não comparar as três porcentagens como estimativa de esforço restante.
[Relatório visual detalhado](docs/architecture/VISUAL_COVERAGE.md).

A métrica de cartas considera a união dos packs (771 registros). Os números
específicos de Joey (350) seguem no relatório detalhado, mas sem badge
separada. O manifest versionado
`docs/cards/playability-manifest.json` lista as implementações documentadas;
o gerador cruza resource IDs e catálogo do DAT local, sem versionar dados do jogo.

```powershell
python RE/scripts/card_playability.py --dat ../passion/data.dat
# Relatório: scratch/card-playability/PROGRESS.md
# Inventário: scratch/card-playability/cards.csv
```

[Painel atualizado automaticamente](docs/cards/PLAYABILITY.md),
[efeitos FLIP jogáveis](docs/cards/flip-sandbox.md),
[arquitetura Joey.LookAndFeel](docs/architecture/look-and-feel.md),
[contrato visual recuperado via Ghidra](docs/architecture/native-visual-contract.md),
[prévia de ativação de magia na raylib](docs/architecture/activation-preview.md),
[procedimento e critérios](docs/cards/playability-progress.md) e
[inventário de funcionalidades](CARDS.md). Os 264 monstros classificados como
Normal foram testados em cenários de invocação, set, tributos e ataque como uma
família compartilhada; monstros de efeito, rituais e fusões não ganham `Done`
por essa infraestrutura. A verificação de cada registro real do `data.dat`
continua disponível na suíte com DAT. `Done` em C# não significa paridade nativa.

## Histórico de cobertura por engenharia reversa (snapshot antigo)

Estado do [Card Coverage Registry](RE/docs/coverage/integration-report.md), no baseline
revisado `12f560f` (preservado nesta integração):

| Medida | Cartas |
| --- | ---: |
| Catalogadas (todos os registros não sentinela) | 1.114 |
| Com anotações revisadas | 11 |
| Com implementação parcial documentada | 9 |
| Dos pilotos com efeitos específicos disponíveis no demo | 8 |
| Integralmente validadas | 0 |

As oito cartas dos pilotos são cinco magias P045 — Sparks, Hinotama, Final Flame,
Ookazi e Raimei — e três equipamentos P025 — Legendary Sword, Beast Fangs e Sword
of Dark Destruction. Axe Raider completa as nove implementações parciais por seu
escopo de atributos de IA; Witch of the Black Forest e Zombyra the Dark conservam
implementação desconhecida. O comportamento legado de Infinite Cards no demo
fica fora desse conjunto de pilotos revisados.

**Cartas e mecânicas são contagens diferentes:** o snapshot registra nove mecânicas
e 27 vínculos entre cartas e mecânicas. Uma primitiva aritmética implementada não
fecha ativação, seleção de alvo, vínculo, retirada e interações da carta inteira.
Os pilotos têm cobertura **sintética** em escopos limitados; isso não demonstra
**paridade nativa**. Todos os inventários de cartas permanecem `Open` e a validação
integral permanece `Unknown`, sem promoção automática pelo comparador diferencial.

- [Painel visual de progresso por carta](RE/docs/coverage/progress.md) — snapshot auditado, independente de validação nativa.
- [Observação passiva e limitada de Sparks (14/11/2026)](RE/docs/evidence/sparks-2026-11-14-passive-observation.md) — hashes/cronologia, sem captura bruta versionada e sem promoção de cobertura.
- [Relatório de cobertura e validação da integração](RE/docs/coverage/integration-report.md).
- [Geração do snapshot atual e dos relatórios completos](RE/docs/coverage/integration-report.md#reproduzir-o-snapshot-e-os-relatorios)
  e [contrato do gerador](RE/docs/coverage/generator.md).
- [Prioridades estruturais de investigação e seus limites](RE/docs/coverage/integration-report.md#prioridades-de-investigacao).
- [Escopo P045](docs/cards/p045-direct-damage.md),
  [escopo P025](docs/cards/p025-implementation.md) e
  [piloto diferencial Sparks/Legendary Sword](RE/docs/research/handoffs/native-sparks-sword-pilot.md).

## Duelos headless no protótipo C# (novo piloto)

O `Joey.Lab duel-sim` executa partidas automáticas e determinísticas **no sandbox C#**, 
com snapshots antes/depois e JSONL marcado `nativeParity:false`. Para começar
sem DAT, use `--fixture`; para construir o pool de 100 cartas, 
`pool-candidates` oferece somente uma lista **não revisada** a partir do DAT.
Nenhuma carta recebe validação nativa pela execução do runner.
[Procedimento, limites e revisão do pool](RE/docs/research/headless-sandbox-duels-v1.md).

## Joey.Tools — utilitários locais

Listagem e extração do DAT original por nome, pasta, extensão ou arquivo inteiro:

```sh
dotnet run --project src/tools/Joey.Tools -- dat list ../passion/data.dat --folder j/duel
dotnet run --project src/tools/Joey.Tools -- dat extract ../passion/data.dat --folder j/duel --ext bmp
```

Saída em `scratch/dat-extracted/`. [Opções e exemplos](src/tools/Joey.Tools/README.md).

## Joey.Lab — análise offline em .NET

```sh
dotnet run --project src/Joey.Lab -- summarize caminho/captura.jsonl
# Relatório estruturado e verificação opcional da captura:
dotnet run --project src/Joey.Lab -- summarize caminho/captura.jsonl --json --expected-sha256 HASH
```

Não precisa de Frida, Windows ou DAT para importar JSONL. Reutiliza os tipos
nativos do Core e preserva os valores ausentes como desconhecidos.
[Arquitetura, formatos, validação e inventário da migração](RE/docs/research/joey-lab-migration.md).
O laboratório Python continua disponível durante a migração.

## Native Hooks (Frida / DLL C++ x86)

Os efeitos nativos de Sparks e Raimei e o console interativo de duelo estão em
[native_hooks](RE/native_hooks/README.md). Esse módulo é independente da aplicação
.NET e pode ser compilado como DLL Win32 pelo CMake/Visual Studio. O host em
Python usa Frida para carregar a DLL no Joey e instalar os callbacks.

## YugiLab — laboratório automatizado

Para gravar uma quantidade definida de duelos entre IAs com os decks escolhidos,
use o [YugiLab](RE/yugilab/README.md) no Windows. O laboratório inicia um Joey
próprio, vincula a captura ao PID recém-criado, salva o trace continuamente
e **fecha automaticamente somente esse processo** ao alcançar a meta:

```powershell
# Na raiz do repositório, com o ambiente Frida existente
.\native_hooks\.venv-frida\Scripts\python.exe -m yugilab `
  --exe "..\passion2\joey_pc.exe" `
  --duels 100 --workers 10 `
  --deck-0 ".\native_hooks\decks\demo-A.json" `
  --deck-1 ".\native_hooks\decks\demo-B.json" `
  --trace-ai
```

O `RE/native_hooks/` permanece como backend da DLL, hooks e ferramentas de
engenharia reversa; seus comandos existentes continuam compatíveis.

Para comparar desempenho, comece com `--duels 6 --workers 2` e
depois experimente 4/10 workers. Cada instância tem PID próprio, captura
JSONL e encerramento supervisionado. O `manifest.json` de cada rodada
paralela fica em `scratch/labs/parallel-.../` e **não garante ausência
de interferências em saves, registro ou replays compartilhados**.

## Reprodutibilidade por seed e regressão

O laboratório aceita `--seed 12345` para gerar duelos controlados e
comparar duas capturas independentemente de seus PIDs:

```powershell
.\native_hooks\.venv-frida\Scripts\python.exe -m yugilab.compare `
  ".\primeira.zip" ".\segunda.zip" `
  --output ".\scratch\comparison.json"
```

A comparação verifica os decks completos, eventos de IA,
comandos nativos e checkpoints de estado. Diferenças nos bits
superiores de argumentos são **preservadas e reportadas**.
Veja [o relatório original](RE/docs/evidence/joey-command-highword-drift-2026-11-08.md)
e a [documentação do comparador](RE/yugilab/README.md).

Também existe uma primeira implementação isolada do `rand`/shuffle
nativo em [Joey.Core/Random/NativeRng.cs](src/Joey.Core/Random/NativeRng.cs).
Seus testes com hashes de decks capturados podem ser executados com
`dotnet run --project .\src\tests\Joey.Tests\Joey.Tests.csproj`.
O protótipo `Duel` continua usando seu shuffle próprio.

## Fixtures diferenciais automáticos do YugiLab

O YugiLab agora registra de forma passiva transições observadas de
invocação normal e o exportador `python -m yugilab.export_summons`
converte capturas novas e completas em JSON de regressão para
`Joey.Tests`, com confirmação cruzada dos eventos de executor e
comando `0xCE`. As capturas anteriores não possuem essa informação.

A entrada no C# é opcional via `YUGIRE_DIFFERENTIAL_FIXTURES`.
[Procedimento e limites](RE/docs/evidence/yugilab-automatic-summon-fixtures-2026-11-08.md).

## Primeiro teste diferencial de invocação normal (Joey → C#)

`Joey.Tests` inclui dois fixtures **parciais, obtidos de
observações do Joey original**, que inicializam `Duel`,
executam `Summon` e comparam o resultado observado (quantidade
de cartas na mão, índice interno e slot do monstro, LP quando
medidos). Uma observação também contém o contexto nativo
`0xCE/0x4103` para conferir lado/índice/slot.

O executor de fixtures **não reexecuta um duelo completo**:
estados desconhecidos são deixados como aproximações explícitas;
não há equivalência de eventos de IA ou de todo o estado nativo.
Veja [os limites e evidências](RE/docs/evidence/joey-first-differential-normal-summon-2026-11-08.md).

```powershell
dotnet run --project .\src\tests\Joey.Tests\Joey.Tests.csproj
```
