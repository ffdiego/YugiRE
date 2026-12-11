namespace Joey.Core;

/// <summary>
/// Loose files that take precedence over DAT entries of the same path (case-insensitive,
/// <c>\</c> or <c>/</c>): <c>j\duel\field\fie_normal.bmp</c> is replaced by
/// <c>&lt;directory&gt;/j/duel/field/fie_normal.bmp</c>. A file holds the entry's decoded bytes,
/// exactly as <c>Joey.Tools dat extract</c> writes them, so every native pixel preparation still
/// applies. Only names accepted by the filter are replaced; paths absent from the DAT are ignored.
/// </summary>
public sealed class ResourceOverlay
{
    readonly Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);
    readonly Func<string, bool> filter;

    public string Directory { get; }

    public ResourceOverlay(string directory, Func<string, bool> filter)
    {
        Directory = Path.GetFullPath(directory);
        this.filter = filter;
        if (!System.IO.Directory.Exists(Directory)) return;
        foreach (string file in System.IO.Directory.EnumerateFiles(Directory, "*", new EnumerationOptions
                     { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            files.TryAdd(Key(Path.GetRelativePath(Directory, file)), file);
    }

    static string Key(string path) => path.Replace('/', '\\');

    /// <summary>While true, <see cref="Archive.Read(string)"/> returns the DAT bytes (to compare with the originals).</summary>
    public bool Paused { get; set; }

    /// <summary>The loose file that replaces the DAT entry <paramref name="name"/>, if any.</summary>
    public string? PathFor(string name, bool ignorePause = false) =>
        (ignorePause || !Paused) && filter(name) && files.TryGetValue(Key(name), out string? path) ? path : null;

    /// <summary>
    /// An upscaled PNG for the BMP entry <paramref name="name"/> (same path, <c>.png</c>), if any. The presentation
    /// decides how it is drawn; <see cref="Archive.Read(string)"/> never returns it.
    /// </summary>
    public string? HighResolutionPathFor(string name) =>
        !Paused && name.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) && filter(name) &&
        files.TryGetValue(Key(Path.ChangeExtension(name, ".png")), out string? path) ? path : null;

    /// <summary>The DAT entries this overlay replaces.</summary>
    public IEnumerable<string> Replaced(Archive archive) =>
        archive.Entries.Select(entry => entry.Name).Where(name => PathFor(name, ignorePause: true) is not null);
}
