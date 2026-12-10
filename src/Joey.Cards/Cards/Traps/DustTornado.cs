namespace Joey.Cards;

// "Destroy 1 Spell or Trap Card on your opponent's side of the field. You can then Set 1 Spell or Trap
// Card from your hand."
// Native: the target filter 0057B4D0 takes an opposing Spell & Trap or Field Spell zone; the primary
// 0058A2C0 destroys it (state 0x80), then, with a Spell/Trap in hand and a free zone, asks the human
// dlg 0x2D (the CPU never Sets) and Sets the card picked from the hand (005BCEE0, 005796C0).
[CardId(1094)]
public sealed class DustTornado : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => card.Side == ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(card => card.Side == ctx.Opponent, card => card.FaceDown ? 2 : 1).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        yield return ctx.Destroy(chosen);

        if (!ctx.Board.HandHas(ctx.Owner, IsSpellOrTrap)) yield break;
        var ask = ctx.Confirm() with { Question = "Do you wish to set Spell/Trap cards on the Field?", CpuAccepts = false };
        yield return ask;
        if (!ask.Accepted) yield break;
        // 005BCEE0 (005BCC70 kind 6, 005A9D20): OK dlg 0x2E, then the card is clicked in the hand.
        var pick = ctx.ChooseFromHand(IsSpellOrTrap, min: 1, max: 1, card => 0) with
            { Prompt = "Select the Spell/Trap cards that you wish to set on the Field." };
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SetFromHand(card);
    }

    private static bool IsSpellOrTrap(CardInfo card) => card.IsSpell || card.IsTrap;
}
