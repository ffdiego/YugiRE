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
if (historicalCards)
{
var weak = new Card(1, 1, "Weak", "", (1u << 20) | (4u << 25) | (100u << 9));
var strong = new Card(2, 2, "Strong", "", (1u << 20) | (4u << 25) | (200u << 9));
var sparks = new Card(3, 342, "Sparks", "", 21u << 20);
var ookazi = new Card(4, 345, "Ookazi", "", 21u << 20);
var demo = new DemoDuel([weak, strong, weak, strong, weak, sparks, ookazi]);
Check(!TurnFixture.Summon(demo, 0, 0, 0, false, out _) && demo.Hand.Count == 5, "Reject incompatible zone without hand mutation");
Check(!TurnFixture.Summon(demo, 0, 1, 0, true, out _), "Reject inactive side");
Check(!TurnFixture.Summon(demo, 0, 0, 5, true, out _), "Reject invalid zone");
Check(TurnFixture.Summon(demo, 1, 0, 0, true, out _) && demo.Hand.Count == 4, "Summon from hand");
Check(!TurnFixture.Summon(demo, 0, 0, 1, true, out _), "Only one demo normal summon per turn");
Check(!demo.BeginBattle(out _), "No first-turn battle");
Check(demo.Draw(out _) && demo.Hand.Count == 5 && demo.DeckCount(0) == 3, "Draw conserves deck and hand cards");
Check(!demo.Draw(out _), "No second draw same turn");
Check(demo.Play(2, out _) && demo.Life[1] == 7800 && demo.Graveyard(0).Count == 1, "Sparks damages opponent and enters graveyard");
Check(demo.Play(2, out _) && demo.Life[1] == 7000, "Ookazi damages opponent by 800");
Check(!demo.Play(0, out _), "Unsupported effects leave cards in hand");
demo.NextTurn();
Check(demo.ActivePlayer == 1 && demo.Hand.Count == 5, "Turns expose the active local player's hand");
Check(TurnFixture.Summon(demo, 0, 1, 0, true, out _) && demo.BeginBattle(out _), "Other player can summon and enter battle");
Check(!demo.Attack(0, -1, out _), "Monsters block direct attack");
Check(demo.Attack(0, 0, out _) && demo.Life[1] == 6000 && demo.Monsters[1, 0] == null && demo.Monsters[0, 0] == strong, "Weaker attacker destroyed and owner takes difference");
demo.NextTurn();
Check(demo.BeginBattle(out _) && demo.Attack(0, -1, out _) && demo.Life[1] == 4000, "Direct attack damages LP");
Check(!demo.Attack(0, -1, out _), "Attacker cannot attack twice");
Check(demo.EndBattle(out _) && demo.IsMainPhase2 && !demo.CanDraw &&
      !demo.CanBeginBattle && !demo.CanAttack(0) && !demo.EndBattle(out _),
      "Main Phase 2 follows Battle without reopening attacks or the normal draw");
demo.NextTurn();
Check(!demo.IsMainPhase2 && demo.CanDraw && demo.CanBeginBattle,
      "Next turn restores its own draw and Battle Phase eligibility");
var equal = new DemoDuel([weak, weak, weak]);
TurnFixture.Summon(equal, 0, 0, 0, true, out _); equal.NextTurn(); TurnFixture.Summon(equal, 0, 1, 0, true, out _); equal.BeginBattle(out _);
Check(equal.Attack(0, 0, out _) && equal.Monsters[0, 0] == null && equal.Monsters[1, 0] == null && equal.Life[0] == 8000, "Equal attack destroys both without damage");
var zero = new Card(20, 20, "Zero ATK test monster", "", (1u << 20) | (4u << 25));
var zeroBattle = new DemoDuel([zero, zero, zero]);
TurnFixture.Summon(zeroBattle, 0, 0, 0, true, out _); zeroBattle.NextTurn(); TurnFixture.Summon(zeroBattle, 0, 1, 0, true, out _); zeroBattle.BeginBattle(out _);
Check(zeroBattle.Attack(0, 0, out _) && zeroBattle.Monsters[0, 0] != null && zeroBattle.Monsters[1, 0] != null && zeroBattle.Graveyard(0).Count == 0 && zeroBattle.Graveyard(1).Count == 0 && zeroBattle.Life[0] == 8000 && zeroBattle.Life[1] == 8000, "Native zero-ATK tie preserves both monsters and LP");
Check(!zeroBattle.Attack(0, 0, out _), "Zero-damage attack still spends the attack allowance");
var winning = new DemoDuel([strong, weak, weak, sparks, ookazi]);
TurnFixture.Summon(winning, 0, 0, 0, true, out _); winning.NextTurn(); TurnFixture.Summon(winning, 0, 1, 0, true, out _); winning.NextTurn(); winning.BeginBattle(out _);
// Change the defender fixture to exercise the winning-attacker branch explicitly.
winning.Monsters[1, 0] = weak;
Check(winning.Attack(0, 0, out _) && winning.Life[1] == 7000 && winning.Graveyard(1).Count == 1 && winning.Monsters[0, 0] == strong, "Stronger attacker destroys defender and damages opponent");
var lethal = new DemoDuel([weak, strong, weak, ookazi]);
lethal.Life[1] = 500;
Check(lethal.Play(3, out _) && lethal.Life[1] == 0 && lethal.Winner == 0, "Spell damage saturates at zero and declares winner");
int finalTurn = lethal.Turn; lethal.NextTurn();
Check(lethal.Turn == finalTurn && !lethal.BeginBattle(out _), "Game over locks turn and battle progression");
foreach (int defense in new[] { 500, 1000, 2000 })
{
    var wall = new Card(7, 7, "Wall", "", (1u << 20) | (4u << 25) | (uint)(defense / 10));
    var defenseDuel = new DemoDuel([weak, wall, weak]);
    TurnFixture.Summon(defenseDuel, 0, 0, 0, true, out _); defenseDuel.NextTurn(); TurnFixture.Summon(defenseDuel, 1, 1, 0, true, out _);
    defenseDuel.NextTurn(); defenseDuel.NextTurn(); // Position changes become legal on its next own turn.
    Check(TurnFixture.ChangePosition(defenseDuel, 0, out _) && !TurnFixture.ChangePosition(defenseDuel, 0, out _), $"Defense {defense}: position changes once per turn");
    defenseDuel.BeginBattle(out _);
    Check(!defenseDuel.Attack(0, 0, out _) && !TurnFixture.ChangePosition(defenseDuel, 0, out _), $"Defense {defense}: cannot attack or change position during battle");
    defenseDuel.NextTurn(); defenseDuel.BeginBattle(out _);
    Check(defenseDuel.Attack(0, 0, out _) && defenseDuel.Monsters[0, 0] != null && (defenseDuel.Monsters[1, 0] == null) == (defense < 1000) && defenseDuel.Life[0] == (defense > 1000 ? 7000 : 8000) && defenseDuel.Life[1] == 8000, $"ATK 1000 against DEF {defense}: correct casualties and damage");
}
var warrior = new Card(9, 9, "Warrior", "", (15u << 20) | (100u << 9) | 100u);
var sword = new Card(10, 300, "Legendary Sword", "", 22u << 20);
var equipped = new DemoDuel([warrior, strong, weak, sword]);
Check(!equipped.Equip(3, 0, 0, out _) && equipped.Hand.Count == 4, "Cannot equip empty zone; preserve hand");
TurnFixture.Summon(equipped, 0, 0, 0, true, out _);
Check(equipped.Equip(2, 0, 0, out _) && equipped.AttackValue(0, 0) == 1300 && equipped.DefenseValue(0, 0) == 1300 && equipped.EquipmentCards.Count == 1, "Sword grants Warrior +300/+300 and occupies a spell zone");
equipped.NextTurn(); TurnFixture.Summon(equipped, 1, 1, 0, true, out _);
Check(!equipped.Equip(2, 1, 0, out _) && equipped.Hand.Count == 3, "Sword rejects non-Warrior");
Check(equipped.Equip(2, 0, 0, out _) && equipped.AttackValue(0, 0) == 1600, "Sword can target enemy Warrior and bonuses stack");
equipped.BeginBattle(out _); equipped.Attack(0, 0, out _);
Check(equipped.Monsters[0, 0] == null && equipped.EquipmentCards.Count == 0 && equipped.Graveyard(0).Count == 2 && equipped.Graveyard(1).Count == 1, "Destroyed target cleans both owners' equipment to their graveyards");
equipped.NextTurn(); TurnFixture.Summon(equipped, 0, 0, 0, true, out _);
Check(equipped.AttackValue(0, 0) == 2000, "Reused monster slot does not inherit equipment bonus");
var empty = new DemoDuel([]);
Check(empty.Draw(out _) && empty.Winner == 1, "Drawing from empty deck ends demo");
Check(!empty.Draw(out _) && !empty.Play(0, out _), "No actions after game over");
}
GraphicsTests.Run(Check, Reject);
DuelArtworkPolicyChecks.Run(Check, Reject);
NativeRngTests.Run(Check);
CpuDeckSelectionTests.Run(Check);
CpuDifficultyProgressionTests.Run(Check);
NativeDefaultQueuePacketTests.Run(Check);
ActionQueueChecks.Run(Check);
ActionTraceProjectionChecks.Run(Check);
QueuedDirectAttackChecks.Run(Check);
QueuedEndTurnChecks.Run(Check);
QueuedTargetedAttackChecks.Run(Check);
if (historicalCards) QueuedBattleFlipChecks.Run(Check);
if (historicalCards) QueuedBattlePenguinChecks.Run(Check);
if (historicalCards) QueuedBattleManEaterChecks.Run(Check);
if (historicalCards) QueuedBattleRecruiterChecks.Run(Check);
CardModifierChecks.Run(Check);
ActionPresentationGateChecks.Run(Check);
CommandScopedPresentationChecks.Run(Check);
DifferentialNormalSummonTests.Run(Check,
    Environment.GetEnvironmentVariable("YUGIRE_DIFFERENTIAL_FIXTURES"));
DeckTests.Run(Check, Reject);
if (historicalCards) SummonTests.Run(Check);
NormalSummonCinematicChecks.Run(Check);
if (historicalCards) NormalMonsterPlayabilityChecks.Run(Check);
if (historicalCards) FlipMonsterChecks.Run(Check);
if (historicalCards) PositionChangeEffectChecks.Run(Check);
if (historicalCards) BubonicVerminChecks.Run(Check);
if (historicalCards) CardConsolidationChecks.Run(Check);
if (historicalCards) FlipSpellTrapSelectionChecks.Run(Check);
if (historicalCards) RoyalCommandSuppressionChecks.Run(Check);
if (historicalCards) FlipSuppressionIntegrationChecks.Run(Check);
if (historicalCards) FlipDeckFlowChecks.Run(Check);
if (historicalCards) FlipBanishBurnChecks.Run(Check);
if (historicalCards) ImmortalThunderChecks.Run(Check);
if (historicalCards) DimensionalWarriorChecks.Run(Check);
if (historicalCards) GraveyardBanishSummonChecks.Run(Check);
if (historicalCards) RitualSearcherChecks.Run(Check);
if (historicalCards) MonsterWipeChecks.Run(Check);
if (historicalCards) SpellTrapWipeChecks.Run(Check);
if (historicalCards) FusionChecks.Run(Check);
if (historicalCards) SummonTrapChecks.Run(Check);
if (historicalCards) AttackTrapChecks.Run(Check);
if (historicalCards) AttackNegationTrapChecks.Run(Check);
if (historicalCards) CardSelectionChecks.Run(Check);
if (historicalCards) DeckSearcherChecks.Run(Check);
if (historicalCards) BattleRecruiterChecks.Run(Check);
if (historicalCards) BattleDamageEffectRuleChecks.Run(Check);
if (historicalCards) QueuedBattleCalculationChecks.Run(Check);
if (historicalCards) QueuedHayabusaChecks.Run(Check);
if (historicalCards) QueuedSummonSelfDestructionChecks.Run(Check);
if (historicalCards) QueuedGoblinAttackForceChecks.Run(Check);
if (historicalCards) QueuedAttackRestrictionMonsterChecks.Run(Check);
if (historicalCards) BattleGraveyardEffectChecks.Run(Check);
if (historicalCards) GraveyardArrivalRuleChecks.Run(Check);
if (historicalCards) RevivalJamDecisionChecks.Run(Check);
if (historicalCards) NativeP168EvidenceChecks.Run(Check);
if (historicalCards) HaneHaneChecks.Run(Check);
if (historicalCards) MorphingJar2Checks.Run(Check);
if (historicalCards) ExodiaChecks.Run(Check);
if (historicalCards) DestinyBoardChecks.Run(Check);
LookAndFeelChecks.Run(Check);
CursorLegalityChecks.Run(Check);
DebugOverlayChecks.Run(Check);
NativeCursorActionSelectorChecks.Run(Check, Reject);
NativeJoeyReactionChecks.Run(Check);
NativeReactionPlaybackChecks.Run(Check);
NativeOpeningBustChecks.Run(Check);
NativeResultBustChecks.Run(Check);
NativeJoeyCinematicRoutingChecks.Run(Check);
NativeVoiceAudioChecks.Run(Check, Reject);
NativeDuelAudioCueChecks.Run(Check);
DuelSoundAssetChecks.Run(Check);
NativePresentationChecks.Run(Check);
NativeFieldAttributeDispositionChecks.Run(Check);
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
if (historicalCards) HandActionTests.Run(Check);
if (historicalCards) InfiniteCardsTests.Run(Check);
if (historicalCards) QueuedInsectBarrierChecks.Run(Check);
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
    if (historicalCards) FusionChecks.RunCatalog(cards, Check);
    CpuDeckSelectionTests.RunWithArchive(archive, cards, Check);
    DifferentialNormalSummonTests.RunWithCatalog(cards, Check,
        Environment.GetEnvironmentVariable("YUGIRE_DIFFERENTIAL_FIXTURES"));
    if (historicalCards) SummonTests.OperatorTribute(cards, Check);
    if (historicalCards) NormalMonsterPlayabilityChecks.RunWithCatalog(cards, Check);
    if (historicalCards) TypeFieldSpellChecks.RunWithCatalog(cards, Check);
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
if (historicalCards) FieldSpellChecks.Run(Check);
if (historicalCards) AttributeFieldSpellChecks.Run(Check);
if (historicalCards) TypeFieldSpellChecks.Run(Check);
if (historicalCards) MonsterBattleRuleChecks.Run(Check);
if (historicalCards) CountedMonsterAttributeChecks.Run(Check);
if (historicalCards) EquipmentChecks.Run(Check);
if (historicalCards) QueuedEquipmentChecks.Run(Check);
if (historicalCards) FixedEquipmentLifecycleChecks.Run(Check);
if (historicalCards) DynamicEquipmentLifecycleChecks.Run(Check);
if (historicalCards) TimedEquipmentAndQueuedLpChecks.Run(Check);
if (historicalCards) QueuedCardDestructionChecks.Run(Check);
if (historicalCards) QueuedStandbyLifeChecks.Run(Check);
if (historicalCards) QueuedStandbyPositionChecks.Run(Check);
if (historicalCards) QueuedDrawSpellChecks.Run(Check);
if (historicalCards) QueuedMonsterWipeChecks.Run(Check);
if (historicalCards) QueuedTemporaryStatChecks.Run(Check, args.FirstOrDefault());
if (historicalCards) QueuedSpellTrapWipeChecks.Run(Check);
if (historicalCards) QueuedTargetedSpellTrapChecks.Run(Check);
if (historicalCards) QueuedMonsterFlipTargetChecks.Run(Check);
DuelConsoleChecks.Run(Check);
DuelConsoleHandSelectionChecks.Run(Check);
DuelConsoleLabEditChecks.Run(Check);
DuelConsoleLegalChecks.Run(Check);
DuelConsoleScriptChecks.Run(Check);
DuelConsoleTargetedChecks.Run(Check);
DuelConsoleTraceChecks.Run(Check);
DuelConsoleFlipSelectionChecks.Run(Check);
DuelConsoleFieldSelectionChecks.Run(Check);
if (historicalCards) QueuedGraveyardRecoveryChecks.Run(Check);
if (historicalCards) QueuedDeckSearchChecks.Run(Check);
if (historicalCards) QueuedDeckRecruitmentChecks.Run(Check);
if (historicalCards) QueuedSameNameRecruitmentChecks.Run(Check);
if (historicalCards) QueuedGraveyardRevivalChecks.Run(Check);
if (historicalCards) QueuedRitualSearchChecks.Run(Check);
if (historicalCards) QueuedRitualSummonChecks.Run(Check, args.FirstOrDefault());
if (historicalCards) QueuedFlipDeckFlowChecks.Run(Check);
if (historicalCards) QueuedFlipFieldChecks.Run(Check);
if (historicalCards) QueuedFlipBanishBurnChecks.Run(Check);
if (historicalCards) QueuedMorphingJar2Checks.Run(Check);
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
