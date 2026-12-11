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

        string root = Path.Combine(Path.GetTempPath(), "joey-overlay-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "data", "J", "duel"));
        try
        {
            string dat = Path.Combine(root, "fixture.dat");
            DatToolChecks.WriteDat(dat, [
                (@"j\duel\board.bmp", new byte[] { 1, 2, 3 }, 3u),
                (@"j\duel\board.txt", new byte[] { 4 }, 1u),
            ]);
            File.WriteAllBytes(Path.Combine(root, "data", "J", "duel", "BOARD.bmp"), [9, 9]);
            File.WriteAllBytes(Path.Combine(root, "data", "J", "duel", "board.txt"), [8]);
            File.WriteAllBytes(Path.Combine(root, "data", "J", "duel", "extra.bmp"), [7]);
            var overlay = new Joey.LookAndFeel.Enhanced.EnhancedLookAndFeel
                { SpriteOverlayDirectory = Path.Combine(root, "data") }.CreateResourceOverlay();
            using var archive = new Archive(dat) { Overlay = overlay };
            check(archive.Read(@"j\duel\board.bmp").SequenceEqual(new byte[] { 9, 9 }) &&
                  archive.Read(@"j\duel\board.txt").SequenceEqual(new byte[] { 4 }) &&
                  overlay.Replaced(archive).SequenceEqual([@"j\duel\board.bmp"]),
                "Enhanced data/ overlay replaces a sprite of the same path (any case), not manifests or new paths");
            overlay.Paused = true;
            check(archive.Read(@"j\duel\board.bmp").SequenceEqual(new byte[] { 1, 2, 3 }),
                "A paused overlay reads the DAT's own bytes");
        }
        finally { Directory.Delete(root, true); }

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
