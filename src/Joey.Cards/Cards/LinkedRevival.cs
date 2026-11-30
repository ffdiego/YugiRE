namespace Joey.Cards;

// Revive a monster from the own Graveyard in face-up Attack Position and stay linked to it. Native
// availability 005816E0 (a free zone, Special Summons allowed, a monster in the Graveyard: 00599E30);
// the shared primary 0058A4A0 summons through 005ADA20 (fixed position), then links the card:
// 005747E0 for Call of the Haunted, the equipment 00574990 for Premature Burial. The link destroys
// the card when the monster leaves the field.
internal static class LinkedRevival
{
    public static bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 && ctx.Board.GraveyardOf(ctx.Owner).Any(Revivable);

    // The CPU brings back something worth having on the field.
    public static bool CpuWants(EffectContext ctx) =>
        ctx.Board.GraveyardOf(ctx.Owner).Any(card => Revivable(card) && card.Attack >= 1500);

    public static IEnumerable<EffectStep> Revive(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(Revivable, min: 1, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen)
        {
            var summon = new SpecialSummon(card);
            yield return summon;
            if (summon.Summoned is { } monster) yield return ctx.EquipSelfTo(monster);
        }
    }

    private static bool Revivable(CardInfo card) => card.IsMonster && card.CanBeSpecialSummoned;
}

// "Pay 800 Life Points. Select 1 Monster Card from your Graveyard, Special Summon it on the field in
// face-up Attack Position, and equip it with this card. When this card is destroyed, the monster is
// also destroyed." Availability 00581C90 also needs more than 800 Life Points; the preparation
// 0057C5C0 pays them on activation.
[CardId(1160)]
public sealed class PrematureBurial : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Owner] > 800 && LinkedRevival.CanActivate(ctx);

    public override bool CpuWantsToActivate(EffectContext ctx) => LinkedRevival.CpuWants(ctx);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(800).OnActivation();
        foreach (var step in LinkedRevival.Revive(ctx)) yield return step;
    }

    public override IEnumerable<EffectStep> OnLeftField(EffectContext ctx)
    {
        if (ctx.Destroyed && ctx.LinkedMonster is { } monster) yield return ctx.Destroy(monster);
    }
}

// "Select 1 monster from your Graveyard and Special Summon it in face-up Attack Position. When this
// card is destroyed or removed from the field, the summoned monster is destroyed. If the summoned
// monster is destroyed, this card is also destroyed."
[CardId(1095)]
public sealed class CallOfTheHaunted : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => LinkedRevival.CanActivate(ctx);

    public override bool CpuWantsToActivate(EffectContext ctx) => LinkedRevival.CpuWants(ctx);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => LinkedRevival.Revive(ctx);

    public override IEnumerable<EffectStep> OnLeftField(EffectContext ctx)
    {
        if (ctx.LinkedMonster is { } monster) yield return ctx.Destroy(monster);
    }
}
