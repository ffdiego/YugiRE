namespace Joey.Cards;

// "Every time a card is sent to the Graveyard, inflict 300 points of Direct Damage to its owner's Life
// Points per card." Any card going to a Graveyard while this is face-up: used Spells, discards, destroyed
// monsters and Spell/Trap cards; each card is its own trigger.
[CardId(1306)]
public sealed class SkullInvitation : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.CardSentToGraveyard) yield return ctx.Damage(e.Side, 300);
    }
}

// "As long as this card remains face-up on the field, any card sent to the Graveyard is removed from play."
[CardId(1107)]
public sealed class BanisherOfTheLight : EffectMonster
{
    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.BanishInsteadOfGraveyard)];
}

// "For each Spell Card that you discard from your hand, inflict 500 points of Direct Damage to your
// opponent's Life Points." Every discard (cost, effect or the End Phase hand limit); a used Spell is no discard.
[CardId(1324)]
public sealed class TypeZeroMagicCrusher : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.CardSentToGraveyard && e.Discarded && e.Side == ctx.Owner && e.Card is { IsSpell: true })
            yield return ctx.Damage(ctx.Opponent, 500);
    }
}

// "You can inflict 500 points of damage per card to your opponent's Life Points when your opponent's cards
// are discarded to the Graveyard by the effects of Spell, Trap or Effect Monster Cards."
// Each discard that is not the End Phase hand limit; the owner is asked.
[CardId(1038)]
public sealed class MagicThorn : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.CardSentToGraveyard || !e.Discarded || e.EffectOfSide is null || e.Side != ctx.Opponent) yield break;
        var ask = ctx.Confirm();
        yield return ask;
        if (ask.Accepted) yield return ctx.Damage(ctx.Opponent, 500);
    }
}

// "Every time you discard from your hand, your opponent must also discard the same number of cards from
// his/her hand." One card per discard, chosen by the opponent.
[CardId(1142)]
public sealed class ForcedRequisition : TrapCard
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.CardSentToGraveyard || !e.Discarded || e.Side != ctx.Owner ||
            ctx.Board.HandCount(ctx.Opponent) == 0) yield break;
        var pick = ctx.ChooseFromHandOf(ctx.Opponent, _ => true, min: 1, max: 1, card => -card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Discard(card);
    }
}
