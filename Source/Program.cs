using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Logger;

namespace YtPlaylist;

static class Program
{
    public const string UserAgent = "github.com/banszkyy";

#if DEBUG
    static string FilePath([CallerFilePath] string? v = null) => v!;
#endif

    static int Main(string[] args)
    {
#if DEBUG
        string debugFilePath = Path.Combine(Path.GetDirectoryName(FilePath())!, "..", "config.toml");
        if (File.Exists(debugFilePath))
        {
            args = ["--config", debugFilePath];
        }
#endif

        if (args.Length == 0 || args.Contains("-h") || args.Contains("--help"))
        {
            Console.WriteLine("YouTube Playlist Downloader");
            Console.WriteLine();
            Console.WriteLine("Usage: ytsync [ACTION] [OPTIONS] [ARGUMENTS]");
            Console.WriteLine();
            Console.WriteLine("Actions:");
            Console.WriteLine("  sync (default)                        Synchronizes local playlists with a provider");
            Console.WriteLine("  copy|cp SOURCE DESTINATION            Copies the music from one provider to another (aka sync playlists between services)");
            Console.WriteLine();
            Console.WriteLine("    SOURCE:");
            Console.WriteLine("      soundcloud:likes                  Will get music from your liked SoundCloud tracks");
            Console.WriteLine("      file:FILEPATH                     Will read the specified file containing a list of links. Supported: soundcloud.com, youtube.com.");
            Console.WriteLine();
            Console.WriteLine("    DESTINATION:");
            Console.WriteLine("      youtube:file:FILEPATH             Will put the matched YouTube video links into the specified file.");
            Console.WriteLine("      youtube:PLAYLIST                  Will put the matched YouTube videos into the specified playlist.");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine();
            Console.WriteLine("  -c|--config FILE                      Path of the configuration file");
            Console.WriteLine("  --dry                                 Dry run - Will not write anything");
            Console.WriteLine("  --http-cache DIRECTORY                Directory to use as HTTP cache");
            Console.WriteLine("  --cache-lifetime TIMESPAN             Lifetime of a cache entry");
            Console.WriteLine("  --ignore-meta-warnings                Ignores all metadata related warnings");
            Console.WriteLine("  --ignore-match-warnings               Ignores all match related warnings");
            Console.WriteLine("  --har FILE                            Path to save the network log as HAR");
            Console.WriteLine();
            Console.WriteLine("  --youtube-credentials FILE            Path to the YouTube credentials file");
            Console.WriteLine();
            Console.WriteLine("  --soundcloud-credentials FILE         Path to the SoundCloud credentials file");
            Console.WriteLine("  --soundcloud-cookies FILE             Path to the SoundCloud Netscape cookies file to use for auth (you can specify multiple)");
            Console.WriteLine("  --soundcloud-debug DIRECTORY          Output directory of debug info generated during SoundCloud syncing");
            Console.WriteLine();
            Console.WriteLine("  --spotify-credentials FILE            Path to the Spotify credentials file");
            Console.WriteLine("  --spotify-cookies FILE                Path to the Spotify Netscape cookies file to use for auth (you can specify multiple)");
            Console.WriteLine("  --spotify-debug DIRECTORY             Output directory of debug info generated during Spotify syncing");
            Console.WriteLine();
            Console.WriteLine("Options - Sync:");
            Console.WriteLine();
            Console.WriteLine("  -p|--playlist URL|ID                  Adds the playlist url or id to be synchronized (you can specify multiple)");
            Console.WriteLine("  -o|--output FILE                      Output directory of the local music library");
            Console.WriteLine("  --use-cache                           Forces to use the cache instead of using the latest YouTube playlist state");
            Console.WriteLine("  --reset-meta                          Resets all metadata before doing anything");
            Console.WriteLine("  --no-download                         Disables downloading of missing music files");
            Console.WriteLine("  --no-metadata                         Disables filling the IDv3 fields and also fetching the metadata from YouTube and Musicbrainz");
            Console.WriteLine("  --no-lyrics                           Disables downloading of lyrics");
            Console.WriteLine();
            Console.WriteLine("  --sync-ignore NAME                    Ignores the playlist from syncing it to other platforms");
            Console.WriteLine("  --save-intermediate-tags              Saves IDv3 tags right after they're updated instead of saving them all at the end");
            Console.WriteLine("  --ytdlp ARG                           Additional options for ytdlp");
            Console.WriteLine("  --fixfile FILE                        Path to the file to use as fixfile");
            Console.WriteLine();
            Console.WriteLine("  --regenerate-audicous-playlists       Regenerates the Audicous playlists");
            Console.WriteLine("  --export-m3u                          Exports playlists into M3U files");
            Console.WriteLine("  --export-pls                          Exports playlists into PLS files");
            Console.WriteLine();
            Console.WriteLine("  --check-redundancy                    Checks similar artist names");
            Console.WriteLine("  --check-duplicates                    Checks similar music by their metadata");
            Console.WriteLine("  --check-duplicated-fingerprints       Checks similar music by their audio fingerprint");
            Console.WriteLine();
            Console.WriteLine("  --analyze-bpm                         Calculates the beat per minute");
            Console.WriteLine("  --analyze-genre                       Calculates the genre");
            Console.WriteLine("  --analyze-genre-onnx-model FILE       Path to the .onnx model file");
            Console.WriteLine("  --analyze-genre-onnx-model-meta FILE  Path to the .json model metadata file");
            Console.WriteLine();
            Console.WriteLine("  --sync-soundcloud-playlists           Synchronizes the YouTube playlists to SoundCloud");
            Console.WriteLine("  --soundcloud-sync-ignore NAME         Ignores the playlist from syncing it to SoundCloud (you can specify multiple)");
            Console.WriteLine();
            Console.WriteLine("  --sync-spotify-playlists              Synchronizes the YouTube playlists to Spotify");
            Console.WriteLine("  --spotify-sync-ignore NAME            Ignores the playlist from syncing it to Spotify (you can specify multiple)");
            Console.WriteLine();
            Console.WriteLine("Options - Copy:");
            Console.WriteLine();
            Console.WriteLine("  --not-matched FILE                    File to write the unmatched tracks");
            Console.WriteLine();
            Console.WriteLine("Examples:");
            Console.WriteLine();
            Console.WriteLine("ytsync -p https://youtube.com/playlist?list=PLCXNT9D5QsgZZrogN4KV__ImVNQWTmRjs -o ./Music");
            Console.WriteLine("ytsync copy -c ./config.toml https://soundcloud.com/me/likes https://youtube.com/playlist?list=PLCXNT9D5QsgZZrogN4KV__ImVNQWTmRjs");

            return 0;
        }

        (AppArguments arguments, bool success) = AppArguments.Read(args);
        if (!success) return 2;

        CancellationTokenSource cancellationTokenSource = new();

        Console.CancelKeyPress += delegate (object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            cancellationTokenSource.Cancel();
        };

        Task<int> task = Task.Run(async () =>
        {
            switch (arguments)
            {
                case AppArgumentsCopy w:
                    {
                        var v = new Actions.Matcher(w);
                        await v.Copy(cancellationTokenSource.Token);
                    }
                    return 0;
                case AppArgumentsSync w:
                    {
                        var v = new Actions.Syncer(w);
                        await v.Sync(cancellationTokenSource.Token);
                    }
                    return 0;
                default:
                    Log.Error($"Invalid action");
                    return 2;
            }
        });

        try
        {
            task.Wait();
            return task.Result;
        }
        catch (AggregateException ex)
        {
            if (task.IsCanceled)
            {
                return 128 + 2;
            }

            foreach (Exception item in ex.Flatten().InnerExceptions)
            {
                Log.Error(item);
            }

            return 1;
        }
    }
}
