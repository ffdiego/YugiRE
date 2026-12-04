namespace Joey.Cards;

// "You may treat the Normal Summon of this card as a Special Summon. If you select Special Summon, your opponent
// may select a Monster Card from his/her Graveyard and Special Summon the monster to the field."
// Native: availability 005830B0 (the opponent has a monster that can be Special Summoned from the Graveyard, a free
// zone and Special Summons allowed); primary 00590870 lets the opponent pick it (005BCF40, nothing picked: nothing
// happens), summons it (005BCFC0) and the opponent picks its position (005ADB10). Taking the effect is the choice of
// a Special Summon; the CPU does not hand its opponent a monster.
[CardId(1520)]
public sealed class Gilasaurus : EffectMonster
{
    public override IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e)
    {
        if (e.SpecialSummon || e.FlipSummon || ctx.Board.SummonsLocked[ctx.Opponent] ||
            ctx.FreeMonsterZonesOf(ctx.Opponent) == 0 || !ctx.Board.GraveyardOf(ctx.Opponent).Any(Revivable)) yield break;
        var ask = ctx.Confirm() with { CpuAccepts = false };
        yield return ask;
        if (!ask.Accepted) yield break;
        var pick = new ChooseFromZone(ctx.Opponent, ctx.Opponent, CardZone.Graveyard, Revivable, 0, 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card, toSide: ctx.Opponent);
    }

    private static bool Revivable(CardInfo card) => card.IsMonster && card.CanBeSpecialSummoned;
}
