using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Logger;

namespace YtPlaylist;

static class Chromaprint
{
    public static async Task<uint[]?> Fingerprint(string path, CancellationToken cancellationToken)
    {
        ProcessStartInfo psi = new("fpcalc")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string? v in new[] { "-raw", "-json", "-length", "0", path }) psi.ArgumentList.Add(v);

        using Process process = Process.Start(psi)!;
        string json = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode != 0)
        {
            string errors = await process.StandardError.ReadToEndAsync(cancellationToken);
            Log.Error($"fpcalc failed on {path}");
            foreach (var error in errors.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                Log.ErrorNoprefix(errors);
            }
            return null;
        }

        using JsonDocument doc = JsonDocument.Parse(json);
        uint[] fingerprint = [.. doc.RootElement.GetProperty("fingerprint")
            .EnumerateArray()
            .Select(e => e.GetUInt32())
        ];

        return fingerprint;
    }

    public static (double Ber, int Length) Score(uint[] a, uint[] b, int offset)
    {
        int i = Math.Max(0, -offset), j = Math.Max(0, offset);
        int n = Math.Min(a.Length - i, b.Length - j);
        if (n <= 0) return (1.0, 0);

        Span<uint> x = a.AsSpan(i, n);
        Span<uint> y = b.AsSpan(j, n);
        Span<ulong> x64 = MemoryMarshal.Cast<uint, ulong>(x);
        Span<ulong> y64 = MemoryMarshal.Cast<uint, ulong>(y);

        long bits = 0;
        for (int k = 0; k < x64.Length; k++)
        {
            bits += BitOperations.PopCount(x64[k] ^ y64[k]);
        }

        if ((n & 1) != 0)
        {
            bits += BitOperations.PopCount(x[n - 1] ^ y[n - 1]);
        }

        return (bits / (32.0 * n), n);
    }
}
