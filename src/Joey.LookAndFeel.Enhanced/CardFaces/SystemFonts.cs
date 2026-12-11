using Raylib_cs;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>
/// Finds operating-system font files by name. Nothing is bundled or redistributed, following
/// the App's font policy; every lookup has an ordered list of metric-compatible alternatives.
/// </summary>
public static class SystemFonts
{
    static Dictionary<string, string>? index;

    static IEnumerable<string> Roots()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        yield return Path.Combine(Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows", "Fonts");
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "Windows", "Fonts");
        yield return "/usr/share/fonts";
        yield return "/usr/local/share/fonts";
        yield return Path.Combine(home, ".local", "share", "fonts");
        yield return Path.Combine(home, ".fonts");
        yield return "/Library/Fonts";
        yield return "/System/Library/Fonts";
        yield return Path.Combine(home, "Library", "Fonts");
    }

    /// <summary>The first existing file among <paramref name="names"/> (file names, any font directory).</summary>
    public static string? Find(params string[] names)
    {
        if (index is null)
        {
            index = new(StringComparer.OrdinalIgnoreCase);
            foreach (string root in Roots().Where(r => r.Length > 0 && Directory.Exists(r)).Distinct())
            {
                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(root, "*.*", new EnumerationOptions
                        { RecurseSubdirectories = true, IgnoreInaccessible = true });
                }
                catch (IOException) { continue; }
                foreach (string file in files)
                    if (Path.GetExtension(file).ToLowerInvariant() is ".ttf" or ".otf" or ".ttc")
                        index.TryAdd(Path.GetFileName(file), file);
            }
        }
        foreach (string name in names)
            if (index.TryGetValue(name, out string? path)) return path;
        return null;
    }

    /// <summary>Loads the first usable font among <paramref name="names"/>, smooth-filtered.</summary>
    public static Font? Load(int size, int[] codepoints, params string[] names)
    {
        foreach (string name in names)
        {
            if (Find(name) is not string path) continue;
            var font = Raylib.LoadFontEx(path, size, codepoints, codepoints.Length);
            if (!Raylib.IsFontValid(font) || font.Texture.Id == Raylib.GetFontDefault().Texture.Id) continue;
            Raylib.GenTextureMipmaps(ref font.Texture);
            Raylib.SetTextureFilter(font.Texture, TextureFilter.Trilinear);
            return font;
        }
        return null;
    }

    public static readonly int[] Latin =
    [
        .. Enumerable.Range(32, 95), .. Enumerable.Range(160, 96),
        0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026, 0x03B1, 0x03B2, 0x03A9,
    ];
}
