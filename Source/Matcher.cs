using System.Collections.Immutable;
using HttpCache;
using Logger;
using YoutubeExplode;
using YoutubeExplode.Search;
using YtPlaylist.SoundCloud;

namespace YtPlaylist;

static class Matcher
{
    public static async Task Soundcloud2Youtube(AppActionMatch options, AppArguments arguments, HarLogger? har, ImmutableArray<NetscapeCookieFile.Cookie> soundcloudCookies, CancellationToken cancellationToken = default)
    {
        if (arguments.SoundCloudCredentials is null)
        {
            Log.Warning($"SoundCloud credentials isn't specified");
            return;
        }

        string? outputMatchedFilepath = options.DestinationFile ?? (options.SourceFile is null ? null : Path.Combine(Path.GetDirectoryName(options.SourceFile)!, Path.GetFileNameWithoutExtension(options.SourceFile) + "-matched.csv"));
        string? outputNotMatchedFilepath = options.IssuesFile ?? (options.SourceFile is null ? null : Path.Combine(Path.GetDirectoryName(options.SourceFile)!, Path.GetFileNameWithoutExtension(options.SourceFile) + "-notmatched.txt"));
        ImmutableDictionary<int, string?> equivalentsAccentsMap = Confusables.CombineMaps(Confusables.Equivalents, Confusables.Accents);

        List<Uri> uris = [];
        if (options.SourceFile is not null)
        {
            foreach (string line in File.ReadAllLines(options.SourceFile))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (!Uri.TryCreate(line, UriKind.Absolute, out Uri? uri))
                {
                    Log.Warning($"Invalid url \"{line}\"");
                    continue;
                }
                if (!uri.Host.EndsWith("soundcloud.com")) continue;
                uris.Add(uri);
            }
        }

        using SoundCloudClient sc = new(arguments.SoundCloudCredentials, soundcloudCookies, string.IsNullOrEmpty(arguments.HttpCachePath) ? NullCache.Default : new FileRequestCache(Path.Combine(arguments.HttpCachePath, "SoundCloud"))
        {
            Timeout = arguments.HttpCacheLifetime.Value,
        }, har);
        using YoutubeClient yt = new(HttpClientFactory.Create("YouTube", har));

        Log.MinorAction($"Initializing SoundCloud client");
        await sc.Initialize(cancellationToken);

        if (outputMatchedFilepath is not null) File.WriteAllText(outputMatchedFilepath, $"soundcloud; youtube{Environment.NewLine}");
        if (outputNotMatchedFilepath is not null) File.WriteAllText(outputNotMatchedFilepath, string.Empty);

        List<Track> sourceTracks = [];

        foreach (Uri uri in uris.Distinct())
        {
            Track? track = await sc.GetTrackFromPermalink(uri.LocalPath, cancellationToken);
            if (track is null) continue;
            sourceTracks.Add(track);
        }

        if (options.SourcePlaylist is not null)
        {
            if (options.SourcePlaylist.StartsWith("likes:"))
            {
                if (!long.TryParse(options.SourcePlaylist[(options.SourcePlaylist.IndexOf(':') + 1)..], out long userId))
                {
                    var likes = await sc.GetLikes(userId, cancellationToken: cancellationToken);
                    sourceTracks.AddRange(likes.Collection.Select(v => v.Track));
                }
            }
            else
            {
                Log.Error($"Invalid source \"{options.SourcePlaylist}\"");
            }
        }

        List<Uri> matched = [];

        foreach (Track track in sourceTracks.DistinctBy(v => v.Id))
        {
            MusicMeta scMeta = MetaGuesser.Guess(track);
            string query = $"{track.PublisherMetadata?.Artist} {track.Title}".Trim();
            IAsyncEnumerable<VideoSearchResult> res = yt.Search.GetVideosAsync(query, cancellationToken);
            MetaSimilarity bestSimilarity = MetaSimilarity.None;
            VideoSearchResult? best = null;

            int max = 5;
            await foreach (VideoSearchResult video in res)
            {
                if (--max < 0) break;

                MusicMeta ytMeta = MetaGuesser.Guess(video);
                MetaSimilarity similarity = MetaGuesser.Similarity(scMeta, ytMeta, equivalentsAccentsMap, StringComparison.InvariantCultureIgnoreCase, 3);
                if (similarity > bestSimilarity)
                {
                    bestSimilarity = similarity;
                    best = video;
                }
            }

            if (best is not null && bestSimilarity >= MetaSimilarity.AcceptableMatch)
            {
                Log.Info($"{scMeta} matched with {best.Author} - {best.Title}");
                if (outputMatchedFilepath is not null) File.AppendAllText(outputMatchedFilepath, $"{track.Uri}; {best.Url}{Environment.NewLine}");
            }
            else
            {
                Log.Warning($"{scMeta} not matched");
                if (outputNotMatchedFilepath is not null) File.AppendAllText(outputNotMatchedFilepath, $"{track.Uri}{Environment.NewLine}");
            }
        }
    }
}