namespace Joey.Cards;

// "FLIP: Destroy 1 Trap Card on the field." The controller picks a Set card (exodia replay 251-263: 008 names it, 075 shows it, 079 destroys a
// Trap); a Spell picked (exodia2 509-516) is only shown and turned face-down again, as Bait Doll does.
[CardId(83)]
public sealed class ReaperOfTheCards : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(card => card.FaceDown && !card.IsFieldSpell,
            card => card.Side == ctx.Owner ? -1 : card.FaceDown ? 2 : 1);
        yield return target;
        if (target.Chosen is { Card.IsTrap: true } chosen) yield return ctx.Destroy(chosen);
    }
}
