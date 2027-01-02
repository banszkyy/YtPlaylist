using Hqub.MusicBrainz;
using HttpCache;
using Logger;

namespace YtPlaylist;

sealed class MusicbrainzMetaPipelineTask : IPipelineTask<MusicFile>
{
    readonly MusicBrainzClient musicBrainz;
    readonly AppArgumentsSync arguments;
    readonly HarLogger? har;
    readonly List<Change<MusicFile>> changes;

    public MusicbrainzMetaPipelineTask(AppArgumentsSync arguments, HarLogger? har, List<Change<MusicFile>> changes)
    {
        HttpClient httpClient = HttpClientFactory.Create("MusicBrainz", logger: har, cooldownMs: 2000);
        httpClient.DefaultRequestHeaders.Add("User-Agent", Program.UserAgent);
        httpClient.BaseAddress = new Uri("https://musicbrainz.org/ws/2/");

        musicBrainz = new(httpClient)
        {
            Cache = string.IsNullOrEmpty(arguments.HttpCachePath) ? NullCache.Default : new FileRequestCache(Path.Combine(arguments.HttpCachePath, "MusicBrainz"))
            {
                Timeout = arguments.HttpCacheLifetime.Value,
            },
        };
        this.arguments = arguments;
        this.har = har;
        this.changes = changes;
    }

    public void Dispose()
    {
        musicBrainz.Dispose();
    }

    public async Task Initialize(CancellationToken cancellationToken)
    {
    }

    public async Task Process(MusicFile musicFile, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;
        if (!File.Exists(musicFile.Path)) return;

        musicFile.OpenTags();

        if (!string.IsNullOrEmpty(musicFile.TagsFile.Tag.MusicBrainzReleaseId))
        { return; }

        List<string>? issues = arguments.IgnoreMetaWarnings ? null : [];

        await MusicBrainz.FetchMetadata(musicFile, musicBrainz, issues, har, cancellationToken);

        if (issues is not null && issues.Count > 0)
        {
            Log.Warning($"MusicBrainz issues for {musicFile.Meta}:");
            foreach (string issue in issues)
            {
                Log.WarningNoprefix(issue);
            }
        }

        if (arguments.SaveIntermediateTags && musicFile.SaveTags(arguments.DryRun))
        {
            changes.Add(new(musicFile, ChangeType.Modify));
        }
    }
}
