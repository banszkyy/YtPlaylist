using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Quickenshtein;

namespace YtPlaylist;

public class MetaStringEqualityComparer(ImmutableDictionary<int, string?> map, StringComparison comparisonType, int maxDistance) : IEqualityComparer<string>
{
    public bool Equals(string? x, string? y) => MetaGuesser.Same(x, y, map, comparisonType, maxDistance);
    public int GetHashCode([DisallowNull] string obj) => Confusables.Replace(obj, map).GetHashCode(comparisonType);
}

[Flags]
public enum MetaSimilarity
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

    AcceptableMatch = IsRemixedMatches | RemixerSomewhatMatches | TitleSomewhatMatches | ArtistsSomewhatMatches,
    PerfectMatch = IsRemixedMatches | RemixerMatches | TitleMatches | ArtistsMatches,
}

public static partial class MetaGuesser
{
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

    static Range[] GetBracketMeta(string text)
    {
        List<Range> res = [];
        int depth = 0;
        int start = -1;

        for (int i = 0; i < text.Length; i++)
        {
            if (depth > 0 && BracketPairs.Values.Contains(text[i]))
            {
                depth--;
                if (depth == 0 && i > start && start > 0)
                {
                    res.Add(start..i);
                }
            }
            else if (BracketPairs.ContainsKey(text[i]))
            {
                depth++;
                if (depth == 1)
                {
                    start = i + 1;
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

}