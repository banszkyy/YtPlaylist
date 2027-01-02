using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using Logger;
using YoutubeExplode.Videos;
using YtPlaylist.Spotify;

namespace YtPlaylist;

static class SpotifyUtils
{
    public static async Task<IEntity?> MatchTrack(MusicFile musicFile, Library library, SpotifyClient client, AppArguments arguments, HarLogger? har, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrEmpty(musicFile.DescriptionMeta.SpotifyId))
        {
            return await client.GetTrack(musicFile.DescriptionMeta.SpotifyId, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(arguments.SpotifyDebugPath)) Directory.CreateDirectory(Path.Combine(arguments.SpotifyDebugPath, musicFile.Playlist.Title));

        using FileWriter? writer = arguments.SpotifyDebugPath is null ? null : new FileWriter(Path.Combine(arguments.SpotifyDebugPath!, musicFile.Playlist.Title, Path.GetFileNameWithoutExtension(musicFile.Path) + ".md"));

        MusicMeta searchingMeta = musicFile.Meta;
        if (searchingMeta.Performers.Length == 0)
        {
            musicFile.TagsFile ??= TagLib.File.Create(musicFile.Path, TagLib.ReadStyle.PictureLazy);
            searchingMeta = MetaGuesser.Guess(musicFile.TagsFile.Tag);
        }

        return await MatchTrack(searchingMeta, musicFile.Video is not null ? new YouTubeMedia(musicFile.Video) : musicFile.PlaylistVideo is not null ? new YouTubeMedia(musicFile.PlaylistVideo) : null, writer, library, client, arguments, har, cancellationToken);
    }

    public static async Task<IEntity?> MatchTrack(MusicMeta meta, IUploadedMedia? media, FileWriter? logWriter, Library? library, SpotifyClient client, AppArguments arguments, HarLogger? har, CancellationToken cancellationToken = default)
    {
        FileWriter? writer = logWriter;

        MusicMeta searchingMeta = meta;

        writer?.WriteLine();
        writer?.WriteLine($"# {searchingMeta}");
        writer?.WriteLine();
        writer?.WriteLine("```json");
        writer?.WriteLine(searchingMeta.ToJSON());
        writer?.WriteLine("```");
        writer?.WriteLine();

        if (searchingMeta.Performers.Length == 0)
        {
            writer?.WriteLine($"⚠ Music file has no performers");
            return null;
        }

        if (string.IsNullOrWhiteSpace(searchingMeta.Title))
        {
            writer?.WriteLine($"⚠ Music file has no title");
            return null;
        }

        ImmutableDictionary<int, string?> confusablesAccentsMap = Confusables.CombineMaps(await Confusables.Fetch(arguments, har), Confusables.Accents);
        ImmutableDictionary<int, string?> equivalentsAccentsMap = Confusables.CombineMaps(Confusables.Equivalents, Confusables.Accents);
        MetaStringEqualityComparer metaStringEqualityComparer = new(confusablesAccentsMap, StringComparison.InvariantCultureIgnoreCase, 0);

        List<string> userPermalinks = [];
        List<string> artistPermalinks = [];
        List<string> playlistPermalinks = [];
        List<string> trackPermalinks = [];
        List<string> albumPermalinks = [];

        if (media is YouTubeMedia ytMedia && library is not null)
        {
            Regex spotifyLinkRegex = new(@"https?:\/\/(\w*\.)?spotify\.com([\w-_\/]+)");

            foreach (Video? video in library.Musics.Where(v => v.Video is not null && v.Video.Author.ChannelId.Value == ytMedia.Author.ChannelId.Value).Select(v => v.Video))
            {
                if (video is null) continue;

                foreach (Uri link in spotifyLinkRegex.Matches(video.Description).Select(v => new Uri(v.Value, UriKind.Absolute)))
                {
                    writer?.WriteLine($"Spotify url: {link}");

                    ImmutableArray<string> segments = [.. link.Segments.Skip(1).Select(v => v.TrimEnd('/'))];

                    for (int i = 0; i < segments.Length; i += 2)
                    {
                        switch (segments[i])
                        {
                            case "user":
                                if (i + 1 < segments.Length) userPermalinks.Add(segments[i + 1]);
                                else Debugger.Break();
                                break;
                            case "artist":
                                if (i + 1 < segments.Length) artistPermalinks.Add(segments[i + 1]);
                                else Debugger.Break();
                                break;
                            case "track":
                                if (video.Id.Value == ytMedia.Id)
                                {
                                    if (i + 1 < segments.Length) trackPermalinks.Add(segments[i + 1]);
                                    else Debugger.Break();
                                }
                                break;
                            case "playlist":
                                if (video.Id.Value == ytMedia.Id)
                                {
                                    if (i + 1 < segments.Length) playlistPermalinks.Add(segments[i + 1]);
                                    else Debugger.Break();
                                }
                                break;
                            case "album":
                                if (video.Id.Value == ytMedia.Id)
                                {
                                    if (i + 1 < segments.Length) albumPermalinks.Add(segments[i + 1]);
                                    else Debugger.Break();
                                }
                                break;
                            default:
                                Debugger.Break();
                                break;
                        }
                    }
                }
            }
        }

        if (trackPermalinks.Count == 1)
        {
            Track0 W = await client.GetTrack($"spotify:track:{trackPermalinks[0]}", cancellationToken);
            writer?.WriteLine($"## ✅ CONFIRMED MATCH");
            return new SearchResultItem()
            {
                AlbumOfTrack = W.AlbumOfTrack,
                Artists = new()
                {
                    Items = [
                        .. W.FirstArtist?.Items.Select(v => new Artist0()
                        {
                            Uri = v.Uri,
                            Profile = v.Profile,
                        }) ?? [],
                        .. W.OtherArtists?.Items.Select(v => new Artist0()
                        {
                            Uri = v.Uri,
                            Profile = new Profile()
                            {
                                Name = v.Name,
                            },
                        }) ?? []
                    ]
                },
                Associations = W.Associations,
                ContentRating = W.ContentRating,
                Duration = W.Duration,
                Id = W.Id,
                Name = W.Name,
                Playability = W.Playability,
                Uri = W.Uri,
                VisualIdentity = W.VisualIdentity,
            };
        }

        StringBuilder query = new();
        query.Append($"{string.Join(' ', searchingMeta.Performers)} ");
        if (!string.IsNullOrWhiteSpace(searchingMeta.Title)) query.Append(searchingMeta.Title);
        if (!string.IsNullOrWhiteSpace(searchingMeta.RemixedBy)) query.Append($" {searchingMeta.RemixedBy} Remix");
        writer?.WriteLine($"Query: [{query}](https://open.spotify.com/search/{HttpUtility.UrlPathEncode(query.ToString())}/tracks)");
        writer?.WriteLine();

        ImmutableArray<MatchedSearchResultItem> queryRes = await client.SearchTracks(
            query.ToString(),
            offset: 0,
            limit: 10,
            cancellationToken: cancellationToken);

        if (queryRes.Length == 0)
        {
            if (!arguments.IgnoreSpotifyMatchWarnings) Log.Warning($"Absolute no track found for query \"{query}\" (check https://open.spotify.com/search/{HttpUtility.UrlPathEncode(query.ToString())}/tracks )");
            writer?.WriteLine($"## ❌ NO MATCH (nothing)");
            return null;
        }

        MatchedSearchResultItem? bestMatch = null;
        int bestMatchScore = 0;
        ImmutableArray<string> bestMatchIssues = [];
        foreach (MatchedSearchResultItem item in queryRes)
        {
            if (item.Item.Data.Uri == null)
            {
                writer?.WriteLine($"⚠ Track \"{item.Item.Data.Name}\" has no uri, skipping");
                continue;
            }

            if (!item.Item.Data.Uri.StartsWith("spotify:track:"))
            {
                writer?.WriteLine($"⚠ Search result item \"{item.Item.Data.Name}\" is not a track, skipping");
                continue;
            }

            bool artistMatch = false;
            bool titleMatch = false;
            bool remixMatch = false;
            List<string> artistMatchIssues = [];
            List<string> titleMatchIssues = [];
            List<string> remixMatchIssues = [];

            bool MatchArtists(ImmutableArray<string> scArtists)
            {
                ImmutableArray<string> a = scArtists;
                ImmutableArray<string> b = searchingMeta.Performers;

                foreach (string suffix in new string[]
                {
                    "music",
                    "official",
                })
                {
                    a = [.. a.Select(v => v.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? v[..^suffix.Length].TrimEnd() : v)];
                    b = [.. b.Select(v => v.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? v[..^suffix.Length].TrimEnd() : v)];
                }

                int overlap = 0;
                foreach (string p in b)
                {
                    if (a.Contains(p, metaStringEqualityComparer))
                    {
                        overlap++;
                    }
                }

                if (overlap == 0)
                {
                    foreach (string? p in b.SelectMany(v => MetaGuesser.Split(v, " & ")))
                    {
                        if (a.Contains(p, metaStringEqualityComparer))
                        {
                            overlap++;
                        }
                    }
                }

                return overlap > 0; // FIXME
            }

            if (item.Item.Data.Artists is not null)
            {
                {
                    int overlap = 0;

                    foreach (Artist0 artist in item.Item.Data.Artists.Items)
                    {
                        if (artistPermalinks.Contains(artist.Uri.Split(':')[^1]))
                        {
                            overlap++;
                        }
                    }

                    if (overlap > 0)
                    {
                        artistMatch = true;
                        goto s;
                    }
                }

                ImmutableArray<string> scArtists = [.. item.Item.Data.Artists.Items.Select(v => Confusables.Replace(v.Profile?.Name, Confusables.Equivalents))!];

                artistMatch = MatchArtists(scArtists);

                if (!artistMatch)
                {
                    artistMatchIssues.Add($"Artist \"{string.Join(" & ", scArtists)}\" doesn't match with \"{string.Join(" & ", searchingMeta.Performers)}\"");
                }

            s:;
            }
            else
            {
                Debugger.Break();
                artistMatch = false;
                artistMatchIssues.Add($"No reliable artist found for track");
            }

            if (item.Item.Data.Name is not null)
            {
                titleMatch = metaStringEqualityComparer.Equals(Confusables.Replace(item.Item.Data.Name, Confusables.Equivalents), searchingMeta.Title);

                if (!titleMatch)
                {
                    MusicMeta titleMeta = MetaGuesser.Guess(Confusables.Replace(item.Item.Data.Name, Confusables.Equivalents));

                    if (metaStringEqualityComparer.Equals(titleMeta.Title, searchingMeta.Title))
                    {
                        titleMatch = true;

                        remixMatch = titleMeta.IsRemix == searchingMeta.IsRemix && metaStringEqualityComparer.Equals(titleMeta.RemixedBy, searchingMeta.RemixedBy);
                        if (!remixMatch)
                        {
                            if (searchingMeta.RemixedBy is null) titleMatchIssues.Add($"Remixer detected but searching for none");
                            else if (titleMeta.RemixedBy is null) remixMatchIssues.Add($"Remixer not detected but searching for \"{searchingMeta.RemixedBy}\"");
                            else remixMatchIssues.Add($"Remixer \"{titleMeta.RemixedBy}\" doesn't match with \"{searchingMeta.RemixedBy}\"");
                        }
                    }
                    else
                    {
                        titleMatchIssues.Add($"Title \"{item.Item.Data.Name}\" doesn't match with \"{searchingMeta.Title}\"");
                    }
                }
            }
            else
            {
                Debugger.Break();
                titleMatch = false;
                titleMatchIssues.Add($"No reliable title found for track");
            }

            remixMatch = meta.RemixedBy is null;

            int score = 10 + (artistMatch ? 1 : 0) + (titleMatch ? 1 : 0) + (remixMatch ? 1 : 0);

            if (artistMatch) artistMatchIssues.Clear();
            else if (artistMatchIssues.Count == 0) artistMatchIssues.Add($"Artists not matched");

            if (titleMatch) titleMatchIssues.Clear();
            else if (titleMatchIssues.Count == 0) titleMatchIssues.Add($"Title not matched");

            if (remixMatch) remixMatchIssues.Clear();
            else if (remixMatchIssues.Count == 0) remixMatchIssues.Add($"Remixer not matched");

            if (score > bestMatchScore || bestMatch is null)
            {
                bestMatch = item;
                bestMatchScore = score;
                bestMatchIssues = [.. artistMatchIssues, .. titleMatchIssues, .. remixMatchIssues];
            }

            if (!artistMatch)
            {
                continue;
            }

            if (!titleMatch)
            {
                continue;
            }

            if (!remixMatch)
            {
                continue;
            }

            writer?.WriteLine($"## ✅ MATCH");

            return item.Item.Data;
        }

        writer?.WriteLine($"## ❌ NO MATCH");

        if (!arguments.IgnoreSpotifyMatchWarnings)
        {
            if (bestMatchIssues.Length == 0) throw new UnreachableException();
            if (bestMatch is null) throw new UnreachableException();

            Log.WarningNoprefix($"Match issues for {bestMatch.Item.Data.Name}:");
            foreach (string issue in bestMatchIssues)
            {
                Log.WarningNoprefix($"  {issue}");
            }
        }

        return null;
    }
}
