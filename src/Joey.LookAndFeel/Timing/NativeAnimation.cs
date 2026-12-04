namespace Joey.LookAndFeel;

/// <summary>
/// Native activation animation counter observed at 00450590, not a wall-time
/// animation. Each native update increases the counter by 16; after the 17th
/// update (272), the active flag clears. Draw cadence is not yet known.
/// </summary>
public sealed class NativeActivationTimeline
{
    public const int UpdateIncrement = 16;
    public const int ActiveUntilExclusive = 257;
    /// <summary>
    /// Visual opcode 72 holds the native queue for 20 updates in every activation
    /// traced under Proton (probe 86, eight cases), three more than the 17 drawn samples.
    /// </summary>
    public const int QueueUpdates = 20;

    public int Counter { get; private set; }
    public bool Active { get; private set; } = true;

    public void Reset()
    {
        Counter = 0;
        Active = true;
    }

    public void AdvanceNativeUpdate()
    {
        if (!Active) return;
        Counter += UpdateIncrement;
        Active = Counter < ActiveUntilExclusive;
    }

    /// <summary>
    /// A single native DRAW sample, not a frame or a duration in milliseconds.
    /// Supply a 512-entry x16.16 native cosine table (DAT_00A52EE8) for fidelity.
    /// Using an independently calculated cosine table is not bit-exact proof.
    /// </summary>
    public NativeActivationFrame Sample(int category, ReadOnlySpan<int> cosineFixed16) =>
        NativeActivationFrame.FromCounter(Counter, category, cosineFixed16);
}

public enum NativeActivationLayer
{
    LowerSprite,
    WhiteScratch,
    UpperSprite
}

/// <summary>
/// A draw pass in original order. The scratch is a card-sized surface the
/// constructor 00450260 fills with 0xFFFFFF (white), not an image file. Rotation is in 1/512-turn units; scale is signed x16.16.
/// </summary>
public readonly record struct NativeActivationPass(
    NativeActivationLayer Layer,
    int ResourceIndex,
    int RotationIndex,
    int ScaleFixed16,
    int Opacity);

/// <summary>
/// The three-pass composition reconstructed at 004505D0 / 00422C00.
/// This describes drawing parameters, not a playable GPU renderer.
/// </summary>
public readonly record struct NativeActivationFrame(
    int Counter,
    NativeActivationPass Lower,
    NativeActivationPass Scratch,
    NativeActivationPass Upper)
{
    public static NativeActivationFrame FromCounter(int counter, int category,
                                                     ReadOnlySpan<int> cosineFixed16)
    {
        if (counter < 0 || counter > 256 || counter % 16 != 0)
            throw new ArgumentOutOfRangeException(nameof(counter),
                "Only a live activation counter (0,16,...256) can be sampled.");
        if (category is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(category),
                "Only the native blue/yellow activation pairs are mapped.");
        if (cosineFixed16.Length != 512)
            throw new ArgumentException("Native cosine table must have 512 entries.", nameof(cosineFixed16));

        int scale = cosineFixed16[(counter - 128) & 511];
        int mainOpacity = Math.Min(scale >> 8, 255);
        int scratchOpacity = scale >> 9;

        return new(counter,
            new(NativeActivationLayer.LowerSprite, category * 2 + 1,
                counter / 2, scale, mainOpacity),
            new(NativeActivationLayer.WhiteScratch, -1, 0, 65536, scratchOpacity),
            new(NativeActivationLayer.UpperSprite, category * 2,
                counter, scale, mainOpacity));
    }
}

[Flags]
public enum NativeExplosionPasses
{
    None = 0,
    Initial = 1,
    Flare = 2,
    Fragments = 4
}

/// <summary>The battle result (opcode 031, 00407A20): 004140B0 puts the battle object in state 7 (or 6 first, a path
/// the chainlink replay never takes); 00414110 state 7 requests the Life Points change with consumption held and the
/// damage sound at counter 0, then adds 8 up to 0x100. The busy query 00413F10 holds the duel in states 4, 6 and 7.
/// Replay: every 031 holds 33 updates. Its card visual (0041CEE0, mode 2, 0x100) is not ported.</summary>
public static class NativeBattleResult
{
    public const int Updates = 0x100 / 8;
}

/// <summary>Native update counts for the phase notice at 00480B40 / 00480C20 / 00480C60.</summary>
public static class NativePhaseNotice
{
    public const int StandardUpdates = 32;
    public const int BattleUpdates = 40;
    public const int BattleFrameCount = 7;

    /// <summary>Updates the notice holds the duel: the panel's busy query (vtable slot 0x14, 004812B0) answers busy
    /// while the turn flip counter (+0x150) is below 0x200 or the notice counter (+0x14C) is below 0x80. The fade from
    /// 0x80 to 0x100 is drawn while the next command already runs (replay timing: 0x50–0x52 hold 17 updates, 0x53 25).</summary>
    public static int HoldUpdates(bool battle) => battle ? 24 : 16;

    // 00481370 slows the counter in [0x40, 0x80); 00480DC5 selects the seven frames.
    public static int? BattleFrame(int elapsedUpdates) =>
        elapsedUpdates is >= 8 and < 22 ? (elapsedUpdates - 8) / 2 : null;

    public static (int Offset, int Opacity) Motion(int elapsedUpdates, bool battle, ReadOnlySpan<int> cosineFixed16)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedUpdates);
        if (cosineFixed16.Length != 512)
            throw new ArgumentException("Expected 512 x16.16 cosine values.", nameof(cosineFixed16));

        int limit = battle ? BattleUpdates : StandardUpdates;
        if (elapsedUpdates >= limit) return (0, 0);
        int counter = !battle || elapsedUpdates < 8 ? elapsedUpdates * 8
            : elapsedUpdates < 24 ? 0x40 + (elapsedUpdates - 8) * 4 : (elapsedUpdates - 8) * 8;
        // 00480D0D–00480D8E and 00480EBE–00480F04.
        if (counter < 0x40) return (cosineFixed16[counter * 2] >> 10, counter * 3);
        if (counter > 0x80) return (0, Math.Min(255, cosineFixed16[counter - 0x80] >> 8));
        return (0, 255);
    }
}

/// <summary>
/// Only the static counters and draw-phase windows are ported. In the native
/// object (00456730 / 004514B0), draw itself can deactivate the effect; the
/// caller must decide update/draw order. We do NOT derive seconds from ticks.
/// </summary>
public sealed class NativeExplosionTimeline
{
    public const int UpdateIncrement = 8;
    public const int Updates = 0xD0 / UpdateIncrement;
    public int Counter { get; private set; }
    public bool Active { get; private set; } = true;

    public void AdvanceNativeUpdate()
    {
        if (Active) Counter += UpdateIncrement;
    }

    public NativeExplosionPasses VisiblePasses() =>
        Active ? PassesAt(Counter) : NativeExplosionPasses.None;

    public static NativeExplosionPasses PassesAt(int counter)
    {
        NativeExplosionPasses result = NativeExplosionPasses.None;
        if (counter < 0x80) result |= NativeExplosionPasses.Initial;
        if (counter > 0x1f && counter < 0x90) result |= NativeExplosionPasses.Flare;
        if (counter > 0x7f && counter < 0xd0) result |= NativeExplosionPasses.Fragments;
        return result;
    }

    public void AfterNativeDraw()
    {
        if (Counter > 0xcf) Active = false;
    }
}

/// <summary>
/// Verified base-object dispatch predicates from 0045D040/0045D170.
/// Native sorting is ascending by key at offset +0x0C; equal-key ordering is
/// undocumented, so clients should not rely on a tie-break for fidelity.
/// </summary>
public static class NativeVisualDispatch
{
    public static bool Participates(bool active, uint objectMask, uint dispatchMask) =>
        active && (objectMask & dispatchMask) != 0;

    public static int CompareLayer(int firstKey, int secondKey) =>
        firstKey.CompareTo(secondKey);
}

/// <summary>
/// How long the original's queue spends on a card-moving command, in Classic updates, from its head to the next head
/// (probe 92/93 on the jam and chainlink replays). A handler takes one pass to start the move, the dispatcher gate
/// (0040CF20) skips the queue while the card travels and still reports busy on the releasing call, and one more pass
/// finishes: the App's travel alone is shorter by those passes. Used as each command's minimum length.
/// </summary>
public static class NativeCommandPacing
{
    /// <summary>0x61 → 00571E30: three stages around the 8-step card travel (static + measured).</summary>
    public const int DrawUpdates = 12;
    /// <summary>0x8E → 00408EE0: a hand card to the Graveyard (discard, End Phase discard); measured, every sample 11.</summary>
    public const int DiscardUpdates = 11;
    /// <summary>0x79: one card destroyed by an effect; measured, every sample 7.</summary>
    public const int DestroyUpdates = 7;
    /// <summary>0x8F → 00409240: a resolved Spell/Trap travels to the Graveyard; measured, every sample 11.</summary>
    public const int ResolvedSpellToGraveyardUpdates = 11;
}
