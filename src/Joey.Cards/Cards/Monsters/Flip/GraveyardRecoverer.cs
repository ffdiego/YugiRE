namespace Joey.Cards;

// "FLIP: Select 1 <Spell/Trap> Card from your Graveyard and return it to your hand."
public abstract class GraveyardRecoverer(Func<CardInfo, bool> filter) : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(filter, min: 1, max: 1, card => 1);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.GraveyardOf(ctx.Owner).Any(filter);
}

[CardId(427)] public sealed class MagicianOfFaith() : GraveyardRecoverer(card => card.IsSpell);
[CardId(101)] public sealed class MaskOfDarkness() : GraveyardRecoverer(card => card.IsTrap);
