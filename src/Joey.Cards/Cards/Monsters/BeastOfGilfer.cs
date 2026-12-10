namespace Joey.Cards;

// "When this card is sent to the Graveyard, it can be treated as an Equip Spell Card and can be used to equip 1
// monster on the field. The ATK of a monster equipped with this card decreases by 500 points."
// Native P219 (RE/docs/evidence/c03-gilfer-kiseitai.txt): the trigger 005965E0 needs a free Spell & Trap Zone of the
// owner (0056A400) and a candidate of the Equip Spell filter 0057A470 (face-up, not shielded); the human is asked
// (dlg 0x42 with the card name) and picks the monster, the CPU always equips an opponent's monster (005B0150).
// The primary 0058E580 moves it from the Graveyard to that zone and links it (00574990).
[CardId(1242)]
public sealed class BeastOfGilfer : EffectMonster
{
    private static bool Candidate(FieldMonster monster) => !monster.FaceDown && !monster.Shielded;

    public override IEnumerable<EffectStep> OnArrivedInGraveyard(EffectContext ctx)
    {
        if (ctx.SelfInOwnGraveyard() is null || ctx.FreeSpellTrapZonesOf(ctx.Owner) == 0 ||
            !ctx.Board.Monsters.Any(Candidate))
            yield break;
        var ask = ctx.Confirm() with
        {
            Question = "@2Beast of Gilfer@0 has been sent to the @2Graveyard@0. Do you wish to @3equip@0 it to a monster on the Field?",
            CpuAccepts = ctx.Board.MonstersOf(ctx.Opponent).Any(Candidate),
        };
        yield return ask;
        if (!ask.Accepted) yield break;
        // 005965E0 state 2: the pick follows the yes with no text.
        var pick = ctx.ChooseMonster(Candidate, monster => (monster.Side == ctx.Opponent ? 10000 : 0) + monster.Attack) with
            { Prompt = ChooseMonster.SilentPick };
        yield return pick;
        if (pick.Chosen is { } target && ctx.SelfInOwnGraveyard() is { } self)
            yield return ctx.EquipFromGraveyard(self, target);
    }
}
