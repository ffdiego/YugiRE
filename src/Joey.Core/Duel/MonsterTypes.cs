using Joey.Cards;

namespace Joey.Core;

public sealed partial class Duel
{
    private Func<int, int?>? typeChooser;

    /// <summary>Installs who picks the Type for a type-choosing effect (a replay supplies the original's pick); null leaves it to the duel.</summary>
    public void UseTypeChooser(Func<int, int?>? chooser) => typeChooser = chooser;

    /// <summary>The Type a face-up monster is treated as: its own, unless a face-up card says otherwise.</summary>
    internal int EffectiveMonsterType(int side, Card monster)
    {
        int type = monster.ClassCode;
        foreach (var source in FieldRuleSources().Where(SourceInEffect))
            foreach (var effect in source.Behavior.FieldRules)
            {
                if (effect.Rule != FieldRule.TreatMonstersAsType) continue;
                if (effect.Affects == RuleScope.EquippedMonster
                        ? !equipment.Any(link => ReferenceEquals(link.Card, source.Card) && ReferenceEquals(link.TargetCard, monster)) ||
                          CardEffectsNegated(source.Card, source.Owner)
                        : !Affects(effect, source.Owner, side)) continue;
                int treated = effect.MonsterType > 0 ? effect.MonsterType : Modifier<ChosenTypeModifier>(source.Card)?.Type ?? 0;
                if (treated > 0) type = treated;
            }
        return type;
    }

    private int ChooseMonsterType(ChooseFieldMonsterType choose)
    {
        if (typeChooser?.Invoke(choose.Chooser) is { } picked && picked is >= 1 and <= 20) return picked;
        // Default: the Type most common among the face-up monsters, Insect (10) when there are none.
        var counts = new Dictionary<int, int>();
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (Monsters[side, slot] is { } m && !MonsterFaceDown[side, slot]) counts[m.ClassCode] = counts.GetValueOrDefault(m.ClassCode) + 1;
        return counts.Count == 0 ? 10 : counts.OrderByDescending(pair => pair.Value).First().Key;
    }
}
