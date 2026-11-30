namespace Joey.LookAndFeel;

/// <summary>
/// Position change or face flip of a card already seated on the field. Port of the
/// field card object's Update 00418B60 after 004189D0 stores the new descriptor:
/// progress (obj+14h) gains 0x20 per update until 0x100, so the turn lasts 8 updates.
/// The angle (obj+40h, 0x80 units per quarter turn) rotates half a turn by the
/// progress, or a quarter turn by half of it in the shorter direction. The face value
/// (obj+48h, 0 face-up, 0x100 face-down) follows the progress; Draw 00418EF0 folds it
/// around 0x80 and scales the card's width by the cosine table A52EE8.
/// The queue waits for the object (004188B0 busy until progress reaches 0x100).
/// Which sprite is drawn on each side of the fold is inferred (back past 0x80):
/// 0041F2E0's sprite selection during the transition is not decoded yet.
/// </summary>
public sealed class NativeFieldPoseTransition
{
    public const int Step = 0x20, Complete = 0x100;

    private readonly int fromAngle, toAngle;
    private readonly bool fromFaceDown, toFaceDown;

    public NativeFieldPoseTransition(bool nearSide, bool fromDefense, bool fromFaceDown, bool toDefense, bool toFaceDown)
    {
        fromAngle = AngleUnits(nearSide, fromDefense);
        toAngle = AngleUnits(nearSide, toDefense);
        this.fromFaceDown = fromFaceDown;
        this.toFaceDown = toFaceDown;
    }

    public int Progress { get; private set; }
    public bool Active => Progress < Complete;
    public void Advance() => Progress = Math.Min(Complete, Progress + Step);

    // 00418A80: (bit14 + 2 * opposite side) * 0x80.
    public static int AngleUnits(bool nearSide, bool defense) => ((nearSide ? 0 : 2) + (defense ? 1 : 0)) * 0x80;

    public int Angle
    {
        get
        {
            if (Progress == 0) return fromAngle;
            if (!Active) return toAngle;
            int difference = fromAngle ^ toAngle;
            if (difference == 0) return toAngle;
            if (difference == 0x100) return (fromAngle + Progress) & 0x1FF;
            return (toAngle - fromAngle & 0x1FF) < 0x101
                ? (fromAngle + Progress / 2) & 0x1FF
                : (fromAngle - Progress / 2) & 0x1FF;
        }
    }

    public int Face
    {
        get
        {
            if (fromFaceDown == toFaceDown || !Active && Progress != 0) return toFaceDown ? 0x100 : 0;
            if (Progress == 0) return fromFaceDown ? 0x100 : 0;
            return toFaceDown ? Progress : 0x100 - Progress;
        }
    }

    public float Degrees => Angle * 90f / 0x80;
    public bool ShowsBack => Face > 0x80;

    public float WidthScale
    {
        get
        {
            int folded = Face <= 0x80 ? Face : 0x100 - Face;
            return MathF.Cos(folded * MathF.PI * 2 / 0x200);
        }
    }
}
