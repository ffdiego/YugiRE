namespace Joey.Cards;

// "Any Equip Card this card is equipped with is automatically destroyed."
// The Equip Card is attached first (its link, bonus and events), then destroyed as the monster's trigger.
[CardId(1351)]
public sealed class GearfriedTheIronKnight : EffectMonster
{
    public override IEnumerable<EffectStep> OnEquipped(EffectContext ctx, DuelEventView e)
    {
        if (e.SpellTrap is { } equip) yield return ctx.Destroy(equip);
    }
}
