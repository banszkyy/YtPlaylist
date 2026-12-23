using System.Diagnostics;
using System.Runtime.InteropServices;

namespace YtPlaylist.FFMPEG;

static class FFMPEG
{
    public static float[] Decode(string path, int sampleRateHz)
    {
        ProcessStartInfo processStartInfo = new("ffmpeg")
        {
            RedirectStandardOutput = true,
        };
        foreach (string v in new[] { "-v", "error", "-i", path, "-vn", "-ac", "1", "-ar", sampleRateHz.ToString(), "-f", "f32le", "-" }) processStartInfo.ArgumentList.Add(v);
        using Process process = Process.Start(processStartInfo) ?? throw new Exception("Failed to start ffmpeg");
        using MemoryStream memoryStream = new();
        process.StandardOutput.BaseStream.CopyTo(memoryStream);
        process.WaitForExit();
        if (process.ExitCode != 0) throw new Exception($"FFMPEG exited with code {process.ExitCode}");
        if (memoryStream.Length == 0) throw new InvalidDataException("Decode failed");
        return MemoryMarshal.Cast<byte, float>(memoryStream.ToArray()).ToArray();
    }
}
