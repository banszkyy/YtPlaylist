using Logger;
using YoutubeExplode;

namespace YtPlaylist;

sealed class YoutubeMetaPipelineTask : IPipelineTask<MusicFile>
{
    readonly AppArguments arguments;
    readonly HarLogger? har;
    readonly List<Change<MusicFile>> changes;
    readonly YoutubeClient youtube;
    readonly YouTubeCache? youtubeCache;

    public YoutubeMetaPipelineTask(AppArguments arguments, HarLogger? har, List<Change<MusicFile>> changes, YouTubeCache? youtubeCache)
    {
        this.arguments = arguments;
        this.har = har;
        this.changes = changes;
        this.youtube = new YoutubeClient(HttpClientFactory.Create("YouTube", har));
        this.youtubeCache = youtubeCache;
    }

    public void Dispose()
    {
        youtube.Dispose();
    }

    public async Task Initialize(CancellationToken cancellationToken)
    {
    }

    public async Task Process(MusicFile musicFile, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;
        if (!File.Exists(musicFile.Path)) return;

        musicFile.OpenTags();

        List<MetaGuesser.Warning>? issues = arguments.IgnoreMetaWarnings ? null : [];

        await YouTube.FetchMetadata(musicFile, youtube, youtubeCache, har, issues, cancellationToken);

        if (issues is not null && issues.Count > 0)
        {
            Log.Warning($"YouTube issues for {musicFile.Meta}:");
            foreach (MetaGuesser.Warning issue in issues)
            {
                Log.WarningNoprefix(issue.Message);
            }
        }

        if (arguments.SaveIntermediateTags && musicFile.SaveTags(arguments.DryRun))
        {
            changes.Add(new(musicFile, ChangeType.Modify));
        }
    }
}
