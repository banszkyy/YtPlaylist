using System.Diagnostics;
using System.Text.Json;
using Logger;

namespace YtPlaylist.FFMPEG;

static class FFProbe
{
    public static async Task<FFProbeResult?> Probe(string filename, CancellationToken cancellationToken = default)
    {
        using Process? process = Process.Start(new ProcessStartInfo()
        {
            FileName = "ffprobe",
            Arguments = $"-v quiet -show_streams -show_format -print_format json \"{filename}\"",
            RedirectStandardOutput = true,
        });

        if (process is null)
        {
            Log.Error($"Failed to start ffplay");
            return null;
        }
        else
        {
            await process.WaitForExitAsync(cancellationToken);
        }

        string res = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        return JsonSerializer.Deserialize<FFProbeResult>(res);
    }

    public static async Task<int?> TryGetBitRate(string filename, CancellationToken cancellationToken = default)
    {
        FFProbeResult? probe = await Probe(filename, cancellationToken);
        if (probe is null) return null;

        Stream? stream = probe.Streams?.FirstOrDefault(v => v.CodecType == "audio");
        if (stream is null) return null;
        if (stream.BitRate is null) return null;

        if (!int.TryParse(stream.BitRate, out int bitRate)) return null;
        return bitRate;
    }
}
