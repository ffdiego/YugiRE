using Joey.Core;
using Joey.LookAndFeel;

/// <summary>
/// Joey voice lengths from the Voice.dat WAV headers (fmt byte rate and data size), the value 00416B80 divides by 33
/// through the duration table 005C0F80. Read whether or not audio plays, so a reaction holds the queue for the same
/// number of updates with --no-audio (the replay timing harness) as with sound.
/// </summary>
internal sealed class JoeyVoiceLengths : IDisposable
{
    readonly Archive archive;
    readonly Dictionary<uint, double?> cache = [];

    private JoeyVoiceLengths(Archive archive) => this.archive = archive;

    internal static JoeyVoiceLengths? Open(string? explicitPath, string? dataPath)
    {
        string? path = explicitPath;
        if (path is null && dataPath is not null && Path.GetDirectoryName(Path.GetFullPath(dataPath)) is { } dir)
            path = Directory.EnumerateFiles(dir).FirstOrDefault(p =>
                Path.GetFileName(p).Equals("Voice.dat", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return new(new Archive(path)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("[voice] Lengths unavailable: " + ex.Message);
            return null;
        }
    }

    internal double? Milliseconds(uint request)
    {
        if (cache.TryGetValue(request, out var known)) return known;
        double? ms = null;
        if (NativeJoeyVoice.Path(request) is { } path)
        {
            try { ms = NativeWaveInfo.ReadVoiceArchiveEntry(archive.Read(path), out _).ByteRateDurationMilliseconds; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or KeyNotFoundException or OverflowException)
            {
                ms = null;
            }
        }
        cache[request] = ms;
        return ms;
    }

    public void Dispose() => archive.Dispose();
}
