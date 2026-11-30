namespace Joey.Cards;

// Token monsters are DAT cards (Insect Monster, Kuriboh, Sheep and Slime Tokens). The native engine
// treats IDs 0x780-0x783 apart (for example 00576B30 and 00578030); here they only leave the field.
[CardId(1920, 1921, 1922, 1923)]
public sealed class TokenMonster : MonsterCard
{
    public override bool IsToken => true;
}
