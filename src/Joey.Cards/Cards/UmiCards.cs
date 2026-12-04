namespace Joey.Cards;

// Cards that depend on "Umi" (333) being the active field (native 0056B220(0x14D): a face-up Umi in a Field Zone).

// The Legendary Fisherman: "When "Umi" is face-up on the field, this card is unaffected by any Spell Cards and cannot
// be attacked by your opponent's monsters." Native 0056C460 (Spell immunity) and 0056BD80 (attack target).
[CardId(1326)]
public sealed class TheLegendaryFisherman : MonsterCard
{
    public override bool UnaffectedBySpells(IReadOnlyList<FieldSpellTrap> spellTraps) =>
        BoardView.FieldIsActive(spellTraps, UmiCards.Umi);

    public override bool CannotBeAttacked(IReadOnlyList<FieldSpellTrap> spellTraps) =>
        BoardView.FieldIsActive(spellTraps, UmiCards.Umi);
}

// Deepsea Warrior: "When "Umi" is face-up on the field, this card is unaffected by any Spell Cards." (0056C460)
[CardId(1329)]
public sealed class DeepseaWarrior : MonsterCard
{
    public override bool UnaffectedBySpells(IReadOnlyList<FieldSpellTrap> spellTraps) =>
        BoardView.FieldIsActive(spellTraps, UmiCards.Umi);
}

// Tornado Wall: "This card can only be activated when "Umi" is active on the field. As long as "Umi" remains face-up
// on the field, any damage to your Life Points becomes 0. When "Umi" is destroyed or removed from the field, this card
// is also destroyed." Availability 00582BE0 checks Umi; the native battle damage calculation (005B8210, and the CPU
// preview 005B0F40) zeroes the Battle Damage of a player with a face-up Tornado Wall while Umi is active, so effect
// damage is not prevented in this game.
[CardId(1423)]
public sealed class TornadoWall : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => BoardView.FieldIsActive(ctx.Board.SpellTraps, UmiCards.Umi);

    public override bool PreventsBattleDamageToController(EffectContext ctx) =>
        BoardView.FieldIsActive(ctx.Board.SpellTraps, UmiCards.Umi);

    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind == DuelEventKind.CardSentToGraveyard && e.Card?.Id == UmiCards.Umi &&
            !BoardView.FieldIsActive(ctx.Board.SpellTraps, UmiCards.Umi) && ctx.SelfSpellTrap is { FaceDown: false } self)
            yield return ctx.Destroy(self);
    }
}

public static class UmiCards
{
    public const ushort Umi = 333;
}
