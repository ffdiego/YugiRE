# Horizonte de extensão (proposta, 04/12/2026)

Esta é a direção pedida pelo mantenedor para quando o port estiver completo: adicionar recursos novos com segurança, sem mexer no comportamento fiel. **Nada disto está implementado.** Por ora vale só a organização em pastas. A refatoração em si fica para depois.

## 1. Apresentação sobrescrevível por herança (`Joey.LookAndFeel`)

**Hoje:**
- `DuelLookAndFeel` já é uma classe com membros `virtual`: `Name`, `Speed`, `Duration`, `BaseDuration`…
- Os perfis Classic, Fast e Instant, e os testes, sobrescrevem esses membros.
- O resto das peças são em geral classes estáticas ou records `Native*`, que o App consulta diretamente.

**Direção:**
- Cada pasta de recurso visual (`Phase/`, `Placement/`, `Battle/`, `Chain/`, `Joey/`…) ganha uma classe base com métodos `virtual`. Ela expõe o que o App pergunta hoje às classes estáticas: quadro por update, duração, recursos do DAT.
- O App passa a receber um objeto de look-and-feel composto dessas bases.
- Para mudar um comportamento, basta sobrescrever a classe correspondente.
- As implementações nativas continuam sendo o padrão e a referência de fidelidade.

**Passo seguro:** começar por uma pasta de cada vez, quando ela for tocada por outro motivo. O teste de aceitação é o duelo diferencial e o harness de tempo: a saída não muda.

## 2. Core funcional: `novo estado = Next(estado, ação)` (`Joey.Core`)

**Hoje:**
- `Duel` é um agregado mutável.
- Toda mudança observável já passa por comandos tipados (`DuelCommand`), executados um por vez pela `ActionQueue` através de `IDuelCommandExecutor`.
- A RNG é explícita (`Random/`).

**O que já caminha nessa direção:**
- Os comandos já são a "ação".
- Os traces (`Queue/ActionTrace*`) já registram a sequência de ações, com o resultado de cada uma.
- `Cards` não muta estado: devolve passos.

**Próximos passos possíveis:**
1. Um snapshot imutável de `Duel`, a partir do que os checkpoints do console e do Lab já serializam.
2. A execução de um comando devolve os eventos produzidos, em vez de só disparar callbacks.
3. A RNG passa a fazer parte do estado.
4. Por último, `Next(estado, comando) → (estado', eventos)`, com o agregado mutável como fachada.

## 3. Modo online por herança

**Hoje:**
- Jogador, CPU, console e replay produzem os mesmos comandos tipados.
- Perguntas são estados pendentes no `Duel` (`PendingEffectDecision`, prompts de ativação, escolhas de carta ou zona), respondidos por comandos como `ResolveCardChoiceCommand` e `ResolveZoneChoiceCommand`.

**Direção:**
- Uma base de participante (por exemplo `DuelParticipant`) responde às perguntas e escolhe as ações do seu lado.
- Implementações:
  - local, pela UI;
  - CPU (`Joey.AI`);
  - replay (`Joey.Lab` já faz isso com `.ydr`);
  - remoto, que envia e recebe os mesmos comandos pela rede.
- Como a regra só aceita comandos tipados, a rede precisa apenas serializar comandos e conferir o estado. O replay `.ydr` é o primeiro exemplo desse caminho.
- Plano detalhado (04/12/2026): [online-mode.md](online-mode.md), trilha [ONLINE](../plans/ONLINE.md). O cliente envia intents (um por produtor público), não `DuelCommand`.

## Relação com a organização atual

As pastas criadas em 04/12 (`Core`: `Duel/`, `Queue/`, `Commands/`, `Rules/`, `Cpu/`…; `LookAndFeel`: uma pasta por recurso visual) já delimitam as fronteiras dessas bases futuras. Os namespaces continuam únicos por projeto, como em `Joey.Cards`.
