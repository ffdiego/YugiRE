using Joey.LookAndFeel.Enhanced.CardFaces;

namespace Joey.LookAndFeel.Enhanced;

/// <summary>
/// Opt-in look and feel that is NOT the native presentation (App flag <c>--enhanced</c>).
/// Timings and command order are inherited unchanged from <see cref="DuelLookAndFeel"/>; only
/// resources are replaced. The App renders the 800×600 scene at up to <see cref="MaxCanvasScale"/>
/// times the logical resolution so that high-definition resources reach the screen, and asks
/// <see cref="CreateCardFaces"/> for the card faces. Subclass and override either to customize.
/// </summary>
public class EnhancedLookAndFeel : DuelLookAndFeel
{
    public override string Name => "Enhanced";

    /// <summary>Largest supersampling factor of the logical 800×600 canvas (1 keeps the native canvas).</summary>
    public virtual float MaxCanvasScale => 4f;

    /// <summary>Directory with the cropped artwork downloaded by <c>Joey.Tools hd-art fetch</c>.</summary>
    public virtual string ArtworkDirectory { get; init; } = HdArtworkStore.DefaultDirectory;

    /// <summary>The card face renderer; the App owns and disposes the returned instance.</summary>
    public virtual CardFaceRenderer CreateCardFaces() => new(new HdArtworkStore(ArtworkDirectory));
}
