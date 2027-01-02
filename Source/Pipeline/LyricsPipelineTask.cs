using HttpCache;
using Logger;

namespace YtPlaylist;

sealed class LyricsPipelineTask : IPipelineTask<MusicFile>
{
    readonly LrcLib lrcLib;
    readonly AppArgumentsSync arguments;
    readonly List<Change<MusicFile>> changes;
    const bool fallbackIfBad = true;

    public LyricsPipelineTask(AppArgumentsSync arguments, HarLogger? har, List<Change<MusicFile>> changes)
    {
        lrcLib = new(string.IsNullOrEmpty(arguments.HttpCachePath) ? NullCache.Default : new FileRequestCache(Path.Combine(arguments.HttpCachePath, "LrcLib"))
        {
            Timeout = arguments.HttpCacheLifetime.Value,
        }, har);
        this.arguments = arguments;
        this.changes = changes;
    }

    public void Dispose()
    {
        lrcLib.Dispose();
    }

    public async Task Initialize(CancellationToken cancellationToken)
    {
    }

    public async Task Process(MusicFile musicFile, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;
        if (!File.Exists(musicFile.Path)) return;

        string lyricsPath = Path.ChangeExtension(musicFile.Path, ".lrc");
        if (File.Exists(lyricsPath)) return;

        musicFile.OpenTags();

        if (string.IsNullOrEmpty(musicFile.Meta.Title) || musicFile.Meta.Performers.IsDefaultOrEmpty)
        { return; }

        LrcLib.LyricsResponse? lyrics;
        try
        {
            lyrics = await lrcLib.FetchLyrics(musicFile.Meta.Performers[0], musicFile.Meta.Title, null, null, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            Log.Error($"Failed to add lyrics to {musicFile.Meta}: {ex.StatusCode} {ex.Message}");
            return;
        }
        if (lyrics is null) return;
        if (lyrics.SyncedLyrics is null && lyrics.PlainLyrics is null) return;

        TimeSpan lyricsDuration = TimeSpan.FromSeconds(lyrics.Duration);
        TimeSpan? videoDuration = musicFile.PlaylistVideo?.Duration;

        bool isBad = false;

        if (videoDuration.HasValue)
        {
            if (Math.Abs(lyricsDuration.TotalMilliseconds - videoDuration.Value.TotalMilliseconds) > 1000)
            {
                Log.Warning($"Lyrics issue with {musicFile.Meta}:");
                Log.WarningNoprefix($"Duration mismatches: video is {videoDuration.Value} lyrics is {lyricsDuration}");
                isBad = true;
            }
        }

        TagLib.Id3v2.SynchedText[]? synchedTexts = null;
        string? unsyncedText = null;
        string? synchedText = lyrics.SyncedLyrics;

        if (synchedText is not null)
        {
            synchedTexts = Lyrics.Parse(synchedText);
            if (synchedTexts is null) return;
        }

        if (lyrics.PlainLyrics is not null)
        {
            unsyncedText = lyrics.PlainLyrics;
        }
        else if (synchedTexts is not null)
        {
            unsyncedText = string.Join('\n', synchedTexts.Select(v => v.Text));
        }

        string lyricsDescription = "LRCLib";
        string lyricsLanguage = "eng";

        TagLib.Id3v2.Tag tag = (TagLib.Id3v2.Tag)musicFile.TagsFile.GetTag(TagLib.TagTypes.Id3v2, true);

        if (isBad && fallbackIfBad)
        {
            TagLib.Id3v2.SynchronisedLyricsFrame? frame = TagLib.Id3v2.SynchronisedLyricsFrame.Get(tag, lyricsDescription, lyricsLanguage, TagLib.Id3v2.SynchedTextType.Lyrics, false);
            if (frame is not null) tag.RemoveFrame(frame);
            synchedTexts = null;
            synchedText = null;
        }

        if (synchedTexts is not null)
        {
            TagLib.Id3v2.SynchronisedLyricsFrame synchronisedLyricsFrame = new(lyricsDescription, lyricsLanguage, TagLib.Id3v2.SynchedTextType.Lyrics)
            {
                Text = synchedTexts,
                Format = TagLib.Id3v2.TimestampFormat.AbsoluteMilliseconds,
            };
            tag.ReplaceFrame(TagLib.Id3v2.SynchronisedLyricsFrame.Get(tag, synchronisedLyricsFrame.Description, synchronisedLyricsFrame.Language, synchronisedLyricsFrame.Type, true), synchronisedLyricsFrame);
        }

        if (unsyncedText is not null)
        {
            TagLib.Id3v2.UnsynchronisedLyricsFrame unsynchronisedLyricsFrame = new(lyricsDescription, lyricsLanguage)
            {
                Text = unsyncedText,
            };
            tag.ReplaceFrame(TagLib.Id3v2.UnsynchronisedLyricsFrame.Get(tag, unsynchronisedLyricsFrame.Description, unsynchronisedLyricsFrame.Language, true), unsynchronisedLyricsFrame);
        }

        if (!arguments.DryRun)
        {
            File.WriteAllText(lyricsPath, synchedText ?? unsyncedText);
            musicFile.TagsFile.Save();
        }
        Log.None($"Lyrics added ({lyrics.ArtistName} - {lyrics.TrackName} [{lyrics.AlbumName}] {lyricsDuration})");

        changes.Add(new(musicFile, ChangeType.Modify));
    }
}
