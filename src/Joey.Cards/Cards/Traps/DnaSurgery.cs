namespace Joey.Cards;

// "Select 1 Type of monster. As long as this card remains on the field, all face-up Monster Cards will be treated as the Type
// you selected."
// Native: offered at the prompt after the opponent's Draw Phase draw, then a Type menu (jam replay 23-27: 0x88 with the Type).
// The App has no Type menu yet; see ChooseFieldMonsterType.
[CardId(1145)]
public sealed class DnaSurgery : EventResponseTrap
{
    public override bool RespondsTo(EffectContext ctx, DuelEventView e) =>
        e is { Kind: DuelEventKind.CardsDrawn, DuringDrawPhase: true } && e.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnEvent(EffectContext ctx, DuelEventView e) => [new ChooseFieldMonsterType(ctx.Owner)];

    public override IReadOnlyList<FieldRuleEffect> FieldRules => [new(FieldRule.TreatMonstersAsType)];
}
