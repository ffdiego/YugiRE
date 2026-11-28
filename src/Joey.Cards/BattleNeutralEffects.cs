using System.Text.RegularExpressions;

namespace Joey.Cards;

// Battle neutrality from the local DAT text. A face-up monster whose text is
// only Fusion materials, or a single one-shot FLIP clause, has no effect that
// can apply while it attacks, is attacked or stands by. Any persistent or
// destruction-dependent wording keeps the conservative pilot restriction.
public static partial class BattleNeutralEffects
{
    private static readonly string[] PersistentFlipWording =
    [
        "after this card is flipped", "as long as", "destroys this card", "destroying this card",
        "continue", "until", "end of the turn", "during battle", "when it is sent", "when this card is",
    ];

    public static bool IsMaterialsOnlyFusionText(string description) =>
        QuotedMaterials().Replace(description, "").Replace("+", "").Trim().Length == 0;

    public static bool IsOneShotFlipText(string description)
    {
        string text = description.Trim();
        if (!FlipPrefix().IsMatch(text)) return false;
        string lower = text.ToLowerInvariant();
        return !PersistentFlipWording.Any(lower.Contains);
    }

    [GeneratedRegex("\"[^\"]*\"")]
    private static partial Regex QuotedMaterials();

    [GeneratedRegex(@"^FLIP\s*:")]
    private static partial Regex FlipPrefix();
}
