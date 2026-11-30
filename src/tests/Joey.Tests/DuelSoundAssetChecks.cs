using Joey.LookAndFeel;

internal static class DuelSoundAssetChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var cues = Enum.GetValues<DuelSoundCue>();
        check(cues.Select(DuelSoundAssets.Effect).Distinct().Count() == cues.Length &&
            cues.All(c=>DuelSoundAssets.Effect(c).StartsWith(DuelSoundAssets.InternalPrefix)),
            "V18: distinct named effect resources");
        check(DuelSoundAssets.Effect(DuelSoundCue.Activation).EndsWith("magic_active.wav") &&
            DuelSoundAssets.Effect(DuelSoundCue.CardOpen).EndsWith("card_open.wav") &&
            DuelSoundAssets.Effect(DuelSoundCue.Damage).EndsWith("damage.wav") &&
            DuelSoundAssets.Effect(DuelSoundCue.Heal).EndsWith("life_up.wav") &&
            DuelSoundAssets.Effect(DuelSoundCue.DiceBounce).EndsWith("dice.wav"),
            "V18: semantic resource adapter");
        check(DuelSoundAssets.DuelMusic(8000, 8000)==DuelSoundAssets.StreamPrefix+"m_duel2.wav" &&
            DuelSoundAssets.DuelMusic(8000, 5000)==DuelSoundAssets.StreamPrefix+"m_yuri.wav" &&
            DuelSoundAssets.DuelMusic(5000, 8000)==DuelSoundAssets.StreamPrefix+"m_furi.wav" &&
            DuelSoundAssets.DuelMusic(8000, 5001)==DuelSoundAssets.StreamPrefix+"m_duel2.wav" &&
            DuelSoundAssets.DuelMusic(8000, 8000, nativeMode: 3)==DuelSoundAssets.StreamPrefix+"m_duel1.wav",
            "V18: duel music by Life Point difference and mode (0044C320, stream bank 005F0A30)");
        check(DuelSoundAssets.Music("duel")==DuelSoundAssets.StreamPrefix+"m_duel2.wav" &&
            DuelSoundAssets.Music("cards")==DuelSoundAssets.Music("menu") &&
            DuelSoundAssets.Music("coin-review") is null,
            "V18: screen music, not isolated reviews");
    }
}
