using RealtimeBpmAnalyzer;
using Logger;
using System.Diagnostics;

namespace YtPlaylist;

sealed class BPMAnalyzerPipelineTask : IPipelineTask<MusicFile>
{
    const int SampleRate = 16000;

    readonly AppArgumentsSync arguments;

    public BPMAnalyzerPipelineTask(AppArgumentsSync arguments)
    {
        this.arguments = arguments;
    }

    public void Dispose()
    {

    }

    public async Task Initialize(CancellationToken cancellationToken)
    {
    }

    public async Task Process(MusicFile musicFile, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return;
        if (!File.Exists(musicFile.Path)) return;
        if (musicFile.Playlist.Title == "BGM Long") return;

        Log.Debug($"Analyzing tempo of [{musicFile.Playlist.Title}] {musicFile.Meta}");
        float[] samples;
        try
        {
            samples = FFMPEG.FFMPEG.Decode(musicFile.Path, SampleRate);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return;
        }
        if (cancellationToken.IsCancellationRequested) return;

        var sw = Stopwatch.StartNew();
        Reading? result = BpmAnalyzer.AnalyzeChannelData(samples, SampleRate);
        Log.Debug($"BPM analyzed in {sw.ElapsedMilliseconds}ms");
        if (cancellationToken.IsCancellationRequested) return;

        if (result is null)
        {
            Log.Warning($"[{musicFile.Playlist.Title}] {musicFile.Meta} --- no tempo was found");
        }
        else
        {
            Log.Info($"[{musicFile.Playlist.Title}] {musicFile.Meta} --- {result}");
            if (result.Confidence.HasValue && result.Confidence.Value > 0.9)
            {
                musicFile.OpenTags();
                musicFile.TagsFile.Tag.BeatsPerMinute = musicFile.TagsDiff.Modify("BeatsPerMinute", musicFile.TagsFile.Tag.BeatsPerMinute, (uint)result.Bpm);
            }
        }
    }
}
