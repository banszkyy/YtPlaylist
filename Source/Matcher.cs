using System.Collections.Immutable;
using System.Diagnostics;
using System.Web;
using Google.Apis.YouTube.v3;
using HttpCache;
using Logger;
using YoutubeExplode;
using YoutubeExplode.Search;
using YoutubeExplode.Videos;
using YtPlaylist.SoundCloud;

namespace YtPlaylist;

static class Matcher
{
    public static async Task Copy(AppActionCopy options, AppArguments arguments, HarLogger? har, ImmutableArray<NetscapeCookieFile.Cookie> soundcloudCookies, CancellationToken cancellationToken = default)
    {
        Log.Section($"Copying from {options.Source} to {options.Destination}");

        async Task<SoundCloudClient> CreateSoundCloudClient()
        {
            SoundCloudClient sc = new(arguments.SoundCloudCredentials, soundcloudCookies, string.IsNullOrEmpty(arguments.HttpCachePath) ? NullCache.Default : new FileRequestCache(Path.Combine(arguments.HttpCachePath, "SoundCloud"))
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

        List<IUploadedMedia> sourceTracks = [];

        Log.MajorAction($"Fetching from source");

        if (options.Source.StartsWith("sc:") || options.Source.StartsWith("soundcloud:"))
        {
            string soundcloudSource = options.Source[(options.Source.IndexOf(':') + 1)..];
            if (soundcloudSource == "likes")
            {
                sc ??= await CreateSoundCloudClient();
                LikesResponse likes = await sc.GetLikes(sc.UserId, cancellationToken: cancellationToken);
                sourceTracks.AddRange(likes.Collection.Select(v => v.Track));
            }
            else
            {
                Log.Error($"Invalid SoundCloud source \"{soundcloudSource}\"");
                return;
            }
        }
        else if (options.Source.StartsWith("f:") || options.Source.StartsWith("file:"))
        {
            string fileSource = options.Source[(options.Source.IndexOf(':') + 1)..];
            if (File.Exists(fileSource))
            {
                List<Uri> uris = [];
                foreach (string line in File.ReadAllLines(fileSource))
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
            }
            else
            {
                Log.Error($"File \"{fileSource}\" doesn't exists");
                return;
            }
        }
        else
        {
            Log.Error($"Invalid source \"{options.Source}\"");
            return;
        }

        Func<IUploadedMedia, IUploadedMedia, Task> resultWriter;
        Func<IUploadedMedia, Task<IUploadedMedia?>> matcher;

        Log.MajorAction($"Matching to destination");

        if (options.Destination.StartsWith("yt:") || options.Destination.StartsWith("youtube:"))
        {
            string youtubeDestination = options.Destination[(options.Destination.IndexOf(':') + 1)..];

            yt ??= await CreateYtExplodeClient();
            matcher = async (track) =>
            {
                MusicMeta scMeta = MetaGuesser.Guess(track);
                MetaSimilarity bestSimilarity = MetaSimilarity.None;
                YouTubeMedia? best = null;

                int max = 5;
                await foreach (VideoSearchResult video in yt.Search.GetVideosAsync($"{track.Artist} {track.Title}".Trim(), cancellationToken))
                {
                    if (--max < 0) break;

                    MusicMeta ytMeta = MetaGuesser.Guess(video);
                    MetaSimilarity similarity = MetaGuesser.Similarity(scMeta, ytMeta, equivalentsAccentsMap, StringComparison.InvariantCultureIgnoreCase, 3);

                    if (track.Duration.HasValue && video.Duration.HasValue)
                    {
                        double durationSecDiff = Math.Abs(video.Duration.Value.TotalSeconds - track.Duration.Value.TotalSeconds);
                        if (durationSecDiff <= 1)
                        {
                            similarity |= MetaSimilarity.DurationMatches;
                        }
                        else if (durationSecDiff <= 5)
                        {
                            similarity |= MetaSimilarity.DurationSomewhatMatches;
                        }
                    }
                    else
                    {
                        similarity |= MetaSimilarity.DurationMatches;
                    }

                    if (similarity > bestSimilarity)
                    {
                        bestSimilarity = similarity;
                        best = new YouTubeMedia(video);
                    }
                }

                if (best is not null && bestSimilarity >= MetaSimilarity.AcceptableMatch)
                {
                    return best;
                }
                else
                {
                    return null;
                }
            };

            if (youtubeDestination.StartsWith("f:") || youtubeDestination.StartsWith("file:"))
            {
                string fileDestination = youtubeDestination[(youtubeDestination.IndexOf(':') + 1)..];
                if (fileDestination.EndsWith(".csv"))
                {
                    File.WriteAllText(fileDestination, $"original;result{Environment.NewLine}");
                    resultWriter = (original, result) => File.AppendAllTextAsync(fileDestination, $"{original.Uri};{result.Uri}{Environment.NewLine}", cancellationToken);
                }
                else
                {
                    File.WriteAllText(fileDestination, string.Empty);
                    resultWriter = (original, result) => File.AppendAllTextAsync(fileDestination, $"{original.Uri} --> {result.Uri}{Environment.NewLine}", cancellationToken);
                }
            }
            else if (!youtubeDestination.Contains(':'))
            {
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

                yt2 ??= await CreateYtClient();
                resultWriter = async (original, result) =>
                {
                    if (result is not YouTubeMedia youTubeMedia) throw new UnreachableException();

                    PlaylistItemsResource.ListRequest listRequest = yt2.PlaylistItems.List("id,snippet");
                    listRequest.PlaylistId = youtubeDestination;
                    listRequest.VideoId = youTubeMedia.Id;
                    listRequest.MaxResults = 1;

                    Google.Apis.YouTube.v3.Data.PlaylistItemListResponse listResponse = await listRequest.ExecuteAsync(cancellationToken);

                    if (listResponse.Items.Count > 0)
                    {
                        Log.Info($"YouTube video {result.Uri} is already in playlist https://www.youtube.com/playlist?list={youtubeDestination}");
                        return;
                    }

                    PlaylistItemsResource.InsertRequest insertRequest = yt2.PlaylistItems.Insert(new Google.Apis.YouTube.v3.Data.PlaylistItem()
                    {
                        Snippet = new Google.Apis.YouTube.v3.Data.PlaylistItemSnippet()
                        {
                            PlaylistId = youtubeDestination,
                            Position = null,
                            ResourceId = new Google.Apis.YouTube.v3.Data.ResourceId()
                            {
                                Kind = "youtube#video",
                                VideoId = youTubeMedia.Id,
                            }
                        }
                    }, "snippet");

                    Google.Apis.YouTube.v3.Data.PlaylistItem insertResponse = await insertRequest.ExecuteAsync(cancellationToken);
                    Log.Debug($"YouTube video {insertResponse.Id} added to playlist {youtubeDestination}");
                };
            }
            else
            {
                Log.Error($"Invalid YouTube destination \"{youtubeDestination}\"");
                return;
            }
        }
        else
        {
            Log.Error($"Invalid destination \"{options.Destination}\"");
            return;
        }

        if (options.IssuesFile is not null) File.WriteAllText(options.IssuesFile, string.Empty);

        foreach (IUploadedMedia track in sourceTracks.Distinct(UploadedMediaComparer.Instance))
        {
            IUploadedMedia? best = await matcher(track);

            if (best is not null)
            {
                //Log.Info($"{track.Artist} - {track.Title} matched with {best.Artist} - {best.Title} {best.Uri}");
                await resultWriter(track, best);
            }
            else
            {
                Log.Warning($"{track.Artist} - {track.Title} not matched");
                if (options.IssuesFile is not null) File.AppendAllText(options.IssuesFile, $"{track.Uri}{Environment.NewLine}");
            }
        }

        Log.Section($"Done");
        Console.WriteLine();
    }
}
