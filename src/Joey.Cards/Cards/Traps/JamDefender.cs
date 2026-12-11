namespace Joey.Cards;

// "Each time a monster on your opponent's side of the field attacks a monster on your side of the field and you have
// "Revival Jam" face-up on the field, you can change the attack target to "Revival Jam"."
// Native (RE/docs/evidence/c-batch-1211.txt): availability 00582C70 answers an attack declaration (event 0x480) by an
// opponent's monster on one of the owner's monsters while the owner has a face-up Revival Jam (0x57D, 00569820);
// candidate 0057C100 is an own face-up Revival Jam other than the attacked monster; primary 0058DBD0 redirects the
// attack to it (005B9170 command 0x33). As a Continuous Trap it is offered again at each attack while face-up.
[CardId(1428)]
public sealed class JamDefender : AttackResponseTrap
{
    private const int RevivalJam = 1405;

    public override bool ActivatesAgainWhileFaceUp => true;

    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Target is { } target && target.Side == ctx.Owner && attack.Attacker.Side != ctx.Owner &&
        ctx.Board.Monsters.Any(monster => Candidate(ctx, monster, target));

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        if (attack.Target is not { } target) yield break;
        var jam = ctx.ChooseMonster(monster => Candidate(ctx, monster, target), monster => monster.Defense).OnActivation();
        yield return jam;
        if (jam.Chosen is { } chosen) yield return ctx.RedirectAttack(chosen);
    }

    private static bool Candidate(EffectContext ctx, FieldMonster monster, FieldMonster target) =>
        monster.Side == ctx.Owner && !monster.FaceDown && monster.Card.Id == RevivalJam && monster.Slot != target.Slot;
}
