namespace Joey.Cards;

// "As long as this card remains face-up on the field, destroy all Flip Summoned monsters of Level 2 or lower. At
// that time, their effects are not activated."
// Native: the primary (00583F30) does nothing; the Flip Summon procedure (005AC990, stage 2) checks for a face-up
// Goblin Fan (005699C0(0x2AE)) after the flip of a monster of Level 2 or lower, shows the Fan (0x1E notice) and
// destroys the monster (00577840); the procedure then ends, so neither the FLIP effect nor the summon's response
// window follows.
[CardId(686)]
public sealed class GoblinFan : TrapCard
{
    public override bool DestroysFlipSummoned(EffectContext ctx, FieldMonster monster) => monster.Card.Level <= 2;
}
