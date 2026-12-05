# Evidência nativa e roteiros de extração

> SQLite compartilhado e ciclo de vida de coletas. Carregue sob demanda.

## Fonte privada compartilhada de engenharia reversa

**Consultar primeiro o snapshot cumulativo privado mais recente compatível, identificado no [guia de consultas](../../RE/docs/research/joey-knowledge-sqlite.md), que é a fonte de verdade para nome, versão, hash e auditoria.**
Em conversas ChatGPT, procurar o arquivo nas fontes do projeto YugiRE
ou na Biblioteca privada do mantenedor pelo nome exato; em máquinas locais,
usar a cópia em `scratch/`. Não pedir reenvio sem tentar localizar a fonte.
Validar o hash do SQLite e o fingerprint do EXE conforme o
[guia de consultas](../../RE/docs/research/joey-knowledge-sqlite.md).
Consultar o guia para localizar cópias locais ou versões anteriores validadas se a mais recente não estiver disponível; declarar a versão efetivamente consultada.
Antes de considerar uma VA ausente, consultar `decompilations`,
`visual_transient_decompilations`, `visual_evidence_functions`,
`visual_evidence_instructions` e, quando pertinente,
`visual_evidence_memory` e relatórios brutos. Não repetir coletas
já presentes, inclusive quando o endereço não existe em `functions`.
Ao publicar uma nova versão privada, atualizar o guia com nome, hash,
auditoria, contagens e lacunas; manter as versões anteriores somente como histórico.
Nunca versionar o SQLite ou os ZIPs no GitHub.

## Extrações nativas que dependem de outra máquina

A pasta [`RE/scripts/pending/`](../../RE/scripts/pending/README.md) contém **tarefas de extração ainda não encerradas**, para Ghidra/Windows e outras evidências indisponíveis neste ambiente; resultados já validados devem sair da fila conforme o ciclo de vida abaixo. Ler seu `README.md` antes de executar, atualizar o estado após obter um ZIP e nunca marcar um item como concluído só porque o script foi escrito. Não executar automaticamente as tarefas pendentes durante builds, CI ou testes. Esta política vale para **ACTIONS, CARDS, VISUALS e AI**. Se qualquer frente depender do Windows (Frida/executável/DAT) ou Fedora (Ghidra/projeto local) indisponível, adicionar um script direcionado, indicar ID da trilha, ambiente, pré-requisitos, evidência esperada e saída em `scratch/`, registrar no README e avançar em uma tarefa independente.

**Ciclo de vida obrigatório dos roteiros (todas as trilhas):**

- `RE/scripts/pending/`: fila ativa de coletas ainda não executadas, incompletas, falhas ou aguardando validação/importação. Manter o README como lista acionável, com estado, próxima ação e ambiente. Uma execução com falha não encerra a pendência: registrar a causa e não pedir nova execução idêntica sem necessidade.
- `RE/scripts/completed/`: após receber e validar o resultado, registrar as conclusões e incorporar a evidência ao SQLite cumulativo quando compatível (ou referenciar o artefato privado quando não for), mover o roteiro de pending para completed no mesmo marco de consolidação. Manter `RE/scripts/completed/README.md` com ID, nome, data, resultado, referência à evidência e snapshot/importação, quando aplicável. Não confundir coleta concluída com implementação ou comportamento Verified.
- `RE/scripts/regression/`: mover testes/smokes reutilizáveis que já cumpriram o objetivo de coleta e devem continuar disponíveis para regressões opcionais. Não misturá-los com a fila de coletas inéditas.
- Preservar nomes, numeração e histórico; não excluir roteiros reprodutíveis. Atualizar referências ativas, comandos e READMEs, revisar caminhos relativos e testes afetados. Se uma nova lacuna exigir coleta, criar roteiro direcionado com novo número; não recolocar uma coleta concluída na fila sem justificativa.
- Antes de solicitar execução ao mantenedor, reconciliar a fila com os bundles recebidos, o SQLite mais recente e PRs ativos. Não repetir coletas já disponíveis. Em trabalho paralelo, o coordenador serializa a reorganização de caminhos para evitar conflitos.

**SQLite primeiro, enriquecimento preferencial:** antes de pedir outra coleta, consultar a versão mais recente do banco, bundles e docs existentes (efeitos triviais de cartas continuam dispensando RE exaustiva). Quando possível, importar novas evidências estáticas em uma cópia cumulativa do SQLite compartilhado, validando fingerprint, origem, integridade e preservação dos dados anteriores; usar/estender importadores testados conforme o formato. Dados dinâmicos/frames que não se ajustem ao banco ficam em artefatos privados com referências. Uma sessão escritora integra o snapshot, demais agentes consultam somente leitura. Registrar a versão e auditoria; não versionar o banco nem dumps. Ver [guia SQLite](../../RE/docs/research/joey-knowledge-sqlite.md).

## Capturas Windows

Para capturas simples, preferir `python RE/scripts/duelos.py` (ou `--battle-attributes`). O modo `--trace-state` documentado limita a 3 duelos/1 worker; conferir o CLI atual antes de executar. Para lotes maiores, usar `--no-state` sem fingir equivalência de cobertura. Preservar preflight, gerenciamento do PID próprio e integridade das capturas.

## Evidência compartilhada — ACTIONS, CARDS, VISUALS e AI

- Antes de solicitar nova coleta nativa, consultar a versão mais recente do SQLite disponível localmente e os bundles/docs já existentes. Para CARDS, efeitos claros continuam podendo partir do DAT sem investigação nativa obrigatória. Para ACTIONS e VISUALS, preservar o rigor e confirmar assembly quando necessário.
- Preferir enriquecer uma **nova cópia do SQLite compartilhado** com funções ausentes, disassembly, decompilações, xrefs, ponteiros, tabelas e metadados recuperáveis; reutilizar exportadores/importadores existentes ou estendê-los com testes quando não suportarem o formato. Não presumir que qualquer ZIP possa ser importado pelo importador visual existente.
- Se faltar acesso ao Windows (execução/Frida/DAT) ou Fedora (Ghidra/projeto de análise), preparar um roteiro executável em `RE/scripts/pending/` com ID da trilha, ambiente, pré-requisitos, comando, evidência procurada, saída privada e critério de encerramento. Registrar no README e seguir para trabalho independente. Não criar pendências para coleta já concluída.
- Após receber a saída, validar fingerprint/proveniência, preservar dados anteriores e conflitos explícitos, executar `PRAGMA integrity_check` e testes do importador; publicar o resumo/auditoria e identificar qual snapshot privado foi produzido. Uma coleta recebida não implica implementação ou Verified. Quando dados dinâmicos/frames não couberem adequadamente no SQLite, guardar artefatos privados e registrar referência/metadados; não descartar os originais.
- O banco é um artefato **privado e compartilhado entre as quatro frentes**, mantido em `scratch/` ou transferido fora do Git. Um único escritor integra cada versão; agentes consultam cópias somente leitura. Nunca versionar SQLite, EXE, DAT, dumps integrais ou traces brutos. Ver [guia SQLite](../../RE/docs/research/joey-knowledge-sqlite.md) e [fila de coleta](../../RE/scripts/pending/README.md).

## Captura nativa curta de estados (Windows)

Na raiz do repositório, com Python e o Frida da venv já preparados:

```powershell
python RE/scripts/duelos.py
# ou escolha decks específicos:
python RE/scripts/duelos.py .\scratch\batch-A.json .\scratch\batch-B.json --battle-attributes
```

Por padrão o atalho utiliza o original em `../passion/joey_pc.exe`, os decks `RE/native_hooks/decks/demo-A.json` e `demo-B.json`, 3 duelos/1 worker, seed 12345, velocidade 2400 e `--trace-state`. O atalho aceita `--exe`, `--duels`, `--seed`, `--speed-value`, `--output-dir`, `--workers` e `--dry-run`; detecta a venv Frida no Windows.

O limite atual com estado é **até 3 duelos e 1 worker, sem --trace-ai**. Para volume sem state trace:

```powershell
python RE/scripts/duelos.py --duels 10 --workers 2 --no-state
```
