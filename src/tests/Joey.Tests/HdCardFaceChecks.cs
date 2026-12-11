using Joey.Cards;
using Joey.Core;
using Joey.LookAndFeel.Enhanced.CardFaces;
using Joey.Tools;

/// <summary>Enhanced look and feel: HD artwork mapping and the DAT-derived card face (no GPU needed).</summary>
static class HdCardFaceChecks
{
    public static void Run(Action<bool, string> check)
    {
        check(HdArtCli.Normalize("Red-Eyes B. Dragon") == HdArtCli.Normalize("Red Eyes B Dragon") &&
              HdArtCli.Normalize("Harpie's Brother") == "harpiesbrother",
            "hd-art map normalizes punctuation, spacing and case of card names");
        check(HdArtworkStore.Passcode(255) == 37043180 && HdArtworkStore.Passcode(1903) is null,
            "Embedded HD artwork map pairs Dimensional Warrior with D.D. Warrior's passcode; unmatched stays unmapped");
        check(new HdArtworkStore(Path.Combine(Path.GetTempPath(), "joey-no-hd-art-" + Guid.NewGuid().ToString("N")))
                .ArtworkPath(new Card(0, 255, "Dimensional Warrior", "", 0)) is null,
            "A card without a cached HD image falls back to the DAT artwork");

        // Warrior (class 15), Level 4, ATK 1200 / DEF 1000, EARTH (5).
        uint warrior = 5u << 29 | 4u << 25 | 15u << 20 | 120u << 9 | 100u;
        var face = CardFaceModel.From(new Card(0, 255, "Dimensional Warrior", "Text.\r\n", warrior));
        check(face.Frame == CardFrame.Effect && face.TypeLine == "[Warrior/Effect]" && face.Level == 4 &&
              face.Attribute == CardAttribute.Earth && face.Attack == 1200 && face.Defense == 1000 &&
              face.Description == "Text.",
            "Card face decodes an Effect Warrior from the DAT properties and the subtype catalog");
        // Equip Spell: class 22, subtype 3 (bits 17-19).
        var equip = CardFaceModel.From(new Card(0, 1, "Equip", "", 22u << 20 | 3u << 17));
        check(equip.Frame == CardFrame.Spell && !equip.IsMonster && equip.SpellSubtype == 3 && equip.TypeLine is null,
            "Card face keeps a Spell's subtype and prints no Type line");
    }
}
