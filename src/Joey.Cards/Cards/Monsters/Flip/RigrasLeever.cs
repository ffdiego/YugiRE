namespace Joey.Cards;

// "FLIP: Each player selects a card from the other's hand and discards it. Any monster destroying this card
// during battle loses 500 points from its ATK and DEF."
// The original (0058EA30, RE/docs/evidence/v48-rigras.txt) differs from the text: in state 0x80 the FLIP's controller
// discards 1 card of its own hand (005BCDC0(side, 1, 0, 0)), then in state 0x7F the other player discards 1 of its
// own (005BCDC0(other, 1, 0, 1), flag 2 = discarded by the opponent's effect); a side with an empty hand is skipped.
// Each discard goes through the native type-1 hand discard (005A90E0: dlg 0xEB in the type-8 window for the human).
[CardId(1256)]
public sealed class RigrasLeever : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        // The CPU throws away its weakest card: the lowest-ATK monster before any Spell or Trap.
        int Prefer(CardInfo card) => card.IsMonster ? -card.Attack : -5000;
        foreach (int side in new[] { ctx.Owner, ctx.Opponent })
        {
            if (ctx.Board.HandCount(side) == 0) continue;
            var pick = ctx.ChooseFromHandOf(side, _ => true, 1, 1, Prefer) with { Discards = true };
            yield return pick;
            foreach (var card in pick.Chosen) yield return ctx.Discard(card);
        }
    }

    public override (int Attack, int Defense) StatChangeForDestroyer => (-500, -500);
}
