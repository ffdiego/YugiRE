namespace Joey.Cards;

// "FLIP: Select 2 <face-down> Spell or Trap Cards on the field and <destroy / return> them."
// Needs two cards to choose from; the CPU picks the opponent's cards first.
public abstract class SpellTrapPairFlip(bool faceDownOnly, string prompt) : FlipMonster
{
    protected abstract EffectStep Apply(EffectContext ctx, FieldSpellTrap card);

    private bool Eligible(FieldSpellTrap card) => !faceDownOnly || card.FaceDown;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.Board.SpellTraps.Count(Eligible) < 2) yield break;
        int Prefer(FieldSpellTrap card) => card.Side == ctx.Opponent ? 2 : 1;
        // The target step shows the card's text once (formatted with 2), then both picks follow with no text.
        var first = (ctx.ChooseSpellTrap(Eligible, Prefer) with { Prompt = prompt }).OnActivation();
        yield return first;
        if (first.Chosen is not { } one) yield break;
        var second = (ctx.ChooseSpellTrap(card => Eligible(card) && (card.Side, card.Slot) != (one.Side, one.Slot), Prefer) with
            { Prompt = ChooseMonster.SilentPick }).OnActivation();
        yield return second;
        yield return Apply(ctx, one);
        if (second.Chosen is { } two) yield return Apply(ctx, two);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) =>
        ctx.Board.SpellTraps.Count(Eligible) >= 2 && ctx.Board.SpellTrapsOf(ctx.Opponent).Any(Eligible);
}

// "FLIP : Select 2 face-down Spell or Trap Cards on the field and destroy them."
[CardId(585)]
// 00593F80: dlg 0x71.
public sealed class Greenkappa() : SpellTrapPairFlip(faceDownOnly: true,
    "Select @32@0 Spell and/or Trap Cards to destroy.")
{
    protected override EffectStep Apply(EffectContext ctx, FieldSpellTrap card) => ctx.Destroy(card);
}

// "FLIP: Return 2 Spell or Trap Cards on the field to the hands of their owner."
[CardId(1521)]
// 00597270: dlg 0xA1.
public sealed class TornadoBird() : SpellTrapPairFlip(faceDownOnly: false,
    "Select @32@0 Spell and/or Trap Cards to return to your Hand.")
{
    protected override EffectStep Apply(EffectContext ctx, FieldSpellTrap card) => ctx.ReturnToHand(card);
}
