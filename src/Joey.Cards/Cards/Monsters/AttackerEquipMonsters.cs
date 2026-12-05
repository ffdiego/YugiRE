namespace Joey.Cards;

// P190 (RE/docs/evidence/c03-gilfer-kiseitai.txt): when the opponent's monster attacks this face-down Defense Position
// monster (availability 00582140), it becomes an Equip Card on the attacker and the damage calculation is cancelled
// (primary 0058CDF0: moved to a free Spell & Trap Zone of its controller by 00575750 and linked by 00574990; with no
// free zone it is destroyed through 00577840). Mandatory, no question.
public abstract class AttackerEquipMonster : EffectMonster
{
    public override IEnumerable<EffectStep> OnAttackedFaceDown(EffectContext ctx)
    {
        if (ctx.SelfOnField is { } self && ctx.BattleAttacker is { } attacker && attacker.Side != ctx.Owner)
            yield return ctx.EquipFromField(self, attacker);
    }
}

// "... During each of your opponent's Standby Phases, increase your Life Points by half of the ATK of the monster
// equipped with this card." The Standby part is read from the card text (its native routine was not located).
[CardId(1170)]
public sealed class Kiseitai : AttackerEquipMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Opponent || ctx.SelfSpellTrap is null || ctx.LinkedMonster is not { } equipped)
            yield break;
        if (equipped.Attack / 2 > 0) yield return ctx.GainLifePoints(ctx.Owner, equipped.Attack / 2);
    }
}

// "... The equipped monster and this card are destroyed during your opponent's next Standby Phase. Your opponent then
// receives Direct Damage equal to the equipped monster's ATK." The ATK is read before the destruction; the Standby
// part is read from the card text (its native routine was not located).
[CardId(735)]
public sealed class BlastSphere : AttackerEquipMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Opponent || ctx.SelfSpellTrap is not { } self ||
            ctx.LinkedMonster is not { } equipped || ctx.Board.Turn <= self.EquippedTurn)
            yield break;
        int damage = equipped.Attack;
        yield return ctx.Destroy(self);
        yield return ctx.Destroy(equipped);
        yield return ctx.Damage(ctx.Opponent, damage);
    }
}
