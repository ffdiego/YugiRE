namespace Joey.Cards;

// "After activation, this card is used to equip a face-up monster. The monster equipped with this card increases its
// ATK and DEF by 300 points. When attacking with a monster equipped with this card, you can further increase its ATK
// by an amount equal to half the ATK of your target."
// Metalzoa / Red-Eyes Black Metal Dragon: "can only be Special Summoned from your Deck ... by offering "Zoa" /
// "Red-Eyes B. Dragon" equipped with "Metalmorph" as a Tribute."
// Activation 00584500 with availability 0057A470 (any face-up monster a card may target). Equipped to Zoa (0x186) or
// Red-Eyes B. Dragon (0x51), it can be used again (0057F360): the monster is its controller's, Special Summons are
// allowed, the metal form (0x187 / 0x2E5) is in the Deck and a Monster Zone is free (or the Tribute's own).
[CardId(657)]
public sealed class Metalmorph : TrapCard
{
    private const ushort Zoa = 390, Metalzoa = 391, RedEyesBDragon = 81, RedEyesBlackMetalDragon = 741;

    public override bool StaysFaceUpAfterResolving => true;
    public override bool ActivatesAgainWhileFaceUp => true;

    public override int EquippedAttackerBonus(int targetAttack) => targetAttack / 2;

    public override bool CanActivate(EffectContext ctx) => ctx.LinkedMonster is { } equipped
        ? MetalForm(equipped) is ushort form && equipped.Side == ctx.Owner && !equipped.FaceDown &&
          ctx.CanTribute && ctx.CanSpecialSummon && ctx.Board.DeckHas(ctx.Owner, card => card.Id == form)
        : ctx.SelfSpellTrap is not { FaceDown: false } && ctx.Board.Monsters.Any(Equippable);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (ctx.LinkedMonster is { } equipped)
        {
            if (MetalForm(equipped) is not ushort form) yield break;
            yield return ctx.Tribute(equipped).OnActivation();
            var metal = ctx.ChooseFromDeck(card => card.Id == form, min: 1, max: 1, card => card.Attack);
            yield return metal;
            foreach (var card in metal.Chosen) yield return ctx.SpecialSummonAskingPosition(card);
            yield return ctx.ShuffleDeck(ctx.Owner);
            yield break;
        }
        // The CPU equips its own strongest monster, Zoa or Red-Eyes B. Dragon first (FUN_005B0150).
        var target = ctx.ChooseMonster(Equippable, monster => monster.Side != ctx.Owner ? -1
            : MetalForm(monster) is not null ? 100000 : monster.Attack) with
            { Prompt = "Designate the monster that you wish to equip." };
        target = target.OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.EquipSelfTo(chosen);
    }

    private static bool Equippable(FieldMonster monster) => !monster.FaceDown && !monster.Shielded;

    private static ushort? MetalForm(FieldMonster monster) => monster.Card.Id switch
    {
        Zoa => Metalzoa,
        RedEyesBDragon => RedEyesBlackMetalDragon,
        _ => null,
    };
}
