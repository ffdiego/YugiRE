namespace Joey.LookAndFeel;

/// <summary>Raw contextual selection word consumed by help Update/Draw.
/// The high two bits are deliberately excluded from identity comparisons.</summary>
public readonly record struct NativeHelpTarget(ushort Word)
{
    public int Side => Word & 1;
    public int Zone => (Word >> 1) & 31;
    public int Index => (Word >> 6) & 255;
    public int Identity => Word & 0x3fff;
}

/// <summary>0045E3D0/0045E4A0: persistent, update-driven contextual help.
/// Input is the one-update request from 0045E240, not an action queue.
/// Caller supplies native gate facts, 0045C140 anchor and decoded resource size.</summary>
public sealed class NativeHelpTimeline
{
    public const int Layer = 0xf00;
    public int MessageKey { get; private set; } = -1;
    public int Counter { get; private set; }
    public NativeHelpTarget Target { get; private set; }
    public bool Visible => MessageKey >= 0;

    // Each call consumes the request, including a rejected one.
    // A changed request/target closes an existing object for this update;
    // it cannot reopen until a subsequent update.
    public void AdvanceUpdate(int requestKey, NativeHelpTarget currentTarget,
        int localSide, bool native005F2FDC, bool native005F2FE0,
        bool nativeVirtual2C, bool native005664A0Group6)
    {
        if (Counter < 256) Counter += 4;
        if (!native005F2FDC || native005F2FE0)
        {
            MessageKey = -1;
            return;
        }

        if (Visible)
        {
            if (requestKey != MessageKey || currentTarget.Identity != Target.Identity)
                MessageKey = -1;
            return;
        }

        if (requestKey < 0 || (requestKey != 9 && currentTarget.Side != (localSide & 1)))
            return;
        if (!nativeVirtual2C && !native005664A0Group6) return;

        Target = currentTarget;
        MessageKey = requestKey;
        Counter = 0;
    }

    // Geometry only, not a renderer: native virtual +4C and two manifest
    // lookups still need DAT verification. Scale is in 8.8 fixed point.
    public CardBounds? Sample(int anchorX, int anchorY, int handHeightSource,
        int fieldHeightSource, int spriteWidth, int spriteHeight,
        ReadOnlySpan<int> cosine)
    {
        if (!Visible) return null;
        NativeFusionMath.Validate(cosine);
        int sourceHeight = Target.Zone == 11 ? handHeightSource / 2 : fieldHeightSource;
        int y = Math.Max(anchorY - sourceHeight / 2, spriteHeight);
        int x = Math.Min(anchorX, 800 - spriteWidth / 2);
        int scale = Counter < 16 ? NativeFusionMath.C(cosine, Counter * 8 - 128) >> 8 : 256;
        int h = unchecked(spriteHeight * scale) / 256;
        return new CardBounds(x - spriteWidth / 2, y - spriteHeight / 2 - h / 2, spriteWidth, h);
    }
}


/// <summary>The 24 native help messages: key N is row N of duel/help/help.txt (helpNN+1_?.yga).
/// Names follow the manifest's Shift-JIS comments and the English images.</summary>
public enum NativeHelpKey
{
    TributeRequired = 0,             // help01 手モ：生贄が必要
    SetThisTurn = 1,                 // help02 罠速魔：セットターンは発動できない
    NormalSummonUsed = 2,            // help03 手モ：通常召喚済み
    PositionAlreadyChanged = 3,      // help04 モ：表示形式決定済み
    ActivationConditionsNotMet = 4,  // help05 全：発動不可 ("Activation conditions have not been met.")
    NormalSpellInBattlePhase = 5,    // help06 魔(Bt)：バトルフェイズに通常魔法は無理
    SummonInBattlePhase = 6,         // help07 手モ(Bt)：バトルフェイズ中は召喚無理
    PositionChangeInBattlePhase = 7, // help08 守モ(Bt)：バトルフェイズ中は形式変更無理
    AlreadyAttacked = 8,             // help09 攻モ(Bt)：攻撃済み
    InvalidTarget = 9,               // help10 全：対象に出来ません
    NoEquipTarget = 10,              // help11 全：装備対象がいない
    MonsterZoneFull = 11,            // help12 手モ：モンスターいっぱい
    SpellTrapZoneFull = 12,          // help13 魔罠：マジックゾーンいっぱい
    SpecialSummonImpossible = 13,    // help14 手モ：特殊召喚無理
    FusionMaterialsMissing = 14,     // help15 融：融合素材が揃ってない
    TrapSetInBattlePhase = 15,       // help16 手罠(Bt)：バトルフェイズ中は罠はセット無理
    Prohibited = 16,                 // help17 禁止令によって禁止されています
    SummonBlockedByEffect = 17,      // help18 効果によって召喚できません
    PositionBlockedByEffect = 18,    // help19 効果によって表示形式を変更できません
    AttackBlockedByEffect = 19,      // help20 効果によって攻撃できません
    ActivationBlockedByEffect = 20,  // help21 効果によって発動できません
    DamageStepOnly = 21,             // help22 ダメージステップでは特定のカードしか発動できません
    NotActivationTiming = 22,        // help23 発動できるタイミングではありません
    NotEnoughLifePoints = 23,        // help24 発動に必要なライフポイントが足りません
}

/// <summary>V29 live help resources resolved by verified manifest positions.</summary>
public static class NativeHelpResources
{
    public const int Count = 24;
    public const int Height = 38;
    public const string Manifest = @"j\duel\help\help.txt";
    public const int TributeRequiredKey = 0;
    public const int TributeRequiredWidth = 179;
    public const int TributeRequiredHeight = 38;
    public const int InvalidTargetKey = 9;
    public const int InvalidTargetWidth = 179;
    public const int InvalidTargetHeight = 38;

    public static string ResolveInvalidTarget(string manifest, IEnumerable<string> available) =>
        Resolve(manifest, available, InvalidTargetKey, "help10_?.yga");

    public static string ResolveTributeRequired(string manifest, IEnumerable<string> available) =>
        Resolve(manifest, available, TributeRequiredKey, "help01_?.yga");

    /// <summary>Every key's English resource; null where the DAT lacks it. Each row must
    /// be helpNN_?.yga in order, so a key never lands on another message.</summary>
    public static string?[] ResolveAll(string manifest, IEnumerable<string> available)
    {
        var rows = Rows(manifest);
        var names = available.ToArray();
        var resolved = new string?[Count];
        for (int key = 0; key < Count; key++)
        {
            if (!rows[key].Equals($"help{key + 1:00}_?.yga", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected native help manifest.");
            var name = @"j\duel\help\" + rows[key].Replace('?', 'e');
            resolved[key] = names.FirstOrDefault(entry => entry.Equals(name, StringComparison.OrdinalIgnoreCase));
        }
        return resolved;
    }

    private static string[] Rows(string manifest)
    {
        var rows = manifest.Split('\n')
            .Select(line => line.Split("//", 2)[0].Trim())
            .Where(line => line.Length != 0).ToArray();
        if (rows.Length != Count) throw new InvalidDataException("Unexpected native help manifest.");
        return rows;
    }

    private static string Resolve(string manifest, IEnumerable<string> available, int key, string expected)
    {
        var rows = Rows(manifest);
        if (!rows[key].Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected native help manifest.");
        var name = @"j\duel\help\" + rows[key].Replace('?', 'e');
        return available.FirstOrDefault(entry => entry.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Missing native contextual help: " + name);
    }
}
