namespace Joey.Cards;

// "FLIP: Destroys "Dragon Capture Jar", and turns all face-up Dragon-Type monsters to Attack Position."
// Native 00583BE0: the first stage destroys every face-up Dragon Capture Jar on both sides at once (00576940); only
// when it destroyed one does the effect go on to switch every face-up Dragon in Defense Position to Attack, one
// position change each. Without a face-up Jar nothing happens.
[CardId(39)]
public sealed class DragonPiper : FlipMonster
{
    private const ushort DragonCaptureJar = 328;
    private const int Dragon = 1;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var jars = ctx.Board.SpellTraps.Where(card => !card.FaceDown && card.Card.Id == DragonCaptureJar).ToList();
        if (jars.Count == 0) yield break;
        foreach (var jar in jars) yield return ctx.Destroy(jar);
        foreach (var monster in ctx.Board.Monsters.Where(monster =>
                     !monster.FaceDown && monster.InDefensePosition && monster.Card.MonsterType == Dragon).ToList())
            yield return ctx.ChangePosition(monster);
    }
}
