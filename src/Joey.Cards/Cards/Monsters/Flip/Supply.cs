namespace Joey.Cards;

// "FLIP: Return 2 Fusion-Material monsters that were sent to the Graveyard as a result of a Fusion Summon to your hand."
// Native P256 (RE/docs/evidence/c12-supply.txt): the candidates are the owner's Graveyard records with the Fusion
// Material flag (00599E30 case 0x5F4); with fewer than 2 nothing happens (00583150, state 0x80). Otherwise the
// owner picks one card and it returns to the hand (00575D50), then picks and returns the second.
[CardId(1524)]
public sealed class Supply : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.Board.FusionMaterialsInGraveyard[ctx.Owner] < 2) yield break;
        for (int pick = 0; pick < 2; pick++)
        {
            var choose = ctx.ChooseFromGraveyard(_ => true, min: 1, max: 1, card => card.Attack) with { OnlySentAsFusionMaterial = true };
            yield return choose;
            foreach (var card in choose.Chosen) yield return ctx.AddToHand(card);
        }
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.FusionMaterialsInGraveyard[ctx.Owner] >= 2;
}
