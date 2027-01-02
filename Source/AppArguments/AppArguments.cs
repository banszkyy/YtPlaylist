using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using CsToml;
using Logger;

namespace YtPlaylist;

abstract class AppArguments
{
    [NotNull] public string? HttpCachePath { get; private set; }
    [NotNull] public TimeSpan? HttpCacheLifetime { get; private set; }
    public string? YouTubeCredentialsPath { get; private set; }
    public SoundCloud.SoundCloudCredentials? SoundCloudCredentials { get; private set; }
    public Spotify.SpotifyCredentials? SpotifyCredentials { get; private set; }
    public string? SoundCloudDebugPath { get; private set; }
    public ImmutableArray<NetscapeCookieFile.Cookie> SoundCloudCookies { get; private set; }
    public string? SpotifyDebugPath { get; private set; }
    public ImmutableArray<NetscapeCookieFile.Cookie> SpotifyCookies { get; private set; }
    public bool DryRun { get; private set; }
    public bool IgnoreMetaWarnings { get; private set; }
    public bool IgnoreSoundCloudMatchWarnings { get; private set; }
    public bool IgnoreSpotifyMatchWarnings { get; private set; }
    public string? Har { get; private set; }

    public static (AppArguments Arguments, bool Success) Read(string[] args)
    {
        AppArguments v;
        bool success = true;

        int i = 0;

        switch (args.FirstOrDefault())
        {
            case "copy":
            case "cp":
                i++;
                v = new AppArgumentsCopy();
                break;
            case "sync":
                i++;
                v = new AppArgumentsSync();
                break;
            default:
                v = new AppArgumentsSync();
                break;
        }

        while (i < args.Length)
        {
            if (!args[i].StartsWith('-'))
            {
                break;
            }

            int j = i;
            v.ReadOptions(args, ref i, ref success);
            if (i == j) break;
        }

        while (i < args.Length)
        {
            int j = i;
            v.ReadArguments(args, ref i, ref success);
            if (i == j) break;
        }

        for (; i < args.Length; i++)
        {
            Log.Error($"Unexpected argument \"{args[i]}\"");
            success = false;
        }

        if (success) v.Validate(ref success);

        if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux))
        {
            v.HttpCachePath ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "ytsync");
        }
        else if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
        {
            v.HttpCachePath ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.InternetCache), "ytsync");
        }
        else
        {
            v.HttpCachePath ??= Path.Combine(Environment.CurrentDirectory, "ytsync-cache");
        }
        if (string.IsNullOrWhiteSpace(v.HttpCachePath)) v.HttpCachePath = null;
        v.HttpCacheLifetime ??= TimeSpan.MaxValue;

        return (v, success);
    }

    protected virtual void ReadOptions(string[] opts, ref int i, ref bool success)
    {
        string? w;
        string v = opts[i++];

        switch (v)
        {
            case "--dry":
                if (DryRun) Log.Warning($"Argument \"{v}\" already passed");
                DryRun = true;
                break;
            case "--ignore-meta-warnings":
                if (IgnoreMetaWarnings) Log.Warning($"Argument \"{v}\" already passed");
                IgnoreMetaWarnings = true;
                break;
            case "--http-cache":
                if (HttpCachePath is not null)
                {
                    Log.Error($"HTTP cache path already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                HttpCachePath = w;
                break;
            case "--youtube-credentials":
                if (YouTubeCredentialsPath is not null)
                {
                    Log.Error($"YouTube credentials path already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                YouTubeCredentialsPath = w;
                break;
            case "--soundcloud-credentials":
                {
                    if (SoundCloudCredentials is not null)
                    {
                        Log.Error($"SoundCloud credentials path already defined");
                        success = false;
                        break;
                    }

                    if (!TryRead(opts, ref i, out w))
                    {
                        Log.Error($"Expected a path name after the argument {v}");
                        success = false;
                        break;
                    }

                    if (!File.Exists(w))
                    {
                        Log.Error($"File \"{w}\" doesn't exists");
                        success = false;
                        break;
                    }

                    SoundCloudCredentials = JsonSerializer.Deserialize<SoundCloud.SoundCloudCredentials>(File.ReadAllText(w)) ?? throw new JsonException();
                    break;
                }
            case "--spotify-credentials":
                {
                    if (SpotifyCredentials is not null)
                    {
                        Log.Error($"Spotify credentials path already defined");
                        success = false;
                        break;
                    }

                    if (!TryRead(opts, ref i, out w))
                    {
                        Log.Error($"Expected a path name after the argument {v}");
                        success = false;
                        break;
                    }


                    if (!File.Exists(w))
                    {
                        Log.Error($"File \"{w}\" doesn't exists");
                        success = false;
                        break;
                    }

                    SpotifyCredentials = JsonSerializer.Deserialize<Spotify.SpotifyCredentials>(File.ReadAllText(w)) ?? throw new JsonException();
                    break;
                }
            case "--soundcloud-debug":
                if (SoundCloudDebugPath is not null)
                {
                    Log.Error($"SoundCloud debug path already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                SoundCloudDebugPath = w;
                break;
            case "--spotify-debug":
                if (SpotifyDebugPath is not null)
                {
                    Log.Error($"Spotify debug path already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                SpotifyDebugPath = w;
                break;
            case "--soundcloud-cookies":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                if (!File.Exists(w))
                {
                    Log.Error($"File \"{w}\" doesn't exists");
                    success = false;
                    break;
                }

                if (SoundCloudCookies.IsDefault) SoundCloudCookies = [];
                SoundCloudCookies = SoundCloudCookies.AddRange(NetscapeCookieFile.Parse(File.ReadAllText(w)));
                break;
            case "--spotify-cookies":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                if (!File.Exists(w))
                {
                    Log.Error($"File \"{w}\" doesn't exists");
                    success = false;
                    break;
                }

                if (SpotifyCookies.IsDefault) SpotifyCookies = [];
                SpotifyCookies = SpotifyCookies.AddRange(NetscapeCookieFile.Parse(File.ReadAllText(w)));
                break;
            case "--cache-lifetime":
                if (HttpCacheLifetime.HasValue)
                {
                    Log.Error($"HTTP cache lifetime already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                if (!ParseTimeSpan(w, out TimeSpan cacheLifetime))
                {
                    success = false;
                    break;
                }
                HttpCacheLifetime = cacheLifetime;
                break;
            case "--ignore-match-warnings":
                IgnoreSoundCloudMatchWarnings = true;
                IgnoreSpotifyMatchWarnings = true;
                break;
            case "--ignore-soundcloud-match-warnings":
                if (IgnoreSoundCloudMatchWarnings) Log.Warning($"Argument \"{v}\" already passed");
                IgnoreSoundCloudMatchWarnings = true;
                break;
            case "--ignore-spotify-match-warnings":
                if (IgnoreSpotifyMatchWarnings) Log.Warning($"Argument \"{v}\" already passed");
                IgnoreSpotifyMatchWarnings = true;
                break;
            case "--har":
                if (Har is not null)
                {
                    Log.Error($"HAR path already defined");
                    success = false;
                    break;
                }

                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a path name after the argument {v}");
                    success = false;
                    break;
                }

                Har = w;
                break;
            case "-c" or "--config":
                if (!TryRead(opts, ref i, out w))
                {
                    Log.Error($"Expected a filename after the argument {v}");
                    success = false;
                    break;
                }

                string c = w;
                if (!File.Exists(c))
                {
                    Log.Error($"File \"{c}\" doesn't exists");
                    success = false;
                    break;
                }

                using (FileStream f = new(c, FileMode.Open, FileAccess.Read))
                {
                    TomlDocument doc = CsTomlSerializer.Deserialize<TomlDocument>(f);
                    ReadConfig(doc, ref success);
                }
                break;
            default:
                i--;
                break;
        }
    }

    protected virtual void ReadArguments(string[] args, ref int i, ref bool success)
    {
    }

    protected virtual void Validate(ref bool success)
    {

    }

    protected virtual void ReadConfig(TomlDocument doc, ref bool success)
    {
        var v = this;

        if (doc.RootNode["dry"].TryGetBool(out bool dryRun))
        {
            v.DryRun = dryRun;
        }

        if (doc.RootNode["log"].HasValue)
        {
            if (doc.RootNode["log"]["ignore-meta-warnings"].TryGetBool(out bool ignoreMetaWarnings))
            {
                v.IgnoreMetaWarnings = ignoreMetaWarnings;
            }

            if (doc.RootNode["log"]["har"].TryGetString(out string? har))
            {
                v.Har = har;
            }
        }

        if (doc.RootNode["cache"].HasValue)
        {
            if (doc.RootNode["cache"]["path"].TryGetString(out string? path))
            {
                v.HttpCachePath = path;
            }

            if (doc.RootNode["cache"]["lifetime"].TryGetString(out string? lifetime))
            {
                if (!ParseTimeSpan(lifetime, out TimeSpan lifetimeV))
                {
                    success = false;
                }
                else
                {
                    v.HttpCacheLifetime = lifetimeV;
                }
            }
        }

        if (doc.RootNode["soundcloud"].HasValue)
        {
            if (doc.RootNode["soundcloud"]["ignore-match-warnings"].TryGetBool(out bool ignoreMatchWarnings))
            {
                v.IgnoreSoundCloudMatchWarnings = ignoreMatchWarnings;
            }

            if (doc.RootNode["soundcloud"]["cookies"].TryGetString(out string? cookies))
            {
                if (!File.Exists(cookies))
                {
                    Log.Error($"File \"{cookies}\" doesn't exists");
                    success = false;
                }

                if (!File.Exists(cookies))
                {
                    Log.Error($"File \"{cookies}\" doesn't exists");
                    success = false;
                }
                else
                {
                    if (SoundCloudCookies.IsDefault) SoundCloudCookies = [];
                    SoundCloudCookies = SoundCloudCookies.AddRange(NetscapeCookieFile.Parse(File.ReadAllText(cookies)));
                }
            }

            if (doc.RootNode["soundcloud"]["debug"].TryGetString(out string? debug))
            {
                v.SoundCloudDebugPath = debug;
            }

            if (doc.RootNode["soundcloud"]["credentials"].TryGetString(out string? credentials))
            {
                if (!File.Exists(credentials))
                {
                    Log.Warning($"File \"{credentials}\" doesn't exists");
                    success = false;
                }
                else
                {
                    v.SoundCloudCredentials = JsonSerializer.Deserialize<SoundCloud.SoundCloudCredentials>(File.ReadAllText(credentials)) ?? throw new JsonException();
                }
            }
            else if (doc.RootNode["soundcloud"]["credentials"].HasValue)
            {
                if (doc.RootNode["soundcloud"]["credentials"]["user-agent"].TryGetString(out string? userAgent)
                    && doc.RootNode["soundcloud"]["credentials"]["user-agent"].TryGetString(out string? jslp)
                    && doc.RootNode["soundcloud"]["credentials"]["user-agent"].TryGetString(out string? sessionId)
                    && doc.RootNode["soundcloud"]["credentials"]["user-agent"].TryGetString(out string? token))
                {
                    v.SoundCloudCredentials = new()
                    {
                        UserAgent = userAgent,
                        Jspl = jslp,
                        SessionId = sessionId,
                        Token = token,
                    };
                }
            }
        }

        if (doc.RootNode["spotify"].HasValue)
        {
            if (doc.RootNode["spotify"]["ignore-match-warnings"].TryGetBool(out bool ignoreMatchWarnings))
            {
                v.IgnoreSpotifyMatchWarnings = ignoreMatchWarnings;
            }

            if (doc.RootNode["spotify"]["cookies"].TryGetString(out string? cookies))
            {
                if (!File.Exists(cookies))
                {
                    Log.Error($"File \"{cookies}\" doesn't exists");
                    success = false;
                }

                if (!File.Exists(cookies))
                {
                    Log.Error($"File \"{cookies}\" doesn't exists");
                    success = false;
                }
                else
                {
                    if (SpotifyCookies.IsDefault) SpotifyCookies = [];
                    SpotifyCookies = SpotifyCookies.AddRange(NetscapeCookieFile.Parse(File.ReadAllText(cookies)));
                }
            }

            if (doc.RootNode["spotify"]["debug"].TryGetString(out string? debug))
            {
                v.SpotifyDebugPath = debug;
            }

            if (doc.RootNode["spotify"]["credentials"].TryGetString(out string? credentials))
            {
                if (!File.Exists(credentials))
                {
                    Log.Warning($"File \"{credentials}\" doesn't exists");
                    success = false;
                }
                else
                {
                    v.SpotifyCredentials = JsonSerializer.Deserialize<Spotify.SpotifyCredentials>(File.ReadAllText(credentials)) ?? throw new JsonException();
                }
            }
            else if (doc.RootNode["spotify"]["credentials"].HasValue)
            {
                if (doc.RootNode["spotify"]["credentials"]["user-agent"].TryGetString(out string? userAgent))
                {
                    v.SpotifyCredentials = new()
                    {
                        UserAgent = userAgent,
                    };
                }
            }
        }

        if (doc.RootNode["youtube"].HasValue)
        {
            if (doc.RootNode["youtube"]["credentials"].TryGetString(out string? credentials))
            {
                v.YouTubeCredentialsPath = credentials;
            }
        }
    }

    protected static bool TryRead(string[] args, ref int i, [NotNullWhen(true)] out string? arg)
    {
        if (i >= args.Length)
        {
            arg = null;
            return false;
        }
        else
        {
            arg = args[i++];
            return true;
        }
    }

    static bool ParseTimeSpan(string value, out TimeSpan timeSpan)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            timeSpan = TimeSpan.Zero;
            return false;
        }

        if (value == "i")
        {
            timeSpan = TimeSpan.MaxValue;
            return true;
        }

        if (value == "0")
        {
            timeSpan = TimeSpan.Zero;
            return true;
        }

        timeSpan = TimeSpan.Zero;
        foreach (string item in value.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (item.Length <= 1)
            {
                Log.Error($"Invalid time segment \"{item}\"");
                return false;
            }

            if (!long.TryParse(item[..^1], out long x))
            {
                Log.Error($"Invalid time segment number \"{item[..^1]}\"");
                return false;
            }

            switch (item[^1])
            {
                case 's': timeSpan = timeSpan.Add(TimeSpan.FromSeconds(x)); break;
                case 'm': timeSpan = timeSpan.Add(TimeSpan.FromMinutes(x)); break;
                case 'h': timeSpan = timeSpan.Add(TimeSpan.FromHours(x)); break;
                case 'd': timeSpan = timeSpan.Add(TimeSpan.FromDays(x)); break;
                case 'w': timeSpan = timeSpan.Add(TimeSpan.FromDays(x * 7)); break;
                case 'M': timeSpan = timeSpan.Add(TimeSpan.FromDays(x * 30)); break;
                case 'y': timeSpan = timeSpan.Add(TimeSpan.FromDays(x * 365)); break;
                default: Log.Error($"Invalid time segment suffix \"{item[^1]}\""); return false;
            }
        }

        return true;
    }
}
