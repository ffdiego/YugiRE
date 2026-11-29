namespace Joey.Cards;

// "You can activate this card when there are 5 or more Monster Cards in your Graveyard.
// Take up to 3 Monster Cards (except monsters with effects) with an ATK of 1500 points or
// less from your Graveyard and add them to your hand."
// "except monsters with effects" is read as Normal Monsters (conservative for Fusion/Ritual).
[CardId(1147)]
public sealed class BackupSoldier : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Count(card => card.IsMonster) >= 5 &&
        ctx.Board.GraveyardOf(ctx.Owner).Any(Eligible);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(Eligible, min: 1, max: 3, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
    }

    private static bool Eligible(CardInfo card) => card.Kind == MonsterKind.Normal && card.Attack <= 1500;
}
