namespace Joey.Cards;

// "Playing this card when you have a Lord of D. card face-up on the field allows you to play up to
// 2 Dragon-Type cards from your hand as a Special Summon."
// Native availability 00580360: a free zone, Special Summons allowed, a face-up "Lord of D." on
// either field (005699C0) and a Dragon (type 1) in the hand that may be Special Summoned. The
// primary 00587F90 summons them one at a time, up to 2, through 005ADB10 (position window 0xF7).
[CardId(966)]
public sealed class TheFluteOfSummoningDragon : SpellCard
{
    private const int Dragon = 1;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.CanSpecialSummon && ctx.FreeMonsterZones > 0 && LordOfDOnField(ctx) &&
        ctx.Board.HandHas(ctx.Owner, IsDragon);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        if (!LordOfDOnField(ctx)) yield break;
        // Native 00587F90: OK with dlg 0x24 ("Dragon", dlg 0x1F5), one Dragon and its position; then, while another
        // can come, the yes/no dlg 0x23 before the second.
        for (int summoned = 0; summoned < 2; summoned++)
        {
            if (!ctx.CanSpecialSummon || ctx.FreeMonsterZones == 0 || !ctx.Board.HandHas(ctx.Owner, IsDragon)) yield break;
            if (summoned > 0)
            {
                var another = ctx.Confirm() with { Question = "Do you wish to @2Special-Summon@0 another monster?" };
                yield return another;
                if (!another.Accepted) yield break;
            }
            var pick = ctx.ChooseFromHand(IsDragon, min: 1, max: 1, card => card.Attack) with
            {
                Prompt = summoned == 0 ? "As a @2Special Summon@0, select @2Dragon@0 from your hand." : null
            };
            yield return pick;
            if (pick.Chosen.Count == 0) yield break;
            yield return ctx.SpecialSummonAskingPosition(pick.Chosen[0]);
        }
    }

    private static bool IsDragon(CardInfo card) => card.IsMonster && card.MonsterType == Dragon && card.CanBeSpecialSummoned;

    private static bool LordOfDOnField(EffectContext ctx) =>
        new[] { ctx.Owner, ctx.Opponent }.Any(side =>
            ctx.Board.MonstersOf(side).Any(monster => !monster.FaceDown && monster.Card.Name == "Lord of D."));
}
