namespace Joey.Cards;

// "This card can only be activated during your opponent's Battle Step. Negate the attack of 1 monster and select another 1
// of your opponent's face-up monsters and have it attack. If the new targeted attacking monster is in face-up Defense
// Position, change it to Attack Position."
// Native (RE/docs/evidence/c-batch-1211c.txt): availability 005831F0 answers an opponent's attack declaration (event 0x480)
// whose attacker is targetable (0056C510); candidate 0057B0E0 is another opponent's face-up targetable monster (field pick
// 00597520 with its dlg text); primary 0058DCC0 negates the attack (command 0x35), turns the new monster to Attack Position
// if it is in Defense (005751E0) and has it attack the same target, or directly when there was none (commands 0x33/0x34).
[CardId(1529)]
public sealed class DarkSpiritOfTheSilent : AttackResponseTrap
{
    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Attacker.Side != ctx.Owner && !attack.Attacker.Shielded &&
        ctx.Board.Monsters.Any(monster => Candidate(monster, attack));

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        // The CPU sends the weakest one.
        var pick = ctx.ChooseMonster(monster => Candidate(monster, attack), monster => -monster.Attack).OnActivation();
        yield return pick;
        if (pick.Chosen is not { } next) yield break;
        if (next.InDefensePosition) yield return ctx.ChangePosition(next);
        yield return ctx.ReplaceAttacker(next);
    }

    private static bool Candidate(FieldMonster monster, AttackView attack) =>
        monster.Side == attack.Attacker.Side && !monster.FaceDown && !monster.Shielded && monster.Slot != attack.Attacker.Slot;
}
