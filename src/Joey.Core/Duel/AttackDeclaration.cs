namespace Joey.Core;

/// <summary>An attack as declared: who attacks with what, and at what (no defender for a direct attack).</summary>
public sealed record DemoAttackDeclaration(
    int AttackingPlayer, int AttackerZone, Card Attacker,
    int TargetZone, Card? Defender)
{
    public bool DirectAttack => TargetZone == -1;
}
