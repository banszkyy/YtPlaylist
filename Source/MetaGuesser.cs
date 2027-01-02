using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Diagnostics;
using YoutubeExplode.Playlists;

namespace YtPlaylist;

static partial class MetaGuesser
{
    static readonly FrozenDictionary<char, char> BracketPairs = new Dictionary<char, char>()
    {
        { '(', ')' },
        { '<', '>' },
        { '[', ']' },
        { '「', '」' },
        { '【', '】' },
    }.ToFrozenDictionary();
    static readonly ImmutableArray<string> PartSeparators = [" - ", " | "];
    static readonly ImmutableArray<string> NameSeparators = [" & ", ", ", " x "];

    static readonly ImmutableArray<string> RemixSuffixes = ["remix vip", "remix"];
    static readonly ImmutableArray<string> FeaturingSuffixes = ["feat. ", "feat ", "ft. "];
    static readonly ImmutableArray<string> ProductionSuffixes = ["prod. ", "produced by "];

    static void GuessFeaturing(ref ReadOnlySpan<char> title, out string? featuring, List<string>? warnings)
    {
        featuring = null;

        int i = title.IndexOfAny(FeaturingSuffixes.AsSpan(), StringComparison.InvariantCultureIgnoreCase);
        if (i == -1) return;

        int l = i;
        int r = i;
        char closingBracket = default;
        while (l > 0 && !BracketPairs.TryGetValue(title[l], out closingBracket)) l--;
        while (r + 1 < title.Length && title[r] != closingBracket) r++;
        bool inBrackets = l > 0;

        if (inBrackets)
        {
            l++;
        }
        else
        {
            l = i;
            r = i;
            while (r < title.Length && title[r] is not '|' and not '-' and not '/' && !BracketPairs.ContainsKey(title[r]) && !BracketPairs.Values.Contains(title[r])) r++;
        }

        ReadOnlySpan<char> part = title[l..r];

        foreach (string prefix in FeaturingSuffixes)
        {
            if (!part.TrimStart().StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase)) continue;

            part = part[prefix.Length..].Trim();

            featuring = part.ToString();
            if (inBrackets)
            {
                title = title[..(l - 1)].ToString() + title[(r + 1)..].ToString();
            }
            else
            {
                title = title[..l].ToString() + title[r..].ToString();
            }
            return;
        }

        warnings?.Add($"Feat prefix not found");
        return;
    }

    static void GuessRemix(ref ReadOnlySpan<char> title, out string? remixedBy, out bool isRemix, List<string>? warnings)
    {
        remixedBy = null;
        isRemix = false;

        int i = title.IndexOfAny(RemixSuffixes.AsSpan(), StringComparison.InvariantCultureIgnoreCase);
        if (i == -1) return;

        isRemix = true;

        {
            int l = i;
            int r = i;
            char closingBracket = default;
            while (l > 0 && !BracketPairs.TryGetValue(title[l], out closingBracket)) l--;
            if (closingBracket != default)
            {
                while (r < title.Length && title[r] != closingBracket) r++;

                ReadOnlySpan<char> part = title[(l + 1)..r];

                foreach (string suffix in RemixSuffixes)
                {
                    if (!part.TrimEnd().EndsWith(suffix, StringComparison.CurrentCultureIgnoreCase)) continue;

                    part = part[..^suffix.Length].TrimEnd();

                    remixedBy = part.ToString();
                    title = title[..l].ToString().TrimEnd() + ((r + 1 >= title.Length) ? string.Empty : title[(r + 1)..].ToString());
                    return;
                }
            }
        }

        {
            string[] parts = Split(title.ToString(), " - ");
            if (parts.Length > 1)
            {
                for (int j = 0; j < parts.Length; j++)
                {
                    string? part = parts[j];
                    foreach (string suffix in RemixSuffixes)
                    {
                        if (!part.TrimEnd().EndsWith(suffix, StringComparison.CurrentCultureIgnoreCase)) continue;

                        part = part[..^suffix.Length].TrimEnd();

                        remixedBy = part.ToString();
                        title = string.Join(" - ", parts.Where((_, k) => k != j));
                        return;
                    }
                }
            }
        }

        warnings?.Add($"Unimplemented remix format");
        return;
    }

    public static ImmutableArray<string> ParseArtists(string text)
    {
        string[] artistParts = [text];
        foreach (string separator in NameSeparators)
        {
            string[] v = Split(text, separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (v.Length > artistParts.Length) artistParts = v;
        }

        return [.. artistParts];
    }

    public static MusicMeta Guess(TagLib.Tag tag, List<string>? warnings = null)
    {
        MusicMeta submeta = Guess(tag.Title, warnings);

        if (!string.IsNullOrWhiteSpace(tag.Album)) submeta.Album = tag.Album;
        if (!string.IsNullOrWhiteSpace(tag.Copyright)) submeta.Copyright = tag.Copyright;
        if (tag.Year != default) submeta.Year = tag.Year;
        if (!string.IsNullOrWhiteSpace(tag.RemixedBy))
        {
            submeta.RemixedBy = tag.RemixedBy;
            submeta.IsRemix = true;
        }
        if (tag.Performers.Length != 0) submeta.Performers = [.. tag.Performers.Where(v => !v.Equals(submeta.RemixedBy, StringComparison.InvariantCultureIgnoreCase) && !v.Equals(submeta.Featuring, StringComparison.InvariantCultureIgnoreCase))];

        return submeta;
    }

    public static MusicMeta Guess(SoundCloud.Track track, List<string>? warnings = null)
    {
        string? artist = Confusables.Replace(track.PublisherMetadata?.Artist, Confusables.Equivalents)?.Trim();
        string title = (Confusables.Replace(track.Title, Confusables.Equivalents)?.Trim()) ?? string.Empty;

        MusicMeta fromTitle = Guess(title, warnings);

        ImmutableArray<string> artists = artist is null ? fromTitle.Performers.IsEmpty ? ParseArtists(Confusables.Replace(track.User?.Username, Confusables.Equivalents)?.Trim() ?? string.Empty) : fromTitle.Performers : ParseArtists(artist);

        return new MusicMeta(artists, fromTitle.Title)
        {
            Album = track.PublisherMetadata?.AlbumTitle,
            Featuring = fromTitle.Featuring,
            IsRemix = fromTitle.IsRemix,
            RemixedBy = fromTitle.RemixedBy,
            Year = (uint?)track.CreatedAt?.Year ?? default,
            AlbumArtists = fromTitle.AlbumArtists,
        };
    }

    public static MusicMeta Guess(IUploadedMedia video, List<string>? warnings = null)
    {
        ReadOnlySpan<char> artist = Confusables.Replace(video.Artist ?? string.Empty, Confusables.Equivalents).Trim();
        ReadOnlySpan<char> title = Confusables.Replace(video.Title ?? string.Empty, Confusables.Equivalents).Trim();

        const string TopicSuffix = " - Topic";

        bool isTopic = false;

        if (artist.EndsWith(TopicSuffix, StringComparison.InvariantCulture))
        {
            artist = artist[..^TopicSuffix.Length].TrimEnd();
            isTopic = true;
        }

        title = RemoveDummies(title.ToString(), AllDummies);
        title = RemoveExtraWhitespace(title.ToString());

        GuessRemix(ref title, out string? remixedBy, out bool isRemix, warnings);
        GuessFeaturing(ref title, out string? featuring, warnings);

        title = RemoveExtraWhitespace(title.ToString());

        if (string.IsNullOrWhiteSpace(remixedBy)) remixedBy = null;
        if (string.IsNullOrWhiteSpace(featuring)) featuring = null;

        ImmutableArray<string> artists = [artist.ToString()];

        if (!isTopic)
        {
            string[] titleSegments = [title.ToString()];
            string? separator = null;
            foreach (string _separator in PartSeparators)
            {
                string[] v = Split(title.ToString(), _separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (v.Length > titleSegments.Length)
                {
                    titleSegments = v;
                    separator = _separator;
                }
            }

            if (titleSegments.Length > 1)
            {
                artists = ParseArtists(titleSegments[0]);
                //if (artists.Length != 1 || !artists[0].Equals(artist.ToString(), StringComparison.InvariantCultureIgnoreCase))
                //{
                //    warnings?.Add($"Guessing artists from video title");
                //}
                title = string.Join(" - ", titleSegments[1..]);
            }
            else
            {
                artists = ParseArtists(artists[0]);
            }
        }

        artists = [.. artists.Where(artist => !string.Equals(remixedBy, artist, StringComparison.InvariantCultureIgnoreCase))];

        if (artist.Equals("Release", StringComparison.InvariantCulture)) artists = [];

        return new MusicMeta(artists, title.ToString())
        {
            RemixedBy = remixedBy,
            IsRemix = isRemix,
            Featuring = featuring,
        };
    }

    public static MusicMeta Guess(YoutubeExplode.Search.VideoSearchResult video, List<string>? warnings = null) => Guess(new GenericMedia(video.Url, video.Author.ChannelTitle, video.Title, video.Duration), warnings);

    public static MusicMeta Guess(PlaylistVideo video, List<string>? warnings = null) => Guess(new GenericMedia(video.Url, video.Author.ChannelTitle, video.Title, video.Duration), warnings);

    public static MusicMeta Guess(YoutubeExplode.Videos.Video video, List<string>? warnings = null)
    {
        MusicMeta res = Guess(new GenericMedia(video.Url, video.Author.ChannelTitle, video.Title, video.Duration), warnings);

        List<string> _warnings = [];

        GeneratedDescription? desc = ParseGeneratedDescription(video.Description, _warnings);
        warnings?.AddRange(_warnings);
        _warnings.Clear();

        if (desc is not null)
        {
            Dictionary<string, List<string>> roles = [];

            foreach (KeyValuePair<string, ImmutableArray<string>> item in desc.Metadata)
            {
                if (item.Key == "Released on")
                {
                    if (item.Value.Length != 1)
                    {
                        warnings?.Add($"Multiple release dates");
                    }
                    else if (!uint.TryParse(item.Value[0].Split('-')[0], out uint _year))
                    {
                        warnings?.Add($"Invalid release date");
                    }
                    else
                    {
                        res.Year = _year;
                    }
                }
                else
                {
                    foreach (string name in item.Value)
                    {
                        if (!roles.TryGetValue(name, out List<string>? others))
                        {
                            others = roles[name] = [];
                        }
                        others.Add(item.Key);
                    }
                }
            }

            HashSet<string> artists = [with(StringComparer.InvariantCultureIgnoreCase)];
            HashSet<string> remixers = [with(StringComparer.InvariantCultureIgnoreCase)];
            HashSet<string> publishers = [with(StringComparer.InvariantCultureIgnoreCase)];
            HashSet<string> composers = [with(StringComparer.InvariantCultureIgnoreCase)];

            bool IsMentioned(string name)
            {
                return desc.Keywords.Any(v => v.Contains(name, StringComparison.InvariantCultureIgnoreCase));
            }

            foreach ((string name, List<string> role) in roles)
            {
                if (role.Any(r => r is "Artist" or "Performer" or "Main Artist" or "Author"))
                {
                    if (res.Performers.IsNullOrEmpty() || IsMentioned(name))
                    {
                        artists.Add(name);
                    }
                }
                else if (role.Any(r => r is "Authors"))
                {
                    foreach (string n in Split(name, ", "))
                    {
                        if (res.Performers.IsNullOrEmpty() || IsMentioned(n))
                        {
                            artists.Add(n);
                        }
                    }
                }
                else if (role.Any(r => r is "Remixer"))
                {
                    if (IsMentioned(name))
                    {
                        remixers.Add(name);
                    }
                    else
                    {
                        Debugger.Break();
                        warnings?.Add($"Remixer \"{name}\" not mentioned");
                    }
                }
                else if (role.Any(r => r is "Music Publisher"))
                {
                    publishers.Add(name);
                }
                else if (role.Any(r => r is "Composer" or "Composer Lyricist"))
                {
                    composers.Add(name);
                }
            }

            foreach (string keyword in desc.Keywords)
            {
                if ((res.Title is not null && res.Title.Equals(keyword, StringComparison.InvariantCultureIgnoreCase)) || res.GetTitleText().Equals(keyword, StringComparison.InvariantCultureIgnoreCase)) continue;
                if (artists.Contains(keyword)) continue;
                if (remixers.Contains(keyword)) continue;
                if (publishers.Contains(keyword)) continue;
                if (composers.Contains(keyword)) continue;

                if (res.Performers.Any(v => v.Equals(keyword, StringComparison.InvariantCultureIgnoreCase)))
                {
                    artists.Add(keyword);
                    continue;
                }

                //List<string> role = roles.TryGetValue(keyword, out List<string>? _0) ? _0 : [];
                //if (role.Count == 0) continue;
            }


            res.Copyright = desc.Copyright;

            if (!desc.Album.Equals(res.Album, StringComparison.InvariantCultureIgnoreCase))
            {
                res.Album = desc.Album;
            }

            if (remixers.Count == 1)
            {
                res.RemixedBy = remixers.First();
                res.IsRemix = true;
            }
            else if (remixers.Count > 1)
            {
                warnings?.Add($"Multiple remixers");
            }

            if (artists.Count > 0)
            {
                res.Performers = [.. artists];
            }

            warnings?.AddRange(_warnings);
        }

        return res;
    }

    public static MusicMeta Guess(ReadOnlySpan<char> text, List<string>? warnings = null)
    {
        text = RemoveDummies(text.ToString(), AllDummies);
        text = RemoveExtraWhitespace(text.ToString());

        GuessRemix(ref text, out string? remixedBy, out bool isRemix, warnings);
        GuessFeaturing(ref text, out string? featuring, warnings);

        text = RemoveExtraWhitespace(text.ToString());

        ReadOnlySpan<string> parts = Split(text.ToString(), " - ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length < 2)
        {
            warnings?.Add($"It has {parts.Length} part");
            return new MusicMeta([], text.ToString())
            {
                RemixedBy = remixedBy,
                IsRemix = isRemix,
                Featuring = featuring,
            };
        }

        if (parts.Length > 2)
        {
            if (parts[1].Equals(parts[0], StringComparison.InvariantCultureIgnoreCase))
            {
                parts = parts[1..];
            }
        }

        if (parts.Length >= 2 && remixedBy is null)
        {
            if (parts[^1].Contains("remix", StringComparison.InvariantCultureIgnoreCase))
            {
                string part = parts[^1];
                foreach (string suffix in RemixSuffixes)
                {
                    if (!part.EndsWith(suffix, StringComparison.CurrentCultureIgnoreCase)) continue;

                    part = part[..^suffix.Length].TrimEnd();
                    remixedBy = part.ToString();

                    parts = parts[..^1];
                    goto ok;
                }
                warnings?.Add($"Remix suffix not found");
            ok:;
            }
        }

        if (parts.Length == 1)
        {
            return new MusicMeta([], parts[0])
            {
                RemixedBy = remixedBy,
                IsRemix = isRemix,
                Featuring = featuring,
            };
        }

        if (parts.Length > 2)
        {
            warnings?.Add($"It has more than two parts");
        }

        ImmutableArray<string> artists = [.. ParseArtists(parts[0]).Where(artist => !string.Equals(remixedBy, artist, StringComparison.InvariantCultureIgnoreCase))];
        string title = string.Join(" - ", parts[1..]);

        return new MusicMeta(artists, title)
        {
            RemixedBy = remixedBy,
            IsRemix = isRemix,
            Featuring = featuring,
        };
    }

    public class GeneratedDescription
    {
        public required string ProvidedBy { get; init; }
        public required ImmutableArray<string> Keywords { get; init; }
        public required string Album { get; init; }
        public required string Copyright { get; init; }
        public required ImmutableDictionary<string, ImmutableArray<string>> Metadata { get; init; }
    }

    public static GeneratedDescription? ParseGeneratedDescription(string description, List<string>? issues)
    {
        string[] lines = description.Split('\n');
        if (lines[^1] != "Auto-generated by YouTube.")
        {
            return null;
        }

        if (lines.Length < 8)
        {
            issues?.Add($"Invalid generated description");
            return null;
        }

        const string ProvidedByPrefix = "Provided to YouTube by ";
        string providedBy = lines[0];
        if (!providedBy.StartsWith(ProvidedByPrefix))
        {
            issues?.Add($"Invalid provider line");
            return null;
        }
        else
        {
            providedBy = providedBy[ProvidedByPrefix.Length..];
        }

        ImmutableArray<string> keywords = [.. Split(lines[2], " · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(v => Confusables.Replace(v, Confusables.Equivalents))];

        string album = Confusables.Replace(lines[4], Confusables.Equivalents);

        if (string.IsNullOrWhiteSpace(album))
        {
            issues?.Add($"Empty album");
        }

        string copyright = lines[6];

        if (string.IsNullOrWhiteSpace(copyright))
        {
            issues?.Add($"Empty copyright");
        }
        else if (!copyright.StartsWith("℗ "))
        {
            issues?.Add($"Invalid copyright");
        }
        else
        {
            copyright = copyright[2..];
        }

        Dictionary<string, List<string>> metadata = [];
        for (int i = 7; i < lines.Length - 1; i++)
        {
            string line = lines[i];
            if (string.IsNullOrEmpty(line)) continue;

            if (!line.Contains(':'))
            {
                issues?.Add($"Invalid meta line \"{line}\"");
                continue;
            }

            string[] k = Split(line.Split(':')[0].Trim(), ",", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            string v = Confusables.Replace(line.Split(':')[1], Confusables.Equivalents).Trim();

            for (int j = 0; j < k.Length; j++)
            {
                string w = k[j];
                w = w.Replace("  ", " ").Replace("  ", " ");

                if (!metadata.TryGetValue(w, out List<string>? values))
                {
                    values = metadata[w] = [];
                }
                values.Add(v);
            }
        }

        return new()
        {
            ProvidedBy = providedBy,
            Keywords = keywords,
            Album = album,
            Copyright = copyright,
            Metadata = [.. metadata.Select(v => new KeyValuePair<string, ImmutableArray<string>>(v.Key, [.. v.Value]))],
        };
    }
}
