namespace Joey.Cards;

// "Select 1 monster. As long as this card remains face-up on the field, the selected monster cannot attack or
// change its battle position except by the effect of a Spell, Trap or Effect Monster Card. When the selected
// monster is destroyed, this card is destroyed."
// Joey offers it when the opponent declares an attack (exodia replay: 0x91 type 5 after 033, then the attack is not
// calculated). The player selects any opponent monster; the attack is negated only when it is the attacker. The destruction link is modeled as an equipment link; the position lock holds the linked monster's position
// against its controller (HoldsPosition, as Dragon Capture Jar).
[CardId(348)]
public sealed class SpellbindingCircle : AttackResponseTrap
{
    public override bool StaysFaceUpAfterResolving => true;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        // The player picks any monster of the opponent (exodia replay 657-665: 008 names slot 1 while slot 0 attacks and the attack goes on).
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent,
            monster => monster.Side == attack.Attacker.Side && monster.Slot == attack.Attacker.Slot ? 2 : 1).OnActivation();
        yield return pick;
        if (pick.Chosen is not { } chosen) yield break;
        yield return ctx.PreventAttack(chosen, whileSourceFaceUp: true);
        yield return ctx.EquipSelfTo(chosen); // destroyed with the selected monster (exodia replay 366-374: Raigeki destroys both)
        if (chosen.Side == attack.Attacker.Side && chosen.Slot == attack.Attacker.Slot) yield return ctx.NegateAttack();
    }

    public override bool HoldsPosition(EffectContext ctx, FieldMonster monster) =>
        ctx.SelfSpellTrap is { } self && ctx.Board.SpellTraps.Any(card => card.Side == self.Side && card.Slot == self.Slot &&
            card.EquippedTo == (monster.Side, monster.Slot));
}
