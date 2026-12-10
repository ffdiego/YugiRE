namespace Joey.Cards;

// "Offer 1 monster on your side of the field as a Tribute. Select 1 Insect-Type monster from your
// Deck that is 1 Level higher than the Tribute monster and Special Summon it on the field in
// face-up Attack Position or face-down Defense Position. The Deck is then shuffled."
// The Tribute is the activation cost. The primary 0058F1A0 summons through 005ADB10: the
// position window (0xF7) offers face-up Attack or face-down Defense.
[CardId(1318)]
public sealed class InsectImitation : SpellCard
{
    private const int Insect = 10;

    public override bool CanActivate(EffectContext ctx) => ctx.CanTribute && ctx.Board.MonstersOf(ctx.Owner).Any();

    // The Deck is hidden from card code, so the CPU does not gamble a Tribute on it.
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var tribute = (ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -monster.Attack) with
            { IgnoresShield = true, Prompt = "Designate one of your monsters that you wish to offer as tribute." }).OnActivation();
        yield return tribute;
        if (tribute.Chosen is not { } offered) yield break;
        yield return ctx.Tribute(offered).OnActivation();
        int level = offered.Card.Level + 1;
        var pick = ctx.ChooseFromDeck(card => card.IsMonster && card.MonsterType == Insect && card.Level == level &&
            card.CanBeSpecialSummoned, min: 1, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card, defenseFaceDown: true);
        yield return ctx.ShuffleDeck(ctx.Owner);
    }
}
