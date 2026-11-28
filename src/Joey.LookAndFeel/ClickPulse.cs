namespace Joey.LookAndFeel;

public readonly record struct ClickPulse(CardPoint Origin, float Age)
{
    public const float Duration = 0.24f;

    public (float Radius, int Opacity) Sample()
    {
        float progress = Math.Clamp(Age / Duration, 0f, 1f);
        return (5 + 20 * progress, (int)(220 * (1 - progress)));
    }
}

public sealed class ClickFeedback
{
    private readonly List<ClickPulse> pulses = [];
    public IReadOnlyList<ClickPulse> Pulses => pulses;

    public void Advance(float elapsedSeconds, CardPoint pointer, bool pressed)
    {
        for (int i = pulses.Count - 1; i >= 0; i--)
        {
            var pulse = pulses[i] with { Age = pulses[i].Age + elapsedSeconds };
            if (pulse.Age >= ClickPulse.Duration) pulses.RemoveAt(i);
            else pulses[i] = pulse;
        }
        if (pressed) pulses.Add(new(pointer, 0));
    }
}
