namespace Joey.Cards;

// "Offer 1 DARK monster with an ATK of 1000 or less on your side of the field as a Tribute. You and your opponent check all
// monsters on your opponent's side of the field, your opponent's hand, and all cards during your opponent's next 3 turns
// he/she draws and destroy all monsters with an ATK of 1500 or higher."
// Native (replaycomrelinquishe 262-273, 278-284): after the Tribute the field and the hand are checked and the hand is shuffled;
// at each of the opponent's next 3 turns every draw is shown, a monster of ATK 1500 or more is destroyed, and the hand is shuffled.
[CardId(660)]
public sealed class CrushCard : TrapCard
{
    private const int MinAttack = 1500;

    private static bool Fodder(FieldMonster monster, EffectContext ctx) =>
        monster.Side == ctx.Owner && monster.Card.Attribute == CardAttribute.Dark && monster.Attack <= 1000;

    public override bool CanActivate(EffectContext ctx) => ctx.CanTribute && ctx.Board.Monsters.Any(monster => Fodder(monster, ctx));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var offered = (ctx.ChooseMonster(monster => Fodder(monster, ctx), monster => -monster.Attack) with
            { IgnoresShield = true, Prompt = "Select a DARK monster with ATK factors of 1000 or below as @3Tribute@0." }).OnActivation();
        yield return offered;
        if (offered.Chosen is not { } tribute) yield break;
        yield return ctx.Tribute(tribute).OnActivation();
        foreach (var monster in ctx.Board.MonstersOf(ctx.Opponent).Where(monster => monster.Attack >= MinAttack))
            yield return ctx.Destroy(monster);
        yield return new DestroyHandMonsters(ctx.Opponent, MinAttack);
        yield return new ShuffleHand(ctx.Opponent);
        yield return new WatchDraws(ctx.Opponent, 3, MinAttack);
    }
}
