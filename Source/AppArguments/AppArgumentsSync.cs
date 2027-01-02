using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using CsToml;
using CsToml.Values;
using Logger;

namespace YtPlaylist;

sealed partial class AppArgumentsSync : AppArguments
{
    public ImmutableArray<string> PlaylistIds { get; private set; } = [];
    public bool UseCache { get; private set; }
    public bool Download { get; private set; } = true;
    public bool Metadata { get; private set; } = true;
    public bool Lyrics { get; private set; } = true;
    [NotNull] public string? OutputPath { get; private set; }
    public bool AnalyzeBPM { get; private set; }
    public bool AnalyzeGenre { get; private set; }
    public string? AnalyzeGenreOnnxModelFilepath { get; private set; }
    public string? AnalyzeGenreOnnxModelMetaFilepath { get; private set; }
    public bool RecreateMetadata { get; private set; }
    public bool CheckRedundancy { get; private set; }
    public bool CheckDuplicates { get; private set; }
    public bool CheckDuplicatedFingerprints { get; private set; }
    public bool RegenerateAudicousPlaylists { get; private set; }
    public bool ExportM3U { get; private set; }
    public bool ExportPLS { get; private set; }
    public bool SyncSoundCloudPlaylists { get; private set; }
    public bool SyncSpotifyPlaylists { get; private set; }
    public string? FixFile { get; private set; }
    public bool SaveIntermediateTags { get; private set; }
    public ImmutableArray<string> SoundCloudIgnore { get; private set; } = [];
    public ImmutableArray<string> SpotifyIgnore { get; private set; } = [];
    public ImmutableArray<string> YtDlpAdditionalArguments { get; private set; } = [];

    [GeneratedRegex(@"^[a-zA-Z0-9-_]+$")]
    static partial Regex playlistIdRegex { get; }

    [GeneratedRegex(@"youtube\.com.*list=([a-zA-Z0-9-_]+)")]
    static partial Regex playlistRegex { get; }

    protected override void ReadOptions(string[] opts, ref int i, ref bool success)
    {
        string? w;
        string v = opts[i++];

        switch (v)
        {
            case "-p" or "--playlist":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a playlist id after option {v}");
                    success = false;
                    break;
                }

                Match match = playlistRegex.Match(w);
                if (match.Success)
                {
                    w = match.Groups[1].Value;
                }
                else if (!playlistIdRegex.IsMatch(w))
                {
                    Log.Warning($"Playlist \"{w}\" might be invalid");
                }

                PlaylistIds = PlaylistIds.Add(w);
                break;
            case "-o" or "--output":
                if (OutputPath is not null)
                {
                    Log.Error($"Output directory already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected an output directory after option {v}");
                    success = false;
                    break;
                }

                OutputPath = w;
                break;
            case "--use-cache":
                if (UseCache) Log.Warning($"Option \"{v}\" already passed");
                UseCache = true;
                break;
            case "--reset-meta":
                if (RecreateMetadata) Log.Warning($"Option \"{v}\" already passed");
                RecreateMetadata = true;
                break;
            case "--no-download":
                if (!Download) Log.Warning($"Option \"{v}\" already passed");
                Download = false;
                break;
            case "--no-metadata":
                if (!Metadata) Log.Warning($"Option \"{v}\" already passed");
                Metadata = false;
                break;
            case "--no-lyrics":
                if (!Lyrics) Log.Warning($"Option \"{v}\" already passed");
                Lyrics = false;
                break;
            case "--check-redundancy":
                if (CheckRedundancy) Log.Warning($"Option \"{v}\" already passed");
                CheckRedundancy = true;
                break;
            case "--analyze-bpm":
                if (AnalyzeBPM) Log.Warning($"Option \"{v}\" already passed");
                AnalyzeBPM = true;
                break;
            case "--analyze-genre":
                if (AnalyzeGenre) Log.Warning($"Option \"{v}\" already passed");
                AnalyzeGenre = true;
                break;
            case "--analyze-genre-onnx-model":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a value after option {v}");
                    success = false;
                    break;
                }

                AnalyzeGenreOnnxModelFilepath = w;
                if (!File.Exists(AnalyzeGenreOnnxModelFilepath))
                {
                    Log.Warning($"File \"{AnalyzeGenreOnnxModelFilepath}\" doesn't exists");
                    AnalyzeGenreOnnxModelFilepath = null;
                }
                break;
            case "--analyze-genre-onnx-model-meta":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a value after option {v}");
                    success = false;
                    break;
                }

                AnalyzeGenreOnnxModelMetaFilepath = w;
                if (!File.Exists(AnalyzeGenreOnnxModelMetaFilepath))
                {
                    Log.Warning($"File \"{AnalyzeGenreOnnxModelMetaFilepath}\" doesn't exists");
                    AnalyzeGenreOnnxModelMetaFilepath = null;
                }
                break;
            case "--check-duplicates":
                if (CheckDuplicates) Log.Warning($"Option \"{v}\" already passed");
                CheckDuplicates = true;
                break;
            case "--check-duplicated-fingerprints":
                if (CheckDuplicatedFingerprints) Log.Warning($"Option \"{v}\" already passed");
                CheckDuplicatedFingerprints = true;
                break;
            case "--regenerate-audicous-playlists":
                if (RegenerateAudicousPlaylists) Log.Warning($"Option \"{v}\" already passed");
                RegenerateAudicousPlaylists = true;
                break;
            case "--sync-soundcloud-playlists":
                if (SyncSoundCloudPlaylists) Log.Warning($"Option \"{v}\" already passed");
                SyncSoundCloudPlaylists = true;
                break;
            case "--sync-spotify-playlists":
                if (SyncSpotifyPlaylists) Log.Warning($"Option \"{v}\" already passed");
                SyncSpotifyPlaylists = true;
                break;
            case "--soundcloud-sync-ignore":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a value after option {v}");
                    success = false;
                    break;
                }

                SoundCloudIgnore = SoundCloudIgnore.Add(w);
                break;
            case "--spotify-sync-ignore":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a value after option {v}");
                    success = false;
                    break;
                }

                SoundCloudIgnore = SoundCloudIgnore.Add(w);
                break;
            case "--sync-ignore":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a value after option {v}");
                    success = false;
                    break;
                }

                SoundCloudIgnore = SoundCloudIgnore.Add(w);
                SpotifyIgnore = SpotifyIgnore.Add(w);
                break;
            case "--save-intermediate-tags":
                if (SaveIntermediateTags) Log.Warning($"Option \"{v}\" already passed");
                SaveIntermediateTags = true;
                break;
            case "--ytdlp":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a value after option {v}");
                    success = false;
                    break;
                }

                YtDlpAdditionalArguments = YtDlpAdditionalArguments.Add(w);
                break;
            case "--fixfile":
                if (FixFile is not null)
                {
                    Log.Error($"Fixfile already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a value after option {v}");
                    success = false;
                    break;
                }

                FixFile = w;
                break;
            case "--export-m3u":
                if (ExportM3U) Log.Warning($"Option \"{v}\" already passed");
                ExportM3U = true;
                break;
            case "--export-pls":
                if (ExportPLS) Log.Warning($"Option \"{v}\" already passed");
                ExportPLS = true;
                break;
            default:
                i--;
                base.ReadOptions(opts, ref i, ref success);
                break;
        }
    }

    protected override void Validate(ref bool success)
    {
        base.Validate(ref success);

        if (PlaylistIds.Length == 0)
        {
            Log.Error($"No playlist passed");
            success = false;
        }

        if (string.IsNullOrEmpty(OutputPath))
        {
            Log.Error($"Output directory not specified");
            success = false;
        }

        if (!Directory.Exists(OutputPath))
        {
            Log.Error($"Output directory \"{OutputPath}\" doesn't exists");
            success = false;
        }
    }

    protected override void ReadConfig(TomlDocument doc, ref bool success)
    {
        base.ReadConfig(doc, ref success);

        var v = this;

        if (doc.RootNode["playlists"].TryGetArray(out ReadOnlyCollection<TomlValue>? playlist))
        {
            foreach (TomlValue item in playlist)
            {
                if (!item.TryGetString(out string w))
                {
                    Log.Error($"Invalid playlist item {item}");
                    success = false;
                    continue;
                }

                Match match = playlistRegex.Match(w);
                if (match.Success)
                {
                    w = match.Groups[1].Value;
                }
                else if (!playlistIdRegex.IsMatch(w))
                {
                    Log.Warning($"Playlist \"{w}\" might be invalid");
                }

                v.PlaylistIds = v.PlaylistIds.Add(w);
            }
        }

        if (doc.RootNode["output"].TryGetString(out string output))
        {
            v.OutputPath = output;
        }

        if (doc.RootNode["check-duplicates"].TryGetBool(out bool checkDuplicates))
        {
            v.CheckDuplicates = checkDuplicates;
        }

        if (doc.RootNode["check-duplicated-fingerprints"].TryGetBool(out bool checkDuplicatedFingerprints))
        {
            v.CheckDuplicatedFingerprints = checkDuplicatedFingerprints;
        }

        if (doc.RootNode["lyrics"].TryGetBool(out bool lyrics))
        {
            v.Lyrics = lyrics;
        }

        if (doc.RootNode["download"].TryGetBool(out bool download))
        {
            v.Download = download;
        }

        if (doc.RootNode["metadata"].TryGetBool(out bool metadata))
        {
            v.Metadata = metadata;
        }

        if (doc.RootNode["reset-meta"].TryGetBool(out bool resetMetadata))
        {
            v.RecreateMetadata = resetMetadata;
        }

        if (doc.RootNode["check-redundancy"].TryGetBool(out bool checkRedundancy))
        {
            v.CheckRedundancy = checkRedundancy;
        }

        if (doc.RootNode["analyze-bpm"].TryGetBool(out bool analyzeBpm))
        {
            v.AnalyzeBPM = analyzeBpm;
        }

        if (doc.RootNode["analyze-genre"].TryGetBool(out bool analyzeGenre))
        {
            v.AnalyzeGenre = analyzeGenre;
        }

        if (doc.RootNode["analyze-genre-onnx-model"].TryGetString(out string? analyzeGenreOnnxModelFilepath))
        {
            if (File.Exists(analyzeGenreOnnxModelFilepath))
            {
                v.AnalyzeGenreOnnxModelFilepath = analyzeGenreOnnxModelFilepath;
            }
            else
            {
                Log.Warning($"File \"{analyzeGenreOnnxModelFilepath}\" doesn't exists");
                v.AnalyzeGenreOnnxModelFilepath = null;
            }
        }

        if (doc.RootNode["analyze-genre-onnx-model-meta"].TryGetString(out string? analyzeGenreOnnxModelMetaFilepath))
        {
            if (File.Exists(analyzeGenreOnnxModelMetaFilepath))
            {
                v.AnalyzeGenreOnnxModelMetaFilepath = analyzeGenreOnnxModelMetaFilepath;
            }
            else
            {
                Log.Warning($"File \"{analyzeGenreOnnxModelMetaFilepath}\" doesn't exists");
                v.AnalyzeGenreOnnxModelMetaFilepath = null;
            }
        }

        if (doc.RootNode["save-intermediate-tags"].TryGetBool(out bool saveIntermediateTags))
        {
            v.SaveIntermediateTags = saveIntermediateTags;
        }

        if (doc.RootNode["fixfile"].TryGetString(out string? fixfile))
        {
            if (File.Exists(fixfile))
            {
                v.FixFile = fixfile;
            }
            else
            {
                Log.Warning($"File \"{fixfile}\" doesn't exists");
                v.FixFile = null;
            }
        }

        if (doc.RootNode["sync-ignore"].TryGetArray(out ReadOnlyCollection<TomlValue>? syncIgnore))
        {
            foreach (TomlValue item in syncIgnore)
            {
                if (!item.TryGetString(out string w))
                {
                    Log.Error($"Invalid sync ignore item {item}");
                    success = false;
                    continue;
                }

                v.SpotifyIgnore = v.SpotifyIgnore.Add(w);
                v.SoundCloudIgnore = v.SoundCloudIgnore.Add(w);
            }
        }

        if (doc.RootNode["cache"].HasValue)
        {
            if (doc.RootNode["cache"]["force"].TryGetBool(out bool force))
            {
                v.UseCache = force;
            }
        }

        if (doc.RootNode["soundcloud"].HasValue)
        {
            if (doc.RootNode["soundcloud"]["sync"].TryGetBool(out bool sync))
            {
                v.SyncSoundCloudPlaylists = sync;
            }
        }

        if (doc.RootNode["spotify"].HasValue)
        {
            if (doc.RootNode["spotify"]["sync"].TryGetBool(out bool sync))
            {
                v.SyncSpotifyPlaylists = sync;
            }
        }

        if (doc.RootNode["audacious"].HasValue)
        {
            if (doc.RootNode["audacious"]["regenerate-playlists"].TryGetBool(out bool regeneratePlaylists))
            {
                v.RegenerateAudicousPlaylists = regeneratePlaylists;
            }
        }

        if (doc.RootNode["export"].HasValue)
        {
            if (doc.RootNode["export"]["m3u"].TryGetBool(out bool m3u))
            {
                v.ExportM3U = m3u;
            }

            if (doc.RootNode["export"]["pls"].TryGetBool(out bool pls))
            {
                v.ExportPLS = pls;
            }
        }

        if (doc.RootNode["ytdlp"].HasValue)
        {
            if (doc.RootNode["ytdlp"]["args"].TryGetArray(out ReadOnlyCollection<TomlValue>? args))
            {
                foreach (TomlValue item in args)
                {
                    if (!item.TryGetString(out string w))
                    {
                        Log.Error($"Invalid ytdlp args item {item}");
                        success = false;
                        continue;
                    }

                    v.YtDlpAdditionalArguments = v.YtDlpAdditionalArguments.Add(w);
                }
            }
        }
    }
}
