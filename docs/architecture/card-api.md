# API de cartas (A10)

Como implementar o efeito de uma carta. A regra de ouro: **a engine nunca
pergunta "é a carta X?"**. Ela chama ganchos da classe da carta e executa os
passos que a carta devolve.

## Onde ficam as coisas

| Pasta | Conteúdo |
| --- | --- |
| `src/Joey.Cards/Api/` | O que a carta pode usar: `CardBehavior` e bases (`MonsterCard`, `EffectMonster`), `EffectContext`, `EffectStep`, `CardInfo`, `CardRegistry`/`[CardId]`. |
| `src/Joey.Cards/Cards/<Tipo>/` | Uma classe por carta com efeito (`Monsters/Sangan.cs`). |
| `src/Joey.Cards/Data/` | Tabelas de propriedades antigas, migradas para classes aos poucos. |
| `src/Joey.Core/Effects/` | O lado da engine: traduz passos em comandos da fila. |
| `src/Joey.Core/DemoCardModifiers.cs` | Modifiers por instância (`CannotAttack`, `StatModifier`, trava de posição, retorno de controle). |

## Criar uma carta

1. Ler o texto da carta no DAT local (é o texto da época; erratas modernas não valem).
2. Criar a classe em `Cards/<Tipo>/`, com o ID do DAT em `[CardId]` e o texto como comentário.
3. Sobrescrever só o gancho do momento em que o efeito acontece e devolver os passos na ordem do texto.

```csharp
// "When this card is sent from the field to the Graveyard, move 1 monster with an
// ATK of 1500 or less from your Deck to your hand. Your Deck is then shuffled."
[CardId(47)]
public sealed class Sangan : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.From == CardZone.Field)
            yield return ctx.SearchDeckToHand(card => card.IsMonster && card.Attack <= 1500);
    }
}
```

Não é preciso registrar a carta em outro lugar: o `CardRegistry` encontra
toda classe com `[CardId]`. Monstro sem efeito não precisa de classe.

## Regras

- **A carta não muda o duelo.** Ela devolve passos; a engine executa cada passo
  como comandos da fila, com animação, um evento por vez.
- **Escolhas pausam no passo.** Quando um passo pede escolha do jogador ou da
  CPU, a engine espera e depois continua.
- **Repetiu em três cartas, vira base com parâmetro** (ex.: buscadores que só
  mudam o filtro). Classe específica só para o que é realmente único.
- **Passo que ainda não existe** precisa ser adicionado em `EffectStep` e
  executado em `Joey.Core/Effects/`. Até lá, a engine falha explicitamente em
  vez de ignorar o efeito.

## Estado atual (piloto)

| Gancho | Passos suportados | Cartas |
| --- | --- | --- |
| `OnSentToGraveyard` (do campo) | `SearchDeckToHand` | Sangan, Witch of the Black Forest |

Próximos ganchos e passos entram junto com as famílias que os usarem
(`OnFlip`, `OnSummon`, `OnActivate`; `Draw`, `Destroy`, `ApplyModifier`…).

## Validar

`dotnet build YugiRE.sln`, `scripts/alpha_smoke.sh` (duelos CPU contra CPU,
DAT local) e, quando houver, o teste de infraestrutura do passo novo. Não é
necessário teste por carta.
