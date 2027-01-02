using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Web;
using Google.Apis.YouTube.v3;
using HttpCache;
using Logger;
using YoutubeExplode;
using YoutubeExplode.Playlists;
using YoutubeExplode.Videos;
using YtPlaylist.SoundCloud;

namespace YtPlaylist.Actions;

sealed class Matcher(AppArgumentsCopy arguments)
{
    public async Task Copy(CancellationToken cancellationToken = default)
    {
        using HarLogger? har = arguments.Har is null ? null : new(arguments.Har);

        async Task<SoundCloudClient> CreateSoundCloudClient()
        {
            SoundCloudClient sc = new(arguments.SoundCloudCredentials, arguments.SoundCloudCookies, string.IsNullOrEmpty(arguments.HttpCachePath) ? NullCache.Default : new FileRequestCache(Path.Combine(arguments.HttpCachePath, "SoundCloud"))
            {
                Timeout = arguments.HttpCacheLifetime.Value,
            }, har);

            Log.MinorAction($"Initializing SoundCloud client");
            await sc.Initialize(cancellationToken);

            return sc;
        }

        async Task<YoutubeClient> CreateYtExplodeClient()
        {
            return new YoutubeClient(HttpClientFactory.Create("YouTube", logger: har));
        }

        async Task<YouTubeService> CreateYtClient()
        {
            Log.MinorAction("Logging in to YouTube");
            return await YoutubeServiceFactory.CreateAsync(arguments.YouTubeCredentialsPath ?? throw new UnreachableException(), Path.Combine(arguments.HttpCachePath, "token_cache"), cancellationToken);
        }

        ImmutableDictionary<int, string?> equivalentsAccentsMap = Confusables.CombineMaps(Confusables.Equivalents, Confusables.Accents);

        SoundCloudClient? sc = null;
        YoutubeClient? yt = null;
        YouTubeService? yt2 = null;

        string sourceName;
        string destinationName;

        Func<IUploadedMedia, Task<IUploadedMedia?>> CreateYouTubeMatcher() => async track =>
        {
            yt ??= await CreateYtExplodeClient();
            MusicMeta scMeta = MetaGuesser.Guess(track);

            return await YouTubeUtils.Match(scMeta, track, null, null, yt, arguments, cancellationToken);
        };

        Func<IUploadedMedia, Task<IUploadedMedia?>> CreateSoundCloudMatcher() => async track =>
        {
            sc ??= await CreateSoundCloudClient();
            MusicMeta scMeta = MetaGuesser.Guess(track);

            return await SoundCloudUtils.MatchTrack(scMeta, track, null, null, sc, arguments, cancellationToken);
        };

        Func<IEnumerable<(IUploadedMedia, IUploadedMedia)>, Task> CreateYouTubeWriter(string playlistId) => async matches =>
        {
            foreach ((IUploadedMedia _, IUploadedMedia result) in matches)
            {
                if (result is not YouTubeMedia youTubeMedia) throw new UnreachableException();

                PlaylistItemsResource.ListRequest listRequest = yt2.PlaylistItems.List("id,snippet");
                listRequest.PlaylistId = playlistId;
                listRequest.VideoId = youTubeMedia.Id;
                listRequest.MaxResults = 1;

                Google.Apis.YouTube.v3.Data.PlaylistItemListResponse listResponse = await listRequest.ExecuteAsync(cancellationToken);

                if (listResponse.Items.Count > 0)
                {
                    //Log.Info($"YouTube video {result.Uri} is already in playlist https://www.youtube.com/playlist?list={playlistId}");
                    continue;
                }

                PlaylistItemsResource.InsertRequest insertRequest = yt2.PlaylistItems.Insert(new Google.Apis.YouTube.v3.Data.PlaylistItem()
                {
                    Snippet = new Google.Apis.YouTube.v3.Data.PlaylistItemSnippet()
                    {
                        PlaylistId = playlistId,
                        Position = null,
                        ResourceId = new Google.Apis.YouTube.v3.Data.ResourceId()
                        {
                            Kind = "youtube#video",
                            VideoId = youTubeMedia.Id,
                        }
                    }
                }, "snippet");

                Google.Apis.YouTube.v3.Data.PlaylistItem insertResponse = await insertRequest.ExecuteAsync(cancellationToken);
                Log.Info($"YouTube video https://www.youtube.com/watch?v={youTubeMedia.Id} added to playlist {playlistId}");
            }
        };

        Func<IEnumerable<(IUploadedMedia, IUploadedMedia)>, Task> CreateSoundCloudWriter(long playlistId) => async matches =>
        {
            SoundCloud.Playlist playlist = await sc.GetPlaylist(playlistId, cancellationToken);

            List<long> tracks = [.. playlist.Tracks.Select(v => v.Id)];

            foreach (Track item in matches.Select(v => v.Item2 as Track).Where(v => v is not null)!)
            {
                if (tracks.Contains(item.Id))
                {
                    //Log.Info($"SoundCloud track {item.Uri} is already in playlist {playlist.Uri}");
                }
                else
                {
                    Log.Info($"SoundCloud track {item.Uri} added to playlist {playlist.Uri}");
                    tracks.Add(item.Id);
                }
            }

            await sc.UpdatePlaylistItems(playlistId, tracks, cancellationToken);
        };

        Func<IEnumerable<(IUploadedMedia, IUploadedMedia)>, Task> CreateSoundCloudLikesWriter() => async matches =>
        {
            foreach (Track item in matches.Select(v => v.Item2 as Track).Where(v => v is not null)!)
            {
                await sc.AddLike(sc.UserId, item.Id, cancellationToken);
                Log.Info($"SoundCloud track {item.Uri} added to likes");
            }
        };

        Func<Task<IEnumerable<IUploadedMedia>>> reader;
        Func<IEnumerable<(IUploadedMedia, IUploadedMedia)>, Task> writer;
        Func<IUploadedMedia, Task<IUploadedMedia?>> matcher;

        if (File.Exists(arguments.Source))
        {
            sourceName = $"file {arguments.Source}";
            reader = async () =>
            {
                List<IUploadedMedia> sourceTracks = [];

                foreach (string line in File.ReadAllLines(arguments.Source))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    if (!Uri.TryCreate(line, UriKind.Absolute, out Uri? uri))
                    {
                        Log.Warning($"Invalid url \"{line}\"");
                        continue;
                    }

                    if (uri.Host.EndsWith("soundcloud.com"))
                    {
                        sc ??= await CreateSoundCloudClient();
                        Log.Debug($"Fetching SoundCloud track {uri.LocalPath}");
                        Track? track = await sc.GetTrackFromPermalink(uri.LocalPath, cancellationToken);
                        if (track is null)
                        {
                            Log.Error($"SoundCloud track not found for \"{uri}\"");
                            continue;
                        }
                        sourceTracks.Add(track);
                    }
                    else if (uri.Host == "youtube.com")
                    {
                        string? videoId = HttpUtility.ParseQueryString(uri.Query).Get("v");
                        if (string.IsNullOrEmpty(videoId))
                        {
                            Log.Error($"Invalid YouTube URI \"{uri}\"");
                        }
                        else
                        {
                            yt ??= await CreateYtExplodeClient();
                            Log.Debug($"Fetching YouTube video {videoId}");
                            Video video = await yt.Videos.GetAsync(videoId, cancellationToken);
                            sourceTracks.Add(new YouTubeMedia(video));
                        }
                    }
                    else
                    {
                        Log.Error($"Unimplemented URI \"{uri}\"");
                    }
                }

                return sourceTracks;
            };
        }
        else if (Uri.TryCreate(arguments.Source, UriKind.RelativeOrAbsolute, out Uri? sourceUri) && sourceUri.IsAbsoluteUri)
        {
            if (sourceUri.Authority == "soundcloud.com")
            {
                if (new Regex(@"^/([^/]+)/likes").TryMatch(sourceUri.AbsolutePath, out Match? m))
                {
                    sc ??= await CreateSoundCloudClient();
                    string userPermalink = m.Groups[1].Value;
                    long userId;
                    if (userPermalink == "you")
                    {
                        userId = sc.UserId;
                        sourceName = "your SoundCloud likes";
                    }
                    else
                    {
                        User? user = await sc.GetUserFromPermalink(userPermalink, cancellationToken);
                        if (user is null)
                        {
                            Log.Error($"SoundCloud user \"{userPermalink}\" not found");
                            return;
                        }
                        userId = user.Id;
                        sourceName = $"{user.Username}'s SoundCloud likes";
                    }

                    reader = async () =>
                    {
                        return await sc.GetLikes(userId, cancellationToken: cancellationToken).Select(v => v.Track).ToArrayAsync(cancellationToken);
                    };
                }
                else if (new Regex(@"^/([^/]+)/sets/([^/]+)").TryMatch(sourceUri.AbsolutePath, out m))
                {
                    sc ??= await CreateSoundCloudClient();
                    SoundCloud.Playlist? playlist = await sc.GetPlaylistFromPermalink(m.Groups[1].Value, m.Groups[2].Value, cancellationToken);
                    if (playlist is null)
                    {
                        Log.Error($"SoundCloud playlist \"{m.Groups[2].Value}\" of user \"{m.Groups[1].Value}\" not found");
                        return;
                    }

                    sourceName = $"{m.Groups[1].Value}'s SoundCloud playlist {playlist.Title ?? m.Groups[2].Value}";
                    reader = async () =>
                    {
                        List<IUploadedMedia> res = [];
                        foreach (Track[] chunk in playlist.Tracks.Chunk(5))
                        {
                            IReadOnlyList<Track> tracks = await sc.GetTracks(chunk.Select(v => v.Id), cancellationToken);
                            res.AddRange(tracks);
                        }
                        return res;
                    };
                }
                else
                {
                    Log.Error($"Invalid SoundCloud URI \"{sourceUri}\"");
                    return;
                }
            }
            else if (sourceUri.Authority == "www.youtube.com" || sourceUri.Authority == "youtube.com")
            {
                if (sourceUri.AbsolutePath == "/playlist")
                {
                    string? playlistId = HttpUtility.ParseQueryString(sourceUri.Query).Get("list");
                    if (playlistId is null)
                    {
                        Log.Error($"Invalid YouTube playlist URI \"{sourceUri}\"");
                        return;
                    }

                    if (playlistId == "WL")
                    {
                        Log.Error($"YouTube watch later playlist not supported yet");
                        return;
                    }

                    sourceName = $"YouTube playlist https://www.youtube.com/playlist?list={playlistId}";
                    reader = async () =>
                    {
                        List<IUploadedMedia> res = [];
                        yt = await CreateYtExplodeClient();
                        return await yt.Playlists.GetVideosAsync(playlistId, cancellationToken).Select(v => new YouTubeMedia(v)).ToArrayAsync();
                    };
                }
                else
                {
                    Log.Error($"Invalid YouTube URI \"{sourceUri}\"");
                    return;
                }
            }
            else
            {
                Log.Error($"Invalid URI \"{sourceUri}\"");
                return;
            }
        }
        else
        {
            Log.Error($"Invalid source \"{arguments.Source}\"");
            return;
        }

        if (Uri.TryCreate(arguments.Destination, UriKind.RelativeOrAbsolute, out Uri? destinationUri) && destinationUri.IsAbsoluteUri)
        {
            if (destinationUri.Authority == "soundcloud.com")
            {
                if (destinationUri.AbsolutePath == "/you/likes")
                {
                    destinationName = $"your likes";
                    sc ??= await CreateSoundCloudClient();
                    matcher = CreateSoundCloudMatcher();
                    writer = CreateSoundCloudLikesWriter();
                }
                else
                {
                    Match m = new Regex(@"^/([^/]+)/sets/([^/]+)").Match(destinationUri.AbsolutePath);
                    if (!m.Success)
                    {
                        Log.Error($"Invalid SoundCloud URI \"{destinationUri}\"");
                        return;
                    }

                    sc ??= await CreateSoundCloudClient();
                    SoundCloud.Playlist? playlist = await sc.GetPlaylistFromPermalink(m.Groups[1].Value, m.Groups[2].Value, cancellationToken);
                    if (playlist is null)
                    {
                        Log.Error($"SoundCloud playlist \"{m.Groups[2].Value}\" of user \"{m.Groups[1].Value}\" not found");
                        return;
                    }

                    destinationName = $"{playlist.User?.Username ?? m.Groups[1].Value}'s SoundCloud playlist {playlist.Title ?? m.Groups[2].Value}";
                    matcher = CreateSoundCloudMatcher();
                    writer = CreateSoundCloudWriter(playlist.Id);
                }
            }
            else if (destinationUri.Authority == "www.youtube.com" || destinationUri.Authority == "youtube.com")
            {
                if (destinationUri.AbsolutePath == "/playlist")
                {
                    string? playlistId = HttpUtility.ParseQueryString(destinationUri.Query).Get("list");
                    if (playlistId is null)
                    {
                        Log.Error($"Invalid YouTube playlist URI \"{destinationUri}\"");
                        return;
                    }

                    if (playlistId == "WL")
                    {
                        Log.Error($"YouTube watch later playlist not supported yet");
                        return;
                    }

                    if (arguments.YouTubeCredentialsPath is null)
                    {
                        Log.Error($"YouTube credentials not provided");
                        return;
                    }

                    if (!File.Exists(arguments.YouTubeCredentialsPath))
                    {
                        Log.Error($"YouTube credentials file not found");
                        return;
                    }

                    destinationName = $"YouTube playlist https://youtube.com/playlist?list={playlistId}";
                    yt2 ??= await CreateYtClient();
                    matcher = CreateYouTubeMatcher();
                    writer = CreateYouTubeWriter(playlistId);
                }
                else
                {
                    Log.Error($"Invalid YouTube URI \"{destinationUri}\"");
                    return;
                }
            }
            else
            {
                Log.Error($"Invalid URI \"{destinationUri}\"");
                return;
            }
        }
        else
        {
            Log.Error($"Invalid destination \"{arguments.Destination}\"");
            return;
        }

        if (arguments.IssuesFile is not null) File.WriteAllText(arguments.IssuesFile, string.Empty);

        Log.Section($"Copying from {sourceName} to {destinationName}");

        List<(IUploadedMedia A, IUploadedMedia B)> matches = [];

        Log.MajorAction($"Fetching");

        IUploadedMedia[] sourceTracks = [.. await reader()];

        Log.MajorAction($"Matching ({sourceTracks.Length})");

        foreach (IUploadedMedia track in sourceTracks.Distinct(UploadedMediaComparer.Instance))
        {
            IUploadedMedia? best = await matcher(track);

            if (best is not null)
            {
                matches.Add((track, best));
            }
            else
            {
                Log.Warning($"{(track.Artist is null ? null : $"{track.Artist} - ")}{track.Title} not matched");
                if (arguments.IssuesFile is not null) File.AppendAllText(arguments.IssuesFile, $"{track.Uri}{Environment.NewLine}");
            }
        }

        Log.MajorAction($"Writing ({matches.Count})");

        await writer(matches);

        Log.Section($"Done");
        Console.WriteLine();
    }
}
