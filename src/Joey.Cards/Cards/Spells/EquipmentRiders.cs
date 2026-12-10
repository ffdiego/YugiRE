namespace Joey.Cards;

// Equip Spells with an effect when they are sent from the field to the Graveyard. The bonus itself is the
// EquipmentEffects entry; these classes add the rider. OnLeftField runs for any way out of the field, so each
// rider first checks that the card did reach its Graveyard.
public abstract class EquipGraveyardRider : CardBehavior
{
    public sealed override IEnumerable<EffectStep> OnLeftField(EffectContext ctx) =>
        ctx.SelfInOwnGraveyard() is { } self ? OnSentToGraveyardFromField(ctx, self) : [];

    protected abstract IEnumerable<EffectStep> OnSentToGraveyardFromField(EffectContext ctx, ZoneCard self);
}

// "A monster equipped with this card increases its ATK by 500 points. When this card is sent from the field to
// the Graveyard, inflict 500 points of Direct Damage to your opponent's Life Points."
[CardId(310)]
public sealed class BlackPendant : EquipGraveyardRider
{
    protected override IEnumerable<EffectStep> OnSentToGraveyardFromField(EffectContext ctx, ZoneCard self)
    {
        yield return ctx.Damage(ctx.Opponent, 500);
    }
}

// "... When this card is sent from the field to the Graveyard, it returns to the top of your Deck."
[CardId(313)]
public sealed class HornOfTheUnicorn : EquipGraveyardRider
{
    protected override IEnumerable<EffectStep> OnSentToGraveyardFromField(EffectContext ctx, ZoneCard self)
    {
        yield return ctx.PutInDeck(self, onTop: true);
    }
}

// "... When this card is sent to the Graveyard, place it on top of your Deck."
// Only from the field; whether a discarded copy returns too is open: RE/docs/evidence-requests/sword-of-deep-seated-discard.md.
[CardId(1042)]
public sealed class SwordOfDeepSeated : EquipGraveyardRider
{
    protected override IEnumerable<EffectStep> OnSentToGraveyardFromField(EffectContext ctx, ZoneCard self)
    {
        yield return ctx.PutInDeck(self, onTop: true);
    }
}

// "... When this card is sent from the field to the Graveyard, you can pay 500 Life Points to place it on top of
// your Deck." (Horn of Light, Malevolent Nuzzler)
public abstract class PaidReturnToDeck : EquipGraveyardRider
{
    protected override IEnumerable<EffectStep> OnSentToGraveyardFromField(EffectContext ctx, ZoneCard self)
    {
        if (ctx.Board.LifePoints[ctx.Owner] <= 500) yield break;
        var ask = ctx.Confirm();
        yield return ask;
        if (!ask.Accepted) yield break;
        yield return ctx.LoseLifePoints(500);
        yield return ctx.PutInDeck(self, onTop: true);
    }
}

[CardId(312)] public sealed class HornOfLight : PaidReturnToDeck;
[CardId(320)] public sealed class MalevolentNuzzler : PaidReturnToDeck;

// "A monster equipped with this card increases its ATK by 1000 points. When this card is sent from the field to
// the Graveyard, you can offer 1 monster from the field as a Tribute to place it on top of your Deck."
// The Tribute is one of your own monsters (only Soul Exchange tributes the opponent's). The CPU keeps its monsters.
[CardId(303)]
public sealed class AxeOfDespair : EquipGraveyardRider
{
    protected override IEnumerable<EffectStep> OnSentToGraveyardFromField(EffectContext ctx, ZoneCard self)
    {
        if (!ctx.Board.MonstersOf(ctx.Owner).Any()) yield break;
        // 0057C6E0: dlg 0x17 with the card name.
        var ask = ctx.Confirm() with
        {
            Question = "@2Axe of Despair@0 has been sent to the Graveyard. Do you wish to offer a card to return it to your Deck?",
            CpuAccepts = false,
        };
        yield return ask;
        if (!ask.Accepted) yield break;
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -monster.Attack) with { Prompt = TributePrompt.Text };
        yield return pick;
        if (pick.Chosen is not { } tribute) yield break;
        yield return ctx.Tribute(tribute);
        yield return ctx.PutInDeck(self, onTop: true);
    }
}

// "This card can only be equipped to a monster on your side of the field. The monster equipped with this card
// decreases its ATK and DEF by 500 points. In addition, all the monsters on your opponent's side of the field must
// attack the monster equipped with this card if they choose to attack." The -500 and the own-side rule are the
// EquipmentEffects entry.
[CardId(1058)]
public sealed class RingOfMagnetism : CardBehavior
{
    public override FieldMonster? ForcedAttackTarget(EffectContext ctx, FieldMonster attacker) =>
        attacker.Side == ctx.Opponent && ctx.LinkedMonster is { } equipped && equipped.Side == ctx.Owner
            ? equipped : null;
}

// "This card can only be used to equip Warrior-Type monsters. The equipped monster is treated as Dragon-Type and
// increases the ATK and DEF of the equipped monster by 500 points." The Warrior check and +500/+500 are the
// EquipmentEffects entry; the Type is read again only by later checks (the link stays once it is attached).
[CardId(1550)]
public sealed class DragonicAttack : CardBehavior
{
    private const int Dragon = 1;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } =
        [new(FieldRule.TreatMonstersAsType, RuleScope.EquippedMonster) { MonsterType = Dragon }];
}

// "A non Machine-Type monster equipped with this card cannot attack." The CPU equips it to the opponent's strongest
// monster (EquipmentEffect.Hinders).
[CardId(1047)]
public sealed class ParalyzingPotion : CardBehavior
{
    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) =>
        ctx.LinkedMonster is { } equipped && equipped.Side == attacker.Side && equipped.Slot == attacker.Slot;
}

// "... decreased by N points at each of its Standby Phases": the equipped monster's controller's Standby Phases.
// The amount is the EquipmentEffects AttackPerStandby; the count is kept on the link and ends with it.
public abstract class StandbyDecayEquip : CardBehavior
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.SelfSpellTrap is { } self && ctx.LinkedMonster is { FaceDown: false } monster &&
            ctx.Board.ActivePlayer == monster.Side)
            yield return ctx.AdvanceEquipStandby(self);
    }
}

// "The ATK of a non Machine-Type monster equipped with this card is decreased by 300 points at each of its
// Standby Phases." Machines are excluded by the EquipmentEffects entry (ExcludedType 7).
[CardId(1046)] public sealed class GermInfection : StandbyDecayEquip;

// "A monster equipped with this card increases its ATK by 700 points. Its ATK is then decreased by 200 points
// at each of its Standby Phases."
[CardId(1060)] public sealed class StimPack : StandbyDecayEquip;
