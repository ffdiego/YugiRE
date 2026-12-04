namespace Joey.Cards;

// "Reduce the ATK of an opponent's monster attacking this card to 0. This effect can be used only once. The card's
// owner chooses when to activate this effect." Native 00585310 / 0057F6F0: offered while face-up and the attack
// target, with the attacker still targetable; the effect sets the attacker's ATK to 0 (opcode 0x3A). Once used, it
// stays used until this card leaves the field.
public abstract class AttackZeroGuardian : AttackedMonsterEffect
{
    public sealed override bool OnceWhileOnField => true;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        if (attack.Attacker.Attack > 0)
            yield return ctx.ChangeStats(attack.Attacker, -attack.Attacker.Attack);
    }
}

[CardId(370)] public sealed class SangaOfTheThunder : AttackZeroGuardian;
[CardId(371)] public sealed class Kazejin : AttackZeroGuardian;
[CardId(372)] public sealed class Suijin : AttackZeroGuardian;
