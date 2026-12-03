namespace Joey.LookAndFeel;

/// <summary>
/// Presentation-only LP display from the native 0047C4F0 (event setup)
/// and 0047C560 (Update) contracts. Core LP and battle results remain immediate.
/// Native 0047C310 initializes visible LP to 8000 and ramp to 0x100.
/// </summary>
public sealed class NativeLifePointPresentation
{
    public const int MaximumDisplayed = 0xFFFF;
    public const int RampIncrement = 8;
    public const int RampEnd = 0x100;
    public const int RampUpdates = RampEnd / RampIncrement;
    /// <summary>The LP command 00408470 (opcodes 42/43) requests the change with consumption held (stage 0), waits for
    /// the ramp (1), counts 0x80 per update in A558AC bits 7-13 until above 0x500 (2: 11 updates), and releases
    /// consumption one update later (3). Replay: a 1000 LP heal holds 55 updates = 1 + 32 + 11 + 1 + 10.</summary>
    public const int CommandPauseUpdates = 11 + 1;

    public int Displayed { get; private set; }
    public int PendingDelta { get; private set; }
    public int RampCounter { get; private set; } = RampEnd;
    public int FlashCounter { get; private set; }
    public int PulseCounter { get; private set; }
    public int AnchorSlot { get; private set; } = -1;
    public bool HoldConsumption { get; private set; }
    public bool Animating => PendingDelta != 0 || RampCounter < RampEnd || FlashCounter > 0;
    public int PauseRemaining { get; private set; }
    /// <summary>A battle result requested this change before Core applied it (00414110 state 7).</summary>
    public bool Prepared { get; private set; }
    /// <summary>What holds the duel: 0047C4B0 answers busy while the ramp runs or an unheld delta remains; the LP
    /// command adds its pause. The flash after the last step is drawn but holds nothing.</summary>
    public bool CommandBusy => RampCounter < RampEnd || PendingDelta != 0 && (!HoldConsumption || PauseRemaining > 0);

    public NativeLifePointPresentation(int currentLife) => Reset(currentLife);

    public void Reset(int currentLife)
    {
        Displayed = ClampToNativeDisplay(currentLife);
        PendingDelta = 0;
        RampCounter = RampEnd;
        FlashCounter = 0;
        PulseCounter = 0;
        AnchorSlot = -1;
        HoldConsumption = false;
        PauseRemaining = 0;
        Prepared = false;
    }

    public static int ClampToNativeDisplay(int value) =>
        Math.Clamp(value, 0, MaximumDisplayed);

    /// <summary>
    /// 0047C4F0 receives a signed LP change, sets the remaining delta and
    /// resets the 0x34 animation ramp. If another logical change arrives
    /// mid-animation, retarget from the currently displayed value rather
    /// than letting old events overwrite the latest Core state.
    /// </summary>
    public void SetLogicalLife(int currentLife, bool animate = true, int anchorSlot = -1, int pauseUpdates = 0)
    {
        if (anchorSlot is < -1 or >= NativeDuelLayout.MonsterSlots)
            throw new ArgumentOutOfRangeException(nameof(anchorSlot));
        int target = ClampToNativeDisplay(currentLife);
        if (!animate)
        {
            Reset(target);
            return;
        }
        if (Prepared)
        {
            if (target == Displayed) return; // the planned change has not reached Core yet
            Prepared = false;
            // Core clamps LP at 0 while the held delta keeps the full damage (lethal battles show the whole number).
            if (ClampToNativeDisplay((int)Math.Clamp((long)Displayed + PendingDelta, int.MinValue, int.MaxValue)) == target)
            {
                // 00408470 finds the request already held: no new ramp or sound, only its pause and release.
                PauseRemaining = Math.Max(0, pauseUpdates);
                HoldConsumption = PauseRemaining > 0;
                return;
            }
        }

        // This goal includes the delta not yet shown on screen.
        if ((long)Displayed + PendingDelta == target) return;

        PendingDelta = target - Displayed;
        RampCounter = 0;
        AnchorSlot = anchorSlot;
        PauseRemaining = Math.Max(0, pauseUpdates);
        HoldConsumption = PauseRemaining > 0;
    }

    /// <summary>00414110 state 7: request a battle change with consumption held, ahead of the Core damage.</summary>
    public void PrepareHeldChange(int delta, int anchorSlot)
    {
        if (anchorSlot is < -1 or >= NativeDuelLayout.MonsterSlots)
            throw new ArgumentOutOfRangeException(nameof(anchorSlot));
        PendingDelta = delta;
        AnchorSlot = anchorSlot;
        RampCounter = 0;
        HoldConsumption = true;
        PauseRemaining = 0;
        Prepared = true;
    }

    /// <summary>
    /// 0047C4F0: if +30 is set, this invocation only clears it
    /// (0047C540); it does not replace delta, slot or ramp or request
    /// another sound. Otherwise store the new request. Unlike the
    /// legacy SetLogicalLife adapter, this does not retarget to a
    /// logical LP total. Do not mix both input paths for one effect.
    /// </summary>
    public uint? RequestNativeChange(NativeLifeDeltaRequest request)
    {
        if (HoldConsumption)
        {
            HoldConsumption = false;
            return null;
        }
        PendingDelta = request.Delta;
        AnchorSlot = request.AnchorSlot;
        HoldConsumption = request.HoldConsumption;
        PauseRemaining = 0;
        Prepared = false;
        RampCounter = 0;
        return request.Delta < 0 ? 0x10000009u : 0x1000001fu;
    }

    // 0047C550 clears remaining delta and flag, not displayed LP,
    // the current ramp, anchor or flash. No rule mutation.
    public void CancelNativeChange()
    {
        PendingDelta = 0;
        HoldConsumption = false;
        PauseRemaining = 0;
        Prepared = false;
    }

    /// <summary>
    /// One native Update: ramp += 8 until 256, then consume +/-100,
    /// +/-10 or +/-1 LP from the signed pending delta per Update.
    /// 0047C560 also increments a 7-bit pulse and applies a transient
    /// flash counter when a number changes. The latter are retained as
    /// presentation parameters; the native digit sprites are not ported.
    /// </summary>
    public void AdvanceNativeUpdate()
    {
        PulseCounter = (PulseCounter + 1 + (FlashCounter > 0 ? 1 : 0)) & 0x7F;

        if (RampCounter < RampEnd)
        {
            RampCounter += RampIncrement;
        }
        else if (HoldConsumption && PauseRemaining > 0)
        {
            if (--PauseRemaining == 0) HoldConsumption = false;
        }
        else if (!HoldConsumption && PendingDelta != 0)
        {
            long magnitude = Math.Abs((long)PendingDelta);
            int step = magnitude >= 100 ? 100 : magnitude >= 10 ? 10 : 1;
            int signedStep = PendingDelta < 0 ? -step : step;
            Displayed = Math.Clamp(Displayed + signedStep, 0, MaximumDisplayed);
            PendingDelta -= signedStep;
            FlashCounter = 31;
        }

        if (FlashCounter > 0) FlashCounter--;
    }
}
