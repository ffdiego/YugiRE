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
| `src/Joey.Core/Duel/CardModifiers.cs` | Modifiers por instância (`CannotAttack`, `StatModifier`, trava de posição, retorno de controle). |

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
        if (ctx.From != CardZone.Field) yield break;
        var pick = ctx.ChooseFromDeck(card => card.IsMonster && card.Attack <= 1500, min: 1, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
        if (pick.Chosen.Count > 0) yield return ctx.ShuffleDeck(ctx.Owner);
    }
}
```

(No código real, Sangan e Witch compartilham esse corpo em `DeckSearcher.Search`.)

Não é preciso registrar a carta em outro lugar: o `CardRegistry` encontra
toda classe com `[CardId]`. Monstro sem efeito não precisa de classe.

## Regras

- **A carta não muda o duelo.** Ela devolve passos; a engine executa cada passo
  como comandos da fila, com animação, um evento por vez.
- **Escolhas pausam no passo.** Quando um passo pede escolha do jogador ou da
  CPU, a engine espera e depois continua.
- **Ativação × resolução.** Os passos rodam quando a carta resolve (o elo da
  corrente). Um alvo ou custo que o texto aplica ao ativar é marcado com
  `.OnActivation()` e vem antes dos demais passos: ele roda logo na ativação,
  antes da pergunta "Chain another card?".
  - Usar para: alvo no campo ou no cemitério ("Destroy 1 Spell or Trap Card on
    the field", "select 1 monster"), e custos (descartar, pagar LP, oferecer
    tributo).
  - Não usar para: compra, busca no deck, efeitos sobre "todos" (Windstorm,
    Raigeki) ou sorteios, que veem o campo como ele está na resolução.
  - Uma carta com passos de ativação lê o alvo escolhido, não o `ctx.Board`, na
    parte da resolução: o tabuleiro do contexto é o da ativação.

  ```csharp
  var target = ctx.ChooseSpellTrap(Other, Prefer).OnActivation();
  yield return target;                       // na ativação
  if (target.Chosen is { } chosen)
      yield return ctx.Destroy(chosen);      // na resolução; alvo que saiu não é trocado
  ```
- **Repetiu em três cartas, vira base com parâmetro** (ex.: buscadores que só
  mudam o filtro). Classe específica só para o que é realmente único.
- **Passo que ainda não existe** precisa ser adicionado em `EffectStep` e
  executado em `Joey.Core/Effects/`. Até lá, a engine falha explicitamente em
  vez de ignorar o efeito.

## Estado atual (piloto)

| Gancho | Passos suportados | Cartas |
| --- | --- | --- |
| `OnFlip` (`FlipMonster`) | todos os passos; escolhas `ChooseMonster`/`ChooseSpellTrap` (com `Optional`), `Confirm`, `ReturnToHand`, `MillDeck`, `DiscardHand`, `BanishTopOfDeck`, `BanishRandomFromHand`, `DrawAndDiscard`, `ReturnToDeck`, `ExcavateUntilMonsters`, `PreventAttack` | Os 21 FLIPs de `Cards/Monsters/Flip/` (Man-Eater Bug, Penguin Soldier, Morphing Jar #2, Greenkappa…) |
| `OnChangedToDefense` (`EffectMonster`) | `ChooseMonster`, `Destroy` | Dream Clown |
| `OnAttacked` (`EffectMonster`) | `ReturnToHand` do `ctx.BattleAttacker`; roda depois do dano da batalha e antes da retirada (não roda se o atacante é destruído na mesma batalha) | Wall of Illusion |
| `AttackDeckCost` (`CardBehavior`) | custo de ataque: cartas do topo do deck do atacante vão ao cemitério, pago antes da declaração (como `AttackLifePointCost`) | Gravekeeper's Servant |
| `RevealFaceUp(monstro, ActivateFlip)` | vira o monstro Set no lugar; com `ActivateFlip` o efeito FLIP ativa na hora | Swords of Revealing Light |
| Propriedades de `MonsterCard` | `CannotAttackDirectly`, `AttacksDirectlyPast`, `StatChangeForDestroyer`, `StatChangeOnDestroying` | Mystic Lamp e outros (`DirectAttacker`), Alligator's Sword Dragon, Zombyra the Dark, Slate Warrior |
| `OnSummoned` (`EffectMonster`) | `ChooseFromDeck`, `AddToHand`, `ShuffleDeck`, `ChooseMonster`, `PreventAttack` | Sonic Bird, Senju of the Thousand Hands (`SummonSearcher`), Invitation to a Dark Sleep |
| `OnSentToGraveyard` (do campo) | `ChooseFromDeck`, `AddToHand`, `SpecialSummon`, `ShuffleDeck`, LP/dano | Sangan, Witch of the Black Forest, recrutadores por atributo, Nimble Momonga, Giant Germ |
| `CanActivate` + `OnActivate` (`TrapCard`) | `Draw`, `GainLifePoints`, `SkipNextDrawPhase`, `ChangePosition`, `ChangeStats`, `RevealFaceUp`, `Damage`, `ChooseMonster` | Jar of Greed, Gift of the Mystical Elf, Time Seal, Windstorm of Etaqua, Ceasefire, Kunai with Chain |
| `TrapCard` + `IAttackResponse` | o mesmo; oferecida no ataque quando `CanActivate` ou `RespondsToAttack` vale, e `OnOpponentAttack` roda nesse caso | Kunai with Chain (`ChooseOption` 0x103) |
| `CanActivate` + `OnActivate` (`EffectMonster`, ignição) | os mesmos, `Tribute` (custo, `.OnActivation()`) | Hysteric Fairy, Amazon Archer (`TwoTributeIgnition`). Monstro virado para cima, Main Phase do dono (`005A0530` bit 8); vira elo e fica no campo |
| `ActivatesFromHand` + `OnActivate` (`EffectMonster`, da mão) | `AddFirstFromDeck` (primeira cópia do Deck, sem janela; `Added`/`Remaining`), `Confirm`, `ShuffleDeck` | Thunder Dragon. Main Phase do controlador; o descarte da própria carta é o custo e o efeito aparece na pilha do Cemitério, sem corrente |
| `CanActivate` + `OnActivate` (`SpellCard`) | os mesmos, `ChooseSpellTrap`, `DestroySpellTrap` | Mystical Space Typhoon, Offerings to the Doomed, Riryoku, magias de compra e LP |
| `CanActivate` + `OnActivate` com `ctx.PreviousLink` (respostas a um elo) | `NegateActivation`, `ChooseFromHand`/`ChooseFromHandOf`, `ChooseDiscards` (escolha da mão para descartar: a apresentação usa a janela nativa de descarte; `Prompt` em `ChooseFromZone`, `ChooseMonster` e `ChooseSpellTrap` leva o texto nativo mostrado com OK antes da escolha; `Announce(text)` mostra ao dono um texto nativo só com OK), `Discard`, `Tribute` | Magic Jammer, Riryoku Field, Magic Drain (armadilhas de contra-ataque, velocidade 3); Maryokutai (`QuickEffect`, velocidade 2). `PreviousLink` traz o card, o lado e os monstros escolhidos na ativação daquele elo |
| `CanActivate` + `OnActivate` com `ctx.PreviousLink.OtherTargets` | `RedirectPreviousLink` (o elo de magia de alvo único passa a mirar outro monstro que a própria escolha aceitaria) | Fairy's Hand Mirror |
| `OnOpponentAttack` (`AttackResponseTrap`) | os mesmos; o ataque continua depois | Enchanted Javelin, Mask of Weakness |
| `RespondsTo` + `OnEvent` (`EventResponseTrap`) | os mesmos, `Damage`, `ChooseMonster`, `Destroy` | Attack and Receive, Numinous Healer (`DamageTaken`); Michizure (`MonsterSentToGraveyard`); Shadow of Eyes (`MonsterSet`, `FlipFaceUpAttack`); Chain Destruction (`MonsterSummoned`, `DestroyInHandAndDeck`) |

`EventResponseTrap` responde aos eventos que, no original, abrem o prompt
"quer ativar uma Quick-play ou armadilha?" ([lista nativa](../../RE/docs/research/native-activation-prompt-events-2026-11-28.md)).
`DuelEventKind` cresce conforme as cartas precisarem; hoje existe
`DamageTaken` (só dano; PV pagos como custo não geram o evento). Depois do evento, a engine pergunta ao dono de cada armadilha
elegível; no sim, paga a carta e roda os passos. `ctx.AdditionalCopiesInGraveyard()`
conta as outras cópias no cemitério do dono. `CardInfo` também traz
`Attribute` e `Kind` (Normal, Effect, Fusion, Ritual), com `IsEffectMonster`.

### Escolher no deck ou no cemitério

`ctx.ChooseFromGraveyard(filtro, min, max, preferênciaDaCpu)` (ou
`ChooseFromGraveyardOf(lado, ...)`/`ChooseFromBothGraveyards(...)`/`ChooseFromDeck(...)`) abre a janela de
seleção compartilhada (nos dois cemitérios, o próprio vem primeiro e `ZoneCard.Side` diz de qual
veio; ver `MonsterReborn.cs`). Depois do `yield return`, `Chosen` tem as `ZoneCard`
escolhidas (vazio se havia menos que `min` candidatas). Use `ctx.AddToHand(carta)`
ou `ctx.Banish(carta)` sobre elas. Com `with { ExcludeSource = true, OffersFaceDownDefense = true }`
a carta não oferece a si mesma e deixa o jogador escolher defesa face para baixo
(`pick.FaceDownDefense`); ver `SpearCretin.cs`. Exemplos: `BackupSoldier.cs`, `SkullLair.cs`.
Com `Among = escolhaAnterior.Chosen` só as cartas já escolhidas (por ocorrência) são oferecidas, por
exemplo ao oponente; `ctx.SendFromDeckToGraveyard(carta)` manda uma carta escolhida do Deck ao cemitério
(`PainfulChoice.cs`).

### Moeda, Set pela carta e perguntas próprias

- `ctx.CallCoinToss()`: o dono chama cara ou coroa e a moeda cai sobre a zona da carta; depois do
  `yield return`, `CalledRight` diz se acertou (`TimeWizard.cs`).
- `ctx.SetFromHand(carta)`: seta uma Magia/Armadilha escolhida da mão, em qualquer fase (`DustTornado.cs`).
- `ctx.Confirm() with { Question = "...", CpuAccepts = false }`: pergunta com o texto nativo da carta
  e resposta fixa da CPU.
- `new ChooseOption(lado, texto, n) { CpuOption = k }`: janela nativa de opções (tipos 2/3, `0043FD20`), um botão por
  linha nas últimas n linhas do texto, sem cancelamento; `Chosen` é a opção 0-based (Kunai with Chain, dlg 0x103).
  `Remember = true` guarda a opção na carta (`AttackOrDefense` de `EquipmentEffects`: 7 Completed).
- `OnEquipActivated(ctx, alvo)`: passos de uma Equip Spell logo depois de vincular (7 Completed).
- `ctx.ReplaceAttacker(monstro)`: numa resposta a ataque, outro monstro faz o ataque contra o mesmo alvo (Dark Spirit
  of the Silent); `ctx.RedirectAttack` segue a carta se ela mudou de lado antes (Magic-Arm Shield).
- Equip Spell com efeito extra: uma classe derivada de `CardBehavior` com o mesmo `[CardId]` da entrada
  de `EquipmentEffects` (o bônus continua na tabela), por exemplo `OnStandbyPhase` (`MaskOfBrutality.cs`)
  ou `DestroysBattleOpponentAtBattlePhaseEnd` (`SwordOfDragonsSoul.cs`).
- `ctx.MoveEquipment(equipamento, monstro)` passa uma Equip Spell já ligada para outro monstro;
  `ctx.Board.EquipFits(equipamento, monstro)` diz se ele é um alvo correto (`TailorOfTheFickle.cs`,
  `CollectedPower.cs`).
- Armadilha Contínua que responde a cada ataque: `AttackResponseTrap` com `ActivatesAgainWhileFaceUp`
  (`JamDefender.cs`); de face, ela volta a ser oferecida na janela de ataque.

### Escolhas

`ctx.ChooseMonster(filtro, preferênciaDaCpu)` pausa o efeito até o dono
escolher (clique no App, maior preferência na CPU). Depois do `yield return`,
`Chosen` tem o monstro escolhido, já relido no estado atual (ou `null` se
nenhum servia). Exemplo:

```csharp
// "You can activate this card when your monster is sent from the field to the Graveyard.
// Destroy 1 monster on the field."
[CardId(1301)]
public sealed class Michizure : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.MonsterSentToGraveyard } && e.Side == ctx.Owner &&
        ctx.Board.Monsters.Count > 0;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e)
    {
        var pick = ctx.ChooseMonster(_ => true,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -10000 - monster.Attack);
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.Destroy(target);
    }
}
```

`AttackResponseTrap` só é ativada quando o oponente declara um ataque. A
carta recebe o `AttackView` (atacante e alvo, com ATK/DEF atuais); depois dos
passos, o combate é recalculado com os valores do momento. Exemplo:

```csharp
// "When your opponent's monster attacks, increase your Life Points by the attacking monster's ATK points."
[CardId(1098)]
public sealed class EnchantedJavelin : AttackResponseTrap
{
    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        if (attack.Attacker.Attack > 0) yield return ctx.GainLifePoints(ctx.Owner, attack.Attacker.Attack);
    }
}
```

`TrapCard` é uma Armadilha Normal: setada, ativada depois, vai para o
cemitério e então os passos rodam. Pode ser ativada pelo dono na própria
Main Phase (num turno posterior ao Set) e também é oferecida no turno do
oponente, depois de cada evento modelado, quando `CanActivate` é verdadeiro. `ctx.Board` dá uma visão só de leitura
dos monstros em campo e do tamanho dos decks para a carta decidir.

Exemplo de armadilha:

```csharp
// "Change the battle positions of all face-up monsters on your opponent's side of the field."
[CardId(1177)]
public sealed class WindstormOfEtaqua : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => FaceUpOpponents(ctx).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var monster in FaceUpOpponents(ctx))
            yield return ctx.ChangePosition(monster);
    }

    private static IEnumerable<FieldMonster> FaceUpOpponents(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown);
}
```

Próximos ganchos e passos entram junto com as famílias que os usarem
(`OnFlip`, `OnSummon`, respostas a ataque/invocação; `Destroy`, `Damage`,
`ApplyModifier`, escolhas com pausa…).

## Validar

`dotnet build YugiRE.sln`, `RE/scripts/duel_smoke.sh` (duelos CPU contra CPU,
DAT local) e, quando houver, o teste de infraestrutura do passo novo. Não é
necessário teste por carta.
