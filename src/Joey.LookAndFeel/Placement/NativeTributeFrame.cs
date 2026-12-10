namespace Joey.LookAndFeel;

/// <summary>
/// Sacrifice/tribute presentation reconstructed from joey_pc.exe (db8fe7b7…):
/// 00486D80 (constructor), 00487060 (Update), 004870B0 (Draw). The bank is
/// duel/effect/sacrifice.txt: 0 card_pika_h (glow), 1 the yellow aura, 2/3 stars.
/// Draw order: glow passes (counter past 128), aura, stars. Decompilation and
/// instructions in RE/docs/evidence/v48-tribute-mark-draw*.txt.
/// </summary>
public readonly record struct NativeTributeFrame(
    int Counter,
    int AuraScaleFixed16,
    int AuraOpacity,
    int GlowOpacity,
    IReadOnlyList<NativeEffectSpritePass> Glows,
    IReadOnlyList<NativeSetParticle> Particles)
{
    public const int UpdateIncrement = 8;
    public const int HoldCounter = 0x80;
    public const int HoldUpdates = HoldCounter / UpdateIncrement;
    public const int SoundCounter = 0x88;
    public const int GlowResource = 0;
    public const int AuraResource = 1;

    // 0048708E compares the POST-update counter with 0x88.
    // A released presentation may consume multiple ticks after a stall.
    public static bool CrossesSoundUpdate(int previousUpdates,int consumedUpdates) =>
        consumedUpdates>0 && previousUpdates<SoundCounter/UpdateIncrement &&
        (long)previousUpdates+consumedUpdates>=SoundCounter/UpdateIncrement;
    public const int EndCounter = 0x180;
    public const int ReleasedUpdates = 49; // 0, 8, ... 384; next Update 392 disables.

    /// <summary>
    /// Native Update 00487060 stops at 0x80 while the constructor mode is 0.
    /// 004879A0 creates mode 0; 00487B00 creates mode 1 (or releases an
    /// existing effect). A committed tribute uses the released mode.
    /// The aura angle (+18h) accumulates in Draw: see <see cref="AngleStep"/>.
    /// </summary>
    public static NativeTributeFrame FromUpdate(
        int update, bool released, ReadOnlySpan<int> cosineFixed16, bool defense = false)
    {
        if (update < 0 || released && update >= ReleasedUpdates)
            throw new ArgumentOutOfRangeException(nameof(update));
        if (cosineFixed16.Length != 512)
            throw new ArgumentException("Expected 512 cosine x16.16 entries.", nameof(cosineFixed16));

        int counter = CounterAt(update, released);
        int since = counter - HoldCounter;

        // 0048725A..00487304: aura scale and intensity.
        int auraScale = since < 0 ? counter << 9 : since < 0x80 ? 0x10000 : since << 9;
        int auraOpacity = since < 0
            ? Math.Clamp(cosineFixed16[(counter - HoldCounter) & 511] >> 9, 0, 255)
            : since == 0 ? 0x80
            : Math.Clamp((int)((long)cosineFixed16[(since / 2) & 511] * 0xB0 >> 16), 0, 255);

        // 004870CA: glow and star intensity, cos(counter - 256) >> 8, capped at 255.
        int glow = since > 0 ? Math.Clamp(cosineFixed16[(since - 0x80) & 511] >> 8, 0, 255) : 0;
        var glows = new List<NativeEffectSpritePass>(2);
        if (since > 0)
        {
            // Bit 14 of +24h (slot flag 00A55D7A & 1) turns the glow a quarter turn.
            int turned = defense ? 1 : 0;
            if (since < 0x80)
                glows.Add(new NativeEffectSpritePass(GlowResource, turned << 7, 0x10000, glow));
            else
            {
                // 00487166: two shrinking spinning passes, the first at half intensity.
                int angle = (turned - 3) * 0x80 + since * 3;
                int scale = (EndCounter - since) << 8;
                glows.Add(new NativeEffectSpritePass(GlowResource, angle - (since - 0x80) / 2, scale, glow / 2));
                glows.Add(new NativeEffectSpritePass(GlowResource, angle, scale, glow));
            }
        }

        var particles = new List<NativeSetParticle>(NativeSetFrame.ParticleCount);
        if (since > 0)
            for (int i = 0; i < NativeSetFrame.ParticleCount; i++)
            {
                int particleAge = since - i * 0x10;
                if (particleAge < 0) continue;
                int age = particleAge / 8;
                particles.Add(new NativeSetParticle(i, age & 1, age * age / 16));
            }

        return new(counter, auraScale, auraOpacity, glow, glows, particles);
    }

    public static int CounterAt(int update, bool released) =>
        released ? update * UpdateIncrement :
            update >= HoldUpdates ? HoldCounter : update * UpdateIncrement;

    /// <summary>
    /// 0048725C..004872D7: each Draw adds to the aura angle (+18h); the aura is drawn at its negation.
    /// </summary>
    public static int AngleStep(int counter, ReadOnlySpan<int> cosineFixed16)
    {
        int since = counter - HoldCounter;
        return since < 0 ? (cosineFixed16[(counter - HoldCounter) & 511] << 2) >> 16
            : since == 0 ? 4
            : ((cosineFixed16[(since / 2 - 0x80) & 511] << 2) >> 16) + 4;
    }

    /// <summary>The aura angle after the Draws of updates (from, to], one Draw per Update.</summary>
    public static int AngleBetween(int fromUpdate, int toUpdate, bool released, ReadOnlySpan<int> cosineFixed16)
    {
        int angle = 0;
        for (int update = fromUpdate + 1; update <= toUpdate; update++)
            angle += AngleStep(CounterAt(update, released), cosineFixed16);
        return angle;
    }

    /// <summary>
    /// The constructor initializes eight radial X/Y origins with exactly the
    /// same MT mask 0x1f and cosine angles as the Set effect constructor.
    /// Supplying the radii keeps the geometry deterministic in tests.
    /// </summary>
    public static CardPoint[] ParticleOrigins(CardPoint center, ReadOnlySpan<int> radii,
                                               ReadOnlySpan<int> cosineFixed16) =>
        NativeSetFrame.ParticleOrigins(center, radii, cosineFixed16);
}
