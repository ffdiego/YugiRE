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
