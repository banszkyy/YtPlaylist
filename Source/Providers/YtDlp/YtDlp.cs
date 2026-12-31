using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Logger;

namespace YtPlaylist;

static class YtDlp
{
    class TrafficEntryBuilder
    {
        public required DateTimeOffset SentTime;
        public DateTimeOffset? ReceivedTime;
        public required string Send;
        public string? Reply;
        public readonly Dictionary<string, string> Headers = [];
    }

    public static void DownloadAudioData(string filename, string url, ImmutableArray<string> additionalArguments, HarLogger.HarPageLogger? logger)
    {
        using (Log.Auto())
        {
            List<string> args = [
                $"--output",
                $"\"{filename}\"",
                $"--extract-audio",
                $"--audio-format",
                "mp3",
            ];
            if (logger is not null)
            {
                args.AddRange([
                    "--print-traffic"
                ]);
            }
            args.AddRange(additionalArguments);
            args.Add(url);
            using Process process = Process.Start(new ProcessStartInfo()
            {
                FileName = "yt-dlp",
                Arguments = string.Join(' ', args),
                UseShellExecute = true,
                RedirectStandardOutput = logger is not null,
            })!;
            if (logger is not null)
            {
                void FinishTrafficEntry(TrafficEntryBuilder? trafficEntryBuilder)
                {
                    if (trafficEntryBuilder is null) return;

                    var w = new Regex(@"^([A-Z]+) [^ ]+ HTTP\/[0-9\.]+\\r\\n(.*)\\r\\n\\r\\n(.*)").Match(trafficEntryBuilder.Send);
                    if (w.Success)
                    {
                        var method = w.Groups[1].Value;
                        var url = w.Groups[2].Value;
                        var httpVersion = w.Groups[3].Value;
                        var headers = w.Groups[4].Value.Split(@"\r\n").Select(v => v.Split(": ")).Select(v => new Har.NameValuePair(v[0], v[1])).ToList();
                        var body = w.Groups[5].Value;

                        var req = new Har.Request()
                        {
                            Method = method,
                            BodySize = body.Length,
                            Cookies = [],
                            HeadersSize = -1,
                            HttpVersion = httpVersion,
                            Headers = headers,
                            QueryString = [],
                            Url = url,
                        };

                        var res = new Har.Response()
                        {
                            BodySize = 0,
                            Content = new Har.Content()
                            {
                                Encoding = null,
                                MimeType = null,
                                Size = 0,
                                Text = null,
                            },
                            Cookies = [],
                            Headers = [],
                            HeadersSize = 0,
                            HttpVersion = string.Empty,
                            RedirectUrl = string.Empty,
                            Status = 0,
                            StatusText = string.Empty,
                            Comment = null,
                        };

                        if (trafficEntryBuilder.Reply is not null)
                        {
                            w = new Regex(@"^reply: 'HTTP\/([0-9.]+) ([0-9]+) (.+)\\r\\n.*'$").Match(trafficEntryBuilder.Reply);
                            if (w.Success)
                            {
                                res.HttpVersion = w.Groups[1].Value;
                                if (int.TryParse(w.Groups[2].Value, out int status))
                                {
                                    res.Status = status;
                                    res.StatusText = w.Groups[3].Value;
                                }
                            }
                        }

                        logger.AddUnsafe(new Har.Entry()
                        {
                            Cache = new Har.Cache()
                            {
                                BeforeRequest = null,
                                AfterRequest = null,
                            },
                            Request = req,
                            Response = res,
                            StartedDateTime = trafficEntryBuilder.SentTime,
                            Time = trafficEntryBuilder.ReceivedTime.HasValue ? (long)(trafficEntryBuilder.SentTime - trafficEntryBuilder.ReceivedTime.Value).TotalMilliseconds : 0,
                            Timings = new Har.Timings()
                            {
                                Blocked = null,
                                Connect = null,
                                Dns = null,
                                Receive = null,
                                Send = null,
                                Ssl = null,
                                Wait = trafficEntryBuilder.ReceivedTime.HasValue ? (long)(trafficEntryBuilder.SentTime - trafficEntryBuilder.ReceivedTime.Value).TotalMilliseconds : null,
                            },
                            ServerIpAddress = null,
                        });
                    }
                }

                string builder = string.Empty;
                TrafficEntryBuilder? trafficEntryBuilder = null;
                process.OutputDataReceived += (_, e) =>
                {
                    builder += e.Data;
                    while (true)
                    {
                        int i = builder.IndexOf('\n');
                        if (i == -1) break;
                        string line = builder[..i].Trim();

                        Match match = new Regex(@"^send: b'(.*)'$").Match(line);
                        if (match.Success)
                        {
                            if (trafficEntryBuilder is not null) FinishTrafficEntry(trafficEntryBuilder);
                            trafficEntryBuilder = new()
                            {
                                SentTime = DateTimeOffset.UtcNow,
                                Send = match.Groups[1].Value,
                            };
                        }
                        match = new Regex(@"^reply: '(.*)'$").Match(line);
                        if (match.Success && trafficEntryBuilder is not null)
                        {
                            trafficEntryBuilder.ReceivedTime = DateTimeOffset.UtcNow;
                            trafficEntryBuilder.Reply = match.Groups[1].Value;
                        }
                        match = new Regex(@"^header: (.+): (.+)$").Match(line);
                        if (match.Success && trafficEntryBuilder is not null)
                        {
                            trafficEntryBuilder.Headers[match.Groups[1].Value] = match.Groups[2].Value;
                        }

                        builder = i >= builder.Length ? string.Empty : builder[(i + 1)..];
                    }
                };
                process.WaitForExit();
                if (trafficEntryBuilder is not null) FinishTrafficEntry(trafficEntryBuilder);
            }
            else
            {
                process.WaitForExit();
            }
            if (process.ExitCode != 0) throw new YtDlpExceptionException(process.ExitCode);
        }
    }
}
