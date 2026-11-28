using System.Collections.Immutable;
using HttpCache;
using Logger;
using YoutubeExplode;
using YoutubeExplode.Search;
using YtPlaylist.SoundCloud;

namespace YtPlaylist;

static class Matcher
{
    public static async Task Soundcloud2Youtube(string inputFile, AppArguments Arguments, HarLogger? har, ImmutableArray<NetscapeCookieFile.Cookie> soundcloudCookies, CancellationToken cancellationToken = default)
    {
        if (Arguments.SoundCloudCredentials is null)
        {
            Log.Warning($"SoundCloud credentials isn't specified");
            return;
        }

        string outputMatched = Path.Combine(Path.GetDirectoryName(inputFile)!, Path.GetFileNameWithoutExtension(inputFile) + "-matched.csv");
        string outputNotMatched = Path.Combine(Path.GetDirectoryName(inputFile)!, Path.GetFileNameWithoutExtension(inputFile) + "-notmatched.txt");
        ImmutableDictionary<int, string?> equivalentsAccentsMap = Confusables.CombineMaps(Confusables.Equivalents, Confusables.Accents);

        List<Uri> uris = [];
        foreach (string line in File.ReadAllLines("/home/bb/Projects/YtPlaylist/meow.txt"))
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
        using SoundCloudClient sc = new(Arguments.SoundCloudCredentials, soundcloudCookies, string.IsNullOrEmpty(Arguments.HttpCachePath) ? NullCache.Default : new FileRequestCache(Path.Combine(Arguments.HttpCachePath, "SoundCloud"))
        {
            Timeout = Arguments.HttpCacheLifetime.Value,
        }, har);
        using YoutubeClient yt = new(HttpClientFactory.Create("YouTube", har));

        Log.MinorAction($"Initializing SoundCloud client");
        await sc.Initialize(cancellationToken);

        File.WriteAllText(outputMatched, $"soundcloud; youtube{Environment.NewLine}");
        File.WriteAllText(outputNotMatched, string.Empty);

        List<Uri> matched = [];

        foreach (Uri uri in uris.Distinct())
        {
            Track? track = await sc.GetTrackFromPermalink(uri.LocalPath, cancellationToken);
            if (track is null) continue;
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
                File.AppendAllText(outputMatched, $"{uri}; {best.Url}{Environment.NewLine}");
            }
            else
            {
                Log.Warning($"{scMeta} not matched");
                File.AppendAllText(outputNotMatched, $"{uri}{Environment.NewLine}");
            }
        }
    }
}