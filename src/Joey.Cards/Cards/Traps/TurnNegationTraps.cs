namespace Joey.Cards;

// P171 (native primary 0058B5E0, availability 005818C0): Traps that answer the activation of one kind of card and
// negate every card of that kind on the field for the rest of the turn. Availability: World Suppression a Field
// Spell (class 0x16, subtype 2), Mystic Probe a Continuous Spell (0x16, 4), Metal Detector a Continuous Trap
// (0x15, 4), Armored Glass an equip event (0x680). The preparation marks each face-up card of the kind (record 0xB1)
// and the resolution raises the turn flag (records 0x15-0x18).
public abstract class TurnNegationTrap(NegatedCardKind kind) : TrapCard
{
    protected abstract bool Answers(CardInfo activated);

    public override bool CanActivate(EffectContext ctx) => ctx.PreviousLink is { IsMonsterEffect: false } link && Answers(link.Card);

    // The CPU negates the opponent's cards only.
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.PreviousLink?.Side == ctx.Opponent;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.NegateCardsThisTurn(kind);
    }
}

// Armored Glass (1136) shares this base, but is not a class yet: the console/App Equip Spells are activated outside
// the chain, and the engine has no response window after an equip (native event 0x680), so it would never be offered.

// "You can activate this card when a Field Spell Card is activated. Negate the Field Spell Card during the turn this
// card is activated."
[CardId(1137)]
public sealed class WorldSuppression() : TurnNegationTrap(NegatedCardKind.FieldSpells)
{
    protected override bool Answers(CardInfo activated) => activated.IsSpell && activated.SpellSubtype == 2;
}

// "You can activate this card when a Continuous Spell Card is activated. Negate all Continuous Spell Cards during
// the turn this card is activated."
[CardId(1138)]
public sealed class MysticProbe() : TurnNegationTrap(NegatedCardKind.ContinuousSpells)
{
    protected override bool Answers(CardInfo activated) => activated.IsSpell && activated.SpellSubtype == 4;
}

// "You can activate this card when a Continuous Trap Card is activated. Negate all Continuous Trap Cards during the
// turn this card is activated."
[CardId(1139)]
public sealed class MetalDetector() : TurnNegationTrap(NegatedCardKind.ContinuousTraps)
{
    protected override bool Answers(CardInfo activated) => activated.IsTrap && activated.SpellSubtype == 4;
}
