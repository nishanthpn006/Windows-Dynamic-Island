using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Island.Core.Media;

/// <summary>Offline and Busy are not answers about the track, so they are never cached.</summary>
public enum LyricsKind { Synced, Plain, Instrumental, Unavailable, Offline, Busy }

public sealed record LyricLine(TimeSpan At, string Text);

/// <summary>For plain lyrics every line is at zero.</summary>
public sealed record Lyrics(LyricsKind Kind, IReadOnlyList<LyricLine> Lines)
{
    public static Lyrics None(LyricsKind kind) => new(kind, []);
}

public sealed record LyricsQuery(string Title, string Artist, string Album, TimeSpan Duration);

/// <summary>A track as the lyrics provider describes it.</summary>
public sealed record LyricsRecord(
    string? TrackName, string? ArtistName, double Duration, bool Instrumental, string? PlainLyrics, string? SyncedLyrics);

/// <summary>The LRC format: lines led by one or more [mm:ss.xx] times.</summary>
public static partial class Lrc
{
    public static IReadOnlyList<LyricLine> Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];
        var offset = TimeSpan.Zero;
        var lines = new List<LyricLine>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (Offset().Match(line) is { Success: true } tag)
                offset = TimeSpan.FromMilliseconds(int.Parse(tag.Groups[1].Value, CultureInfo.InvariantCulture));

            var times = new List<TimeSpan>();
            while (Time().Match(line) is { Success: true } time)
            {
                times.Add(TimeSpan.FromMinutes(int.Parse(time.Groups[1].Value, CultureInfo.InvariantCulture))
                    + TimeSpan.FromSeconds(double.Parse(time.Groups[2].Value, CultureInfo.InvariantCulture)));
                line = line[time.Length..];
            }
            lines.AddRange(times.Select(at => new LyricLine(at, line.Trim())));
        }
        // A positive offset means the words are wanted sooner.
        return [.. lines.Select(l => l with { At = l.At > offset ? l.At - offset : TimeSpan.Zero }).OrderBy(l => l.At)];
    }

    /// <summary>The last line that has started, or -1 before the first.</summary>
    public static int ActiveIndex(IReadOnlyList<LyricLine> lines, TimeSpan position)
    {
        int low = 0, high = lines.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (lines[middle].At <= position)
                low = middle + 1;
            else
                high = middle - 1;
        }
        return high;
    }

    /// <summary>How long until the next line starts; null when there is none, or playback is not moving.</summary>
    public static TimeSpan? UntilNext(IReadOnlyList<LyricLine> lines, TimeSpan position, double rate)
    {
        int next = ActiveIndex(lines, position) + 1;
        return rate <= 0 || next >= lines.Count ? null : (lines[next].At - position) / rate;
    }

    [GeneratedRegex(@"^\[(\d{1,3}):(\d{1,2}(?:\.\d{1,3})?)\]")]
    private static partial Regex Time();

    [GeneratedRegex(@"^\[offset:\s*([+-]?\d{1,7})\]", RegexOptions.IgnoreCase)]
    private static partial Regex Offset();
}

/// <summary>
/// Picks the provider's record for the recording that is playing. A live or remixed version has other
/// timings, so only differences that do not change the recording are ignored.
/// </summary>
public static partial class LyricsMatch
{
    private const double SecondsApart = 3;

    public static LyricsRecord? Best(LyricsQuery query, IEnumerable<LyricsRecord> found)
    {
        string title = Title(query.Title);
        string[] artists = Artists(query.Artist);
        double length = query.Duration.TotalSeconds;
        return found
            .Where(r => Title(r.TrackName) == title && Artists(r.ArtistName).Intersect(artists).Any()
                && (length <= 0 || r.Duration <= 0 || Math.Abs(r.Duration - length) <= SecondsApart))
            .OrderByDescending(r => !string.IsNullOrWhiteSpace(r.SyncedLyrics))
            .ThenBy(r => Math.Abs(r.Duration - length))
            .FirstOrDefault();
    }

    /// <summary>The name a track is compared and cached by.</summary>
    public static string Title(string? title) => Plain(Extra().Replace(title ?? "", ""));

    private static string[] Artists(string? names) =>
        [.. Between().Split(names ?? "").Select(Plain).Where(n => n.Length > 0)];

    /// <summary>Lower case, without accents, punctuation or a leading "the".</summary>
    private static string Plain(string text)
    {
        var letters = new StringBuilder();
        foreach (char c in text.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c))
                letters.Append(c);
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
                && letters.Length > 0 && letters[^1] != ' ')
                letters.Append(' ');
        }
        string plain = letters.ToString().Trim();
        return plain.StartsWith("the ", StringComparison.Ordinal) ? plain[4..] : plain;
    }

    [GeneratedRegex(@"\s*[\(\[](feat|ft|with)\b[^\)\]]*[\)\]]|\s*-\s*(\d{4}\s+)?remaster(ed)?(\s+\d{4})?\s*$|\s*[\(\[](\d{4}\s+)?remaster(ed)?(\s+\d{4})?[\)\]]",
        RegexOptions.IgnoreCase)]
    private static partial Regex Extra();

    [GeneratedRegex(@",|&|;|/|\bfeat\.?\s|\bft\.\s", RegexOptions.IgnoreCase)]
    private static partial Regex Between();
}
