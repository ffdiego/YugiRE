namespace Joey.Cards;

// ""Gazelle the King of Mythical Beasts" + "Berfomet". When this card is destroyed, you can Special
// Summon either "Gazelle the King of Mythical Beasts" or "Berfomet" from your Graveyard, and place it
// on the field face-up in either Attack or Defense position."
// Native primary 0058E4E0 picks from the Graveyard list and summons through 005ADB10 (position
// window 0xF7). The choice is optional ("you can").
[CardId(1241)]
public sealed class ChimeraTheFlyingMythicalBeast : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.From != CardZone.Field || !ctx.Destroyed || ctx.FreeMonsterZones == 0 || !ctx.CanSpecialSummon) yield break;
        var pick = ctx.ChooseFromGraveyard(card => card.CanBeSpecialSummoned &&
            card.Name is "Gazelle the King of Mythical Beasts" or "Berfomet", min: 0, max: 1, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.SpecialSummonAskingPosition(card);
    }
}
