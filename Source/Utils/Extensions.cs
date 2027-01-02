using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Net.Mime;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hqub.MusicBrainz;
using Hqub.MusicBrainz.Entities;

namespace YtPlaylist;

static class Extensions
{
    public static string[] SplitAll(this string value, char[] separators, StringSplitOptions options = StringSplitOptions.None)
    {
        List<string> res = [];

        int j = 0;
        for (int i = 0; i < value.Length; i++)
        {
            if (separators.Contains(value[i]))
            {
                string v = value[j..i];
                if (options.HasFlag(StringSplitOptions.TrimEntries)) v = v.Trim();
                if (options.HasFlag(StringSplitOptions.RemoveEmptyEntries) && v.Length == 0) goto skip;
                res.Add(v);
            skip:
                j = i + 1;
            }
        }

        if (j < value.Length)
        {
            string v = value[j..];
            if (options.HasFlag(StringSplitOptions.TrimEntries)) v = v.Trim();
            if (!options.HasFlag(StringSplitOptions.RemoveEmptyEntries) || v.Length != 0)
            {
                res.Add(v);
            }
        }

        return [.. res];
    }

    public static string[] SplitAll(this string value, string[] separators, StringSplitOptions options = StringSplitOptions.None)
    {
        List<string> res = [];

        int j = 0;
        for (int i = 0; i < value.Length; i++)
        {
            foreach (string separator in separators)
            {
                if (value[i..].StartsWith(separator))
                {
                    string v = value[j..i];
                    if (options.HasFlag(StringSplitOptions.TrimEntries)) v = v.Trim();
                    if (options.HasFlag(StringSplitOptions.RemoveEmptyEntries) && v.Length == 0) goto skip;
                    res.Add(v);
                skip:
                    j = i + separator.Length;
                    break;
                }
            }
        }

        if (j < value.Length)
        {
            string v = value[j..];
            if (options.HasFlag(StringSplitOptions.TrimEntries)) v = v.Trim();
            if (!options.HasFlag(StringSplitOptions.RemoveEmptyEntries) || v.Length != 0)
            {
                res.Add(v);
            }
        }

        return [.. res];
    }

    public static bool IsEmpty(this IEnumerable objects)
    {
        IEnumerator enumerator = objects.GetEnumerator();
        if (enumerator.MoveNext()) return false;
        return true;
    }

    public static string TrimStart(this string v, string value, StringComparison comparison = StringComparison.InvariantCultureIgnoreCase)
    {
        return v.StartsWith(value, comparison) ? v[value.Length..] : v;
    }

    public static string TrimEnd(this string v, string value, StringComparison comparison = StringComparison.InvariantCultureIgnoreCase)
    {
        return v.EndsWith(value, comparison) ? v[..^value.Length] : v;
    }

    public static bool IsNullOrEmpty<T>([NotNullWhen(false)] this IReadOnlyList<T>? list) => list is null || list.Count == 0;
    public static bool IsNullOrEmpty<T>([NotNullWhen(false)] this QueryResult<T>? list) where T : IEntity => list is null || list.Count == 0;

    public static string Quote(this string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return "";
        }

        if (s.IndexOf(' ') < 0)
        {
            return s;
        }

        return "\"" + s + "\"";
    }

    public static IEnumerable<(T Value, bool IsFirst)> WithSeparators<T>(this IEnumerable<T> values)
    {
        bool isFirst = true;
        foreach (T item in values)
        {
            yield return (item, isFirst);
            isFirst = false;
        }
    }

    static readonly JsonSerializerOptions _jsonSerializerOptions = new(JsonSerializerDefaults.General) { WriteIndented = false };
    static readonly JsonSerializerOptions _jsonSerializerOptionsIndented = new(JsonSerializerDefaults.General) { WriteIndented = true };
    public static string ToJSON<T>(this T value, bool indented = true) => JsonSerializer.Serialize(value, indented ? _jsonSerializerOptionsIndented : _jsonSerializerOptions);

    internal static async Task<JsonElement> ReadAsJsonAsync(this HttpContent httpContent, CancellationToken cancellationToken = default)
    {
        return JsonElement.Parse(await httpContent.ReadAsStringAsync(cancellationToken));
    }

    public static bool TryMatch(this Regex regex, string input, out Match match)
    {
        match = regex.Match(input);
        return match.Success;
    }

    public static async Task EnsureSuccessStatusCodeWithMessage(this HttpResponseMessage response, CancellationToken cancellationToken = default)
    {
        if (response.IsSuccessStatusCode) return;
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new HttpRequestException($"HTTP {(int)response.StatusCode} {body[..Math.Min(body.Length, 200)]}{(body.Length > 200 ? "..." : null)}".TrimEnd());
    }
}
