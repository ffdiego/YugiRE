using Joey.Core;
using System.Security.Cryptography;
using System.Text;

bool historicalCards = Environment.GetEnvironmentVariable("YUGIRE_HISTORICAL_CARD_TESTS") == "1";
int passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); passed++; Console.WriteLine("PASS " + name); }
void Reject(Action action, string name)
{
    try { action(); } catch (InvalidDataException) { Check(true, name); return; }
    throw new Exception("Expected rejection: " + name);
}
byte[] compressed = Convert.FromHexString("DF6C696E652FEEF15F78BF2E626D700D0AEEF77900F9F3");
Check(Encoding.ASCII.GetString(Archive.Decode(compressed, 34)) == "line/line_x.bmp\r\nline/line_y.bmp\r\n", "Known LZSS literal and overlapping-reference fixture");
Reject(() => Archive.Decode(compressed[..^1], 34), "Reject truncated compressed input");
Reject(() => Archive.Decode([..compressed, 0], 34), "Reject compressed trailing data");
Reject(() => Archive.Decode([], -1), "Reject negative output allocation");
Reject(() => Archive.Decode([], 17 * 1024 * 1024), "Reject oversized output allocation");
string malformed = Path.Combine(Path.GetTempPath(), "joey-dat-" + Guid.NewGuid() + ".dat");
try
{
    File.WriteAllBytes(malformed, Encoding.ASCII.GetBytes("BADMAGIC0000"));
    Reject(() => { using var a = new Archive(malformed); }, "Reject invalid DAT signature");
    using (var writer = new BinaryWriter(File.Create(malformed)))
    {
        writer.Write(Encoding.ASCII.GetBytes("KCEJYUGI")); writer.Write(1u);
    }
    Reject(() => { using var a = new Archive(malformed); }, "Reject truncated DAT index");
    using (var writer = new BinaryWriter(File.Create(malformed)))
    {
        writer.Write(Encoding.ASCII.GetBytes("KCEJYUGI")); writer.Write(1u);
        writer.Write(new byte[256]); writer.Write(280u); writer.Write(1u); writer.Write(1u);
    }
    Reject(() => { using var a = new Archive(malformed); }, "Reject payload beyond EOF");
    using (var writer = new BinaryWriter(File.Create(malformed)))
    {
        writer.Write(Encoding.ASCII.GetBytes("KCEJYUGI")); writer.Write(1u);
        var name = new byte[256];
        name[0] = 0x16; // Nibble-swapped ASCII 'a'.
        writer.Write(name); writer.Write(280u); writer.Write(3u); writer.Write(3u);
        writer.Write(new byte[] { 1, 2, 3 });
    }
    using (var boundedArchive = new Archive(malformed))
    {
        Reject(() => boundedArchive.Read("a", 2), "Archive enforces a caller's uncompressed byte limit");
        Check(boundedArchive.Read("a", 3).SequenceEqual(new byte[] { 1, 2, 3 }),
            "Archive accepts a stored entry at the uncompressed byte limit");
    }
}
finally { File.Delete(malformed); }
DatToolChecks.Run(Check);
HdCardFaceChecks.Run(Check);
GraphicsTests.Run(Check, Reject);
DuelArtworkPolicyChecks.Run(Check, Reject);
NativeRngTests.Run(Check);
CpuDeckSelectionTests.Run(Check);
CpuDifficultyProgressionTests.Run(Check);
NativeDefaultQueuePacketTests.Run(Check);
ActionQueueChecks.Run(Check);
ActionTraceProjectionChecks.Run(Check);
OnlineSnapshotChecks.Run(Check);
OnlineMatchChecks.Run(Check);
OnlineServerChecks.Run(Check);
QueuedDirectAttackChecks.Run(Check);
QueuedEndTurnChecks.Run(Check);
QueuedTargetedAttackChecks.Run(Check);
CardModifierChecks.Run(Check);
FusionDeckChoiceChecks.Run(Check);
CardActivationChecks.Run(Check);
ActionPresentationGateChecks.Run(Check);
CommandScopedPresentationChecks.Run(Check);
DifferentialNormalSummonTests.Run(Check,
    Environment.GetEnvironmentVariable("YUGIRE_DIFFERENTIAL_FIXTURES"));
DeckTests.Run(Check, Reject);
NormalSummonCinematicChecks.Run(Check);
if (historicalCards) NormalMonsterPlayabilityChecks.Run(Check);
if (historicalCards) GraveyardBanishSummonChecks.Run(Check);
if (historicalCards) BattleDamageEffectRuleChecks.Run(Check);
if (historicalCards) QueuedBattleCalculationChecks.Run(Check);
if (historicalCards) QueuedHayabusaChecks.Run(Check);
if (historicalCards) QueuedSummonSelfDestructionChecks.Run(Check);
if (historicalCards) QueuedGoblinAttackForceChecks.Run(Check);
if (historicalCards) GraveyardArrivalRuleChecks.Run(Check);
if (historicalCards) DestinyBoardChecks.Run(Check);
LookAndFeelChecks.Run(Check);
NativeYesNoDialogChecks.Run(Check);
NativeCoinCallDialogChecks.Run(Check);
NativeDiscardCountDialogChecks.Run(Check);
NativeRitualDialogChecks.Run(Check);
NativeTargetPromptChecks.Run(Check);
FusionPositionChecks.Run(Check);
RitualOrderChecks.Run(Check);
NativeWindowDragChecks.Run(Check);
NativeListScrollBarChecks.Run(Check);
CursorLegalityChecks.Run(Check);
DebugOverlayChecks.Run(Check);
NativeCursorActionSelectorChecks.Run(Check, Reject);
NativeJoeyReactionChecks.Run(Check);
NativeReactionPlaybackChecks.Run(Check);
NativeReactionBankChecks.Run(Check);
NativeOpeningBustChecks.Run(Check);
NativeJankenChecks.Run(Check);
NativeResultBustChecks.Run(Check);
NativeJoeyCinematicRoutingChecks.Run(Check);
NativeVoiceAudioChecks.Run(Check, Reject);
NativeDuelAudioCueChecks.Run(Check);
DuelSoundAssetChecks.Run(Check);
NativePresentationChecks.Run(Check);
NativeFieldAttributeDispositionChecks.Run(Check);
NativeFieldPoseTransitionChecks.Run(Check);
NativePositionDialogChecks.Run(Check);
NativeFieldAttributePixelChecks.Run(Check);
NativePlacementChecks.Run(Check, Reject);
NativeFusionChecks.Run(Check, Reject);
NativeDisabledChainChecks.Run(Check, Reject);
LiveDisabledChainChecks.Run(Check);
NativeCardStatusCompositionChecks.Run(Check, Reject);
NativeSelectionManifestChecks.Run(Check, Reject);
NativeFusionResourceChecks.Run(Check, Reject);
NativeGeneralFusionEffectChecks.Run(Check, Reject);
NativeFusionCardTimelineChecks.Run(Check);
NativeFusionPlaybackChecks.Run(Check);
NativeEffectCommandRoutingChecks.Run(Check, Reject);
NativeContextEffectChecks.Run(Check);
LiveAffectChecks.Run(Check, Reject);
NativeAlternativeActivationChecks.Run(Check);
NativeLayerFontChecks.Run(Check, Reject);
NativeHelpChecks.Run(Check);
NativeHelpProducerChecks.Run(Check);
NativeVijaChecks.Run(Check, Reject);
NativeLifeDeltaChecks.Run(Check);
NativeTurnNoticeChecks.Run(Check, Reject);
NativeNoticeProjectionChecks.Run(Check);
NativeSelectionOriginChecks.Run(Check);
NativeBankEffectChecks.Run(Check, Reject);
NativeEquipmentTravelChecks.Run(Check, Reject);
NativeBreakScatterChecks.Run(Check);
NativeBreakFieldReviewChecks.Run(Check);
NativeCoinPassChecks.Run(Check, Reject);
NativeCoinResourceChecks.Run(Check, Reject);
NativeCoinExtraChecks.Run(Check);
NativeExclusionDrawChecks.Run(Check, Reject);
LiveExclusionChecks.Run(Check);
NativeSurfaceCopyChecks.Run(Check);
NativeIntensityPixelChecks.Run(Check);
NativeSourceAlphaPixelChecks.Run(Check);
NativeSurfaceColorLayoutChecks.Run(Check);
NativePackedAlphaPixelChecks.Run(Check);
NativeQuadScanlineChecks.Run(Check, Reject);
NativeRotatedQuadChecks.Run(Check);
NativeSwordAngleChecks.Run(Check);
if (historicalCards) ActivationEffectChecks.Run(Check);
// Insect Barrier is a card class now (C06); QueuedInsectBarrierChecks is retired.
if (historicalCards) QueuedDarkDoorChecks.Run(Check);
if (args.Length > 0)
{
    using var archive = new Archive(args[0]);
    Check(BitmapInfo.Read(archive.Read(MenuResources.Background)) == new BitmapInfo(800, 600), "Original menu background dimensions");
    Check(BitmapInfo.Read(archive.Read(MenuResources.Normal)) == new BitmapInfo(400, 250), "Original menu button atlas dimensions");
    Check(MenuResources.Load(archive).Buttons == new SceneSprite("menu_?_ani0.bmp", 200, 320), "Original menu scene position");
    Check(archive.Entries.Count == 3568, "Original archive index count");
    Check(Convert.ToHexString(SHA256.HashData(archive.Read(@"bin#\card_id.bin"))).Equals("A36CDE2192FA85D9CCBCDB0DDB8BA8494A5199EA31D11A50A70B5FD32BF5879C"), "Original ID resource hash");
    Check(Convert.ToHexString(SHA256.HashData(archive.Read(@"bin#\card_nameeng.bin"))).Equals("74848D0B2CD7D5FAC7A767075BD5B01E0366183CE934AFA6070CE24394A24032"), "Original names resource hash");
    var cards = Catalog.Load(archive);
    CpuDeckSelectionTests.RunWithArchive(archive, cards, Check);
    DifferentialNormalSummonTests.RunWithCatalog(cards, Check,
        Environment.GetEnvironmentVariable("YUGIRE_DIFFERENTIAL_FIXTURES"));
    if (historicalCards) NormalMonsterPlayabilityChecks.RunWithCatalog(cards, Check);
    Check(NormalSummonRules.RequiresSpecialSummon(cards.Single(c => c.Id == 812)) &&
        NormalSummonRules.RequiresSpecialSummon(cards.Single(c => c.Id == 363)) &&
        NormalSummonRules.RequiresSpecialSummon(cards.Single(c => c.Id == 56)) &&
        !NormalSummonRules.RequiresSpecialSummon(cards.Single(c => c.Id == 0)),
        "Original Fusion, Ritual and Great Moth require special summons; Blue-Eyes does not");
    if (args.Length > 1) DeckTests.Original(args[1], cards, Check);
    var listResources = CardListResources.Load(archive);
    Check(listResources.AllPosition.X == 214 && listResources.AllPosition.Y == 531 &&
        listResources.JoeyPosition.X == 664 && listResources.JoeyPosition.Y == 530,
        "Original All cards and Joey filter positions");
    Check(BitmapInfo.Read(archive.Read(CardListResources.All)) == new BitmapInfo(120, 69) &&
        BitmapInfo.Read(archive.Read(CardListResources.Joey)) == new BitmapInfo(127, 70),
        "Original pool filter sprite dimensions");
    var packs = archive.Read(@"bin#\card_pack.bin");
    var gameCards = CardListResources.ForPacks(cards, packs);
    Check(gameCards.Count == 771 && CardListResources.ForPacks(cards, packs, 1).Count == 155 &&
        CardListResources.ForPacks(cards, packs, 2).Count == 315 && CardListResources.ForPacks(cards, packs, 4).Count == 350,
        "Original per-game counts include overlap: union is 771, not 820");
    var allArtwork = CardArtwork.Load(archive, cards);
    Check(gameCards.All(c => !allArtwork.For(c)!.StartsWith(@"card\token_", StringComparison.OrdinalIgnoreCase)),
        "Original pack membership excludes shared token placeholders");
    Check(listResources.Grid == new CardGrid(225, 110) && listResources.Previous.X == 408 && listResources.Previous.Y == 565 &&
        listResources.Next.X == 549 && listResources.Next.Y == 565, "Original grid and pagination sprite positions");
    Check(BitmapInfo.Read(archive.Read(CardListResources.Frame)) == new BitmapInfo(58, 80) &&
        BitmapInfo.Read(archive.Read(CardListResources.Left)) == new BitmapInfo(49, 23) &&
        BitmapInfo.Read(archive.Read(CardListResources.Digits)) == new BitmapInfo(120, 21), "Original frame, arrow and digit atlas dimensions");
    var alphabetical = CardListResources.Sort(cards, archive.Read(@"bin#\card_sorteng.bin"));
    Check(alphabetical.Take(6).Select(c => c.Name).SequenceEqual(new[] { "30,000-Year White Turtle", "4-Starred Ladybug of Doom",
        "7 Colored Fish", "7 Completed", "Abyss Flower", "Acid Crawler" }), "Original English ranks yield alphabetical card names");
    Check(alphabetical.Count == cards.Count && alphabetical.Select(c => c.Index).ToHashSet().SetEquals(cards.Select(c => c.Index)) &&
        alphabetical[^1].Name.Length == 0, "Alphabetical view retains variants and unnamed records");
    var artwork = CardArtwork.Load(archive, cards);
    Check(artwork.Count == cards.Count, "Original artwork manifest covers every non-sentinel record with matching ID");
    Check(artwork.For(cards.Single(c => c.Id == 0)) == @"card\LOB001.bmp", "Blue-Eyes artwork uses explicit manifest mapping");
    Check(artwork.For(cards.Single(c => c.Id == 762)) == @"card\PSV003.bmp", "Parasite artwork uses explicit manifest mapping");
    Check(archive.Entries.Where(e => e.Name.StartsWith(@"card\", StringComparison.OrdinalIgnoreCase) && e.Name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase))
        .All(e => BitmapInfo.Read(archive.Read(e.Name)) == new BitmapInfo(200, 290)), "Original card BMP dimensions including shared placeholders");
    Check(cards.Count == 1114, "Non-sentinel records retained including variants");
    Check(cards.Single(c => c.Id == 0).Name == "Blue-Eyes White Dragon", "ID zero is valid");
    Check(cards.Single(c => c.Id == 762).Name == "Parasite Paracide", "Known card identity");
    Check(cards.Single(c => c.Id == 0).Attack == 3000 && cards.Single(c => c.Id == 0).Defense == 2500, "Known monster base stats");
}
if (args.Length > 0)
{
    using var traceArchive = new Archive(args[0]);
    DeckTraceChecks.Run(Check,traceArchive);
}
else DeckTraceChecks.Run(Check);
if (historicalCards) CountedMonsterAttributeChecks.Run(Check);
if (historicalCards) DynamicEquipmentLifecycleChecks.Run(Check);
if (historicalCards) QueuedStandbyPositionChecks.Run(Check);
if (historicalCards) QueuedDrawSpellChecks.Run(Check);
DuelConsoleChecks.Run(Check);
DuelConsoleHandSelectionChecks.Run(Check);
DuelConsoleLabEditChecks.Run(Check);
DuelConsoleLegalChecks.Run(Check);
DuelConsoleScriptChecks.Run(Check);
DuelConsoleTraceChecks.Run(Check);
YdrReplayChecks.Run(Check);
DuelConsoleFlipSelectionChecks.Run(Check);
DuelConsoleFieldSelectionChecks.Run(Check);
if (historicalCards) QueuedRitualSummonChecks.Run(Check, args.FirstOrDefault());
if (historicalCards) QueuedGraveyardBanishSummonChecks.Run(Check);
if (historicalCards) ElementalBattleAttributeChecks.Run(Check);
if (historicalCards) ElementalPositionRuleChecks.Run(Check);
if (historicalCards) EffectPilotChecks.Run(Check);
SandboxDuelChecks.Run(Check);
CpuDuelChecks.Run(Check);
AiRankingChecks.Run(Check);
AiCombatChecks.Run(Check);
AiAttributeChecks.Run(Check);
AiSequenceChecks.Run(Check);
AiCandidateSearchChecks.Run(Check);
AiCombatCorpusChecks.Run(Check);
LabCaptureChecks.Run(Check);
if (args.Length > 0)
{
    using var attributeArchive = new Archive(args[0]);
    if (historicalCards) CountedMonsterAttributeChecks.RunCatalog(Check, attributeArchive);
    CpuDuelChecks.RunCatalog(Check, attributeArchive);
    AiAttributeChecks.RunCatalog(Check,attributeArchive);
    AiCandidateSearchChecks.RunCatalog(Check,attributeArchive);
}
Console.WriteLine($"{passed} checks passed.");
