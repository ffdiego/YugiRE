namespace Joey.Cards;

// Token monsters are DAT cards (Insect Monster, Kuriboh, Sheep and Slime Tokens). The native engine
// treats IDs 0x780-0x783 apart (for example 00576B30 and 00578030); here they only leave the field.
[CardId(1920, 1923)]
public sealed class TokenMonster : MonsterCard
{
    public override bool IsToken => true;
}

// Scapegoat: "The tokens cannot be used as a Tribute for a Tribute Summon." Multiply: "These tokens
// cannot be used as Tribute Monsters" (applied here to Tribute Summons only, like the Sheep).
[CardId(1921, 1922)]
public sealed class UntributableToken : MonsterCard
{
    public override bool IsToken => true;
    public override bool CannotBeTributedForSummon => true;
}
