using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Quickenshtein;

namespace YtPlaylist;

class MetaStringEqualityComparer(ImmutableDictionary<int, string?> map, StringComparison comparisonType, int maxDistance) : IEqualityComparer<string>
{
    public bool Equals(string? x, string? y) => MetaGuesser.Same(x, y, map, comparisonType, maxDistance);
    public int GetHashCode([DisallowNull] string obj) => Confusables.Replace(obj, map).GetHashCode(comparisonType);
}

[Flags]
enum MetaSimilarity
{
    None = 0x0,

    IsRemixedMatches = 0x1,
    RemixerSomewhatMatches = 0x2,
    RemixerMatches = 0x8,

    TitleSomewhatMatches = 0x10,
    TitleMatches = 0x80,

    ArtistsLengthMatches = 0x100,
    ArtistsSomewhatMatches = 0x200,
    ArtistsMatches = 0x800,

    DurationSomewhatMatches = 0x1000,
    DurationMatches = 0x2000,

    AcceptableMatch = IsRemixedMatches | RemixerSomewhatMatches | TitleSomewhatMatches | ArtistsSomewhatMatches | DurationSomewhatMatches,
    PerfectMatch = IsRemixedMatches | RemixerMatches | TitleMatches | ArtistsMatches | DurationMatches,
}

static partial class MetaGuesser
{
    public static readonly ImmutableArray<string> Dummies = ["free", "x", "offical", "official", "4k", "lyric", "audio", "d/l", "video", "download", "visual", "royalty", "feat_", "prod_", "by", "music", "w", "mp3", "original", "mix", "_", "'", "hq", "album", "sound", "release", "song", "visualiser", "visualizer", "hd", "released", "unreleased", "background", "copyright", "animation", "stream", "live", "show", "animated", "full"];
    public static readonly ImmutableArray<string> GenreDummies = ["hardtechno", "industrial", "dubstep", "nightcore", "phonk", "techno", "metal", "trap", "hard", "cyberpunk", "dub", "rock", "ost", "soundtrack", "wave", "rawtempo", "house", "melodic", "progressive", "electronic", "pop", "future"];
    public static readonly ImmutableArray<string> AllDummies = [.. Dummies, .. GenreDummies];

    public static MetaSimilarity Similarity(MusicMeta a, MusicMeta b, ImmutableDictionary<int, string?> map, StringComparison comparisonType, int maxDistance = 0)
    {
        MetaSimilarity res = MetaSimilarity.None;

        if (string.Equals(a.Title, b.Title, comparisonType))
        {
            res |= MetaSimilarity.TitleSomewhatMatches;
            res |= MetaSimilarity.TitleMatches;
        }
        else if (Levenshtein.GetDistance(a.Title, b.Title, CalculationOptions.Default) <= maxDistance)
        {
            res |= MetaSimilarity.TitleSomewhatMatches;
        }

        if (a.Performers.Length == b.Performers.Length)
        {
            res |= MetaSimilarity.ArtistsLengthMatches;
        }

        foreach (string v in a.Performers)
        {
            foreach (string w in b.Performers)
            {
                if (string.Equals(v, w, comparisonType))
                {
                    res |= MetaSimilarity.ArtistsMatches;
                    res |= MetaSimilarity.ArtistsSomewhatMatches;
                }
                else if (Levenshtein.GetDistance(v, w, CalculationOptions.Default) <= maxDistance)
                {
                    res |= MetaSimilarity.ArtistsSomewhatMatches;
                }
            }
        }

        if (a.IsRemix == b.IsRemix)
        {
            res |= MetaSimilarity.IsRemixedMatches;
        }

        if (string.Equals(a.RemixedBy, b.RemixedBy, comparisonType))
        {
            res |= MetaSimilarity.RemixerMatches;
            res |= MetaSimilarity.RemixerSomewhatMatches;
        }
        else if (Levenshtein.GetDistance(a.RemixedBy, b.RemixedBy, CalculationOptions.Default) <= maxDistance)
        {
            res |= MetaSimilarity.RemixerSomewhatMatches;
        }

        return res;
    }

    public static bool Same(string? a, string? b, ImmutableDictionary<int, string?> map, StringComparison comparisonType, int maxDistance = 0)
    {
        if (string.Equals(a, b, comparisonType)) return true;
        a = Confusables.Replace(a, map);
        b = Confusables.Replace(b, map);
        if (string.Equals(a, b, comparisonType)) return true;
        if (maxDistance == 0) return false;
        if (maxDistance < 0) maxDistance = (int)Math.Ceiling((float)Math.Min(a?.Length ?? 0, b?.Length ?? 0) / (float)-maxDistance);
        int distance = Levenshtein.GetDistance(a, b, CalculationOptions.Default);
        return distance <= maxDistance;
    }

    public static string[] Split(string text, string separator, StringSplitOptions options = default)
    {
        List<string> result = [];
        int bracketStack = 0;
        int segmentStart = 0;

        for (int i = 0; i < text.Length; i++)
        {
            if (BracketPairs.ContainsKey(text[i]))
            {
                bracketStack++;
                continue;
            }

            if (bracketStack > 0 && BracketPairs.Values.Contains(text[i]))
            {
                bracketStack--;
                continue;
            }

            if (bracketStack == 0 && text[i..].StartsWith(separator, StringComparison.Ordinal))
            {
                string segment = segmentStart <= i ? text[segmentStart..i] : string.Empty;
                if (options.HasFlag(StringSplitOptions.TrimEntries)) segment = segment.Trim();
                if (options.HasFlag(StringSplitOptions.RemoveEmptyEntries) && segment.Length == 0) goto skip;
                result.Add(segment);
            skip:
                segmentStart = i + separator.Length;
            }
        }

        {
            string segment = text[segmentStart..];
            if (options.HasFlag(StringSplitOptions.TrimEntries)) segment = segment.Trim();
            if (options.HasFlag(StringSplitOptions.RemoveEmptyEntries) && segment.Length == 0) goto skip;
            result.Add(segment);
        skip:;
        }

        return [.. result];
    }

    static int IndexOfAny(this ReadOnlySpan<char> value, ReadOnlySpan<string> values, StringComparison comparisonType)
    {
        int res = -1;

        foreach (string item in values)
        {
            int i = value.IndexOf(item, comparisonType);
            if (i != -1 && (res == -1 || i < res))
            {
                res = i;
            }
        }

        return res;
    }

    static Range[] GetBracketMeta(string text, IReadOnlyDictionary<char, char> brackets)
    {
        List<Range> res = [];

        for (int i = 0; i < text.Length; i++)
        {
            if (brackets.TryGetValue(text[i], out char closing) && i + 2 < text.Length)
            {
                int start = i + 1;
                int end = text.IndexOf(closing, start);

                if (end != -1)
                {
                    res.Add(new Range(start, end));
                    i = end;
                }
            }
        }

        return [.. res];
    }

    static Range Extend(Range range, int start, int end) => new(
        new Index(range.Start.Value - start * (range.Start.IsFromEnd ? -1 : +1), range.Start.IsFromEnd),
        new Index(range.End.Value + end * (range.End.IsFromEnd ? -1 : +1), range.End.IsFromEnd)
    );

    static string RemoveRange(string text, Range range)
    {
        (int offset, int length) = range.GetOffsetAndLength(text.Length);
        return text.Remove(offset, length);
    }

    static string RemoveExtraWhitespace(string text)
    {
        int start = -1;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                if (start == -1) start = i;
            }
            else if (start != -1)
            {
                int length = i - start;
                if (length > 1)
                {
                    text = text.Remove(start, length - 1);
                    i = start - 1;
                }
                start = -1;
            }
        }
        return text.Trim();
    }

    static bool IsDummy(string text, ImmutableArray<string> dummies)
    {
        string[] words = text.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        bool propably = false;
        foreach (var word in words)
        {
            if (int.TryParse(word, out int num) && num >= 2000 && num <= DateTimeOffset.UtcNow.Year) continue;
            if (!dummies.Contains(word, StringComparer.InvariantCultureIgnoreCase))
            {
                if (propably) Debug.WriteLine($"Not dummy: \"{word}\" in \"{text}\"");
                return false;
            }
            propably = true;
        }
        return true;
    }

    static string RemoveDummies(string text, ImmutableArray<string> dummies)
    {
        foreach (Range bracket in GetBracketMeta(text, BracketPairs).Reverse())
        {
            if (IsDummy(text[bracket], dummies))
            {
                text = RemoveRange(text, Extend(bracket, 1, 1));
            }
        }

        //foreach (Range bracket in GetBracketMeta(text, new Dictionary<char, char>() { { '|', '|' } }).Reverse())
        //{
        //    if (IsDummy(text[bracket], dummies))
        //    {
        //        text = RemoveRange(text, Extend(bracket, bracket.End.GetOffset(text.Length) >= text.Length ? 1 : 0, 1));
        //    }
        //}

        foreach (string separator in PartSeparators)
        {
            string[] parts = Split(text, separator);
            if (parts.Length > 1)
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    if (IsDummy(parts[i], dummies))
                    {
                        text = string.Join(separator, parts.Where((_, j) => j != i));
                    }
                }
            }
        }

        //if (IsDummy(text))
        //{
        //    //Debugger.Break();
        //}

        return text;
    }
}