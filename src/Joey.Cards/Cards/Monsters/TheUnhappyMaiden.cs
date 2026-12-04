namespace Joey.Cards;

// "When this card is sent to the Graveyard as a result of battle, the Battle Phase for that turn ends
// immediately." Native 0058CFA0 issues opcode 0x37 with 1 (end of the Battle Phase).
[CardId(1044)]
public sealed class TheUnhappyMaiden : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.DestroyedByBattle) yield return ctx.EndBattlePhase();
    }
}
