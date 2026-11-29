namespace Joey.Cards;

// "This monster may attack your opponent's Life Points directly."
public abstract class DirectAttacker : EffectMonster
{
    public override bool AttacksDirectlyPast(FieldMonster opponentMonster) => true;
}

[CardId(386)] public sealed class MysticLamp : DirectAttacker;
[CardId(396)] public sealed class Leghul : DirectAttacker;
[CardId(397)] public sealed class Ooguchi : DirectAttacker;
[CardId(421)] public sealed class JinzoNumber7 : DirectAttacker;
[CardId(487)] public sealed class RainbowFlower : DirectAttacker;
[CardId(634)] public sealed class QueensDouble : DirectAttacker;

// "You can Inflict Direct Damage to your opponent's Life Points with this card if the only
// Attributes of Monster Cards on your opponent's side of the field are EARTH, WATER, or FIRE."
[CardId(812)]
public sealed class AlligatorsSwordDragon : EffectMonster
{
    public override bool AttacksDirectlyPast(FieldMonster opponentMonster) =>
        opponentMonster.FaceDown || opponentMonster.Card.Attribute is CardAttribute.Earth or CardAttribute.Water or CardAttribute.Fire;
}

// "This card cannot attack a player directly. Each time this card destroys a monster in
// battle, decrease the ATK of this card by 200 points."
[CardId(1523)]
public sealed class ZombyraTheDark : EffectMonster
{
    public override bool CannotAttackDirectly => true;
    public override (int Attack, int Defense) StatChangeOnDestroying => (-200, 0);
}
