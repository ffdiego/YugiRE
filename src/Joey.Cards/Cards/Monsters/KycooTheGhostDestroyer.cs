namespace Joey.Cards;

// "Each time this card inflicts battle damage to your opponent's Life Points, you can remove up to 2 cards in your
// opponent's Graveyard from play. In addition, as long as this card remains face-up on the field, your opponent
// cannot remove any cards in either Graveyard from play."
// Native: the battle damage routine 00578540 hands the damage to Kycoo (0x5E7); prep 00594F00 asks dlg 0x4F
// ("remove from play a monster from your opponent's Graveyard?", the CPU always accepts) and then picks up to 2
// monsters there (dlg 0x56), as Gravedigger Ghoul does. 00570BB0 is the lock: the Graveyard-banish cards and the
// summon procedure 005AB640 are unavailable to the opponent of a face-up Kycoo.
[CardId(1511)]
public sealed class KycooTheGhostDestroyer : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.CannotBanishFromGraveyards, RuleScope.Opponent)];

    public override IEnumerable<EffectStep> OnBattleDamageInflicted(EffectContext ctx, DuelEventView e)
    {
        if (!ctx.Board.CanBanishFromGraveyards(ctx.Owner) ||
            !ctx.Board.GraveyardOf(ctx.Opponent).Any(card => card.IsMonster)) yield break;
        var ask = ctx.Confirm() with { Question = "Do you wish to remove from play a monster from your opponent's Graveyard?" };
        yield return ask;
        if (!ask.Accepted) yield break;
        var pick = ctx.ChooseFromOpponentGraveyard(card => card.IsMonster, min: 1, max: 2, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Banish(card);
    }
}
