namespace Joey.Cards;

// "Activate only during your Main Phase 1. Until your next Draw Phase, neither player can Set or activate Spell/Trap Cards."
// Limitation: the Main Phase 1 restriction is not checked (the card is a Normal Spell, so it is played in a Main Phase).
// Jam replay 1092-1099: a Normal Spell whose resolution writes records 072, 086 (twice) and 08F.
[CardId(1312)]
public sealed class ColdWave : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LockSpellTrapsUntilNextDrawPhase();
    }
}
