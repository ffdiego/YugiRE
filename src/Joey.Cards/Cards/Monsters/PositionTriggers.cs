namespace Joey.Cards;

// "When this card is changed from Defense Position to Attack Position, return 1 monster on your opponent's side of
// the field to the owner's hand."
// Native 00585D50 returns the opposing monster picked by the trigger (candidate filter 00579C40). Only a face-up
// change of position triggers it here; whether a Flip Summon does is not established.
[CardId(94)]
public sealed class CrassClown : EffectMonster
{
    public override IEnumerable<EffectStep> OnChangedToAttack(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent,
            monster => monster.FaceDown ? 1500 : monster.Attack);
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.ReturnToHand(chosen);
    }
}

// "When this card is changed from Attack Position to Defense Position, you can place any number of cards from your
// hand at the bottom of your Deck in any order you desire."
// Native 0057F5C0/00585B10: the player is asked (dlg 0x1E) when the hand is not empty, then picks the cards one
// at a time; each goes to the bottom in the order picked. The CPU never uses it.
[CardId(496)]
public sealed class YadoKaru : EffectMonster
{
    public override IEnumerable<EffectStep> OnChangedToDefense(EffectContext ctx)
    {
        int hand = ctx.Board.HandCount(ctx.Owner);
        if (hand == 0) yield break;
        var use = ctx.Confirm() with { CpuAccepts = false };
        yield return use;
        if (!use.Accepted) yield break;
        var pick = ctx.ChooseFromHand(_ => true, min: 1, max: hand, _ => 0);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.ReturnHandCardToDeck(card);
    }
}
