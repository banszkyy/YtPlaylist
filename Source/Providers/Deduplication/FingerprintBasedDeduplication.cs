using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Logger;

namespace YtPlaylist;

static class FingerprintBasedDeduplication
{
    public static async Task<List<Duplication>> Detect(ImmutableArray<MusicFile> files, CancellationToken cancellationToken)
    {
        List<Duplication> duplicates = [];

        Channel<MusicFile> channel = Channel.CreateUnbounded<MusicFile>();

        Task fingerprinterTask = Task.Run(async () =>
        {
            await Parallel.ForAsync(0, files.Length - 1, async (i, cancellationToken) =>
            {
                files[i].Fingerprint = await Chromaprint.Fingerprint(files[i].Path, cancellationToken);
                await channel.Writer.WriteAsync(files[i], cancellationToken);
            });
            channel.Writer.Complete();
        }, cancellationToken);

        Dictionary<uint, List<(int Track, int Pos)>> index = [];
        List<MusicFile> seen = [];

        using (SteppingProgressBar progress = new(files.Length) { MaxWidth = 70 })
        {
            await foreach (MusicFile track in channel.Reader.ReadAllAsync(cancellationToken))
            {
                progress.Step($"[{track.Playlist.Title}] {track.Meta}", 1);
                cancellationToken.ThrowIfCancellationRequested();

                if (track.Fingerprint is null) continue;
                Dictionary<(int Track, int Offset), int> votes = [];

                for (int i = 0; i < track.Fingerprint.Length; i++)
                {
                    if (!index.TryGetValue(track.Fingerprint[i] >> 12, out List<(int Track, int Pos)>? hits)) continue;
                    if (hits.Count >= 200) continue;

                    foreach ((int other, int j) in hits)
                    {
                        CollectionsMarshal.GetValueRefOrAddDefault(votes, (other, j - i), out _)++;
                    }
                }

                Dictionary<int, double> best = [];

                foreach (((int otherIndex, int offset), int count) in votes.OrderByDescending(v => v.Value).Take(50))
                {
                    if (count < 5) break;
                    var other = seen[otherIndex];
                    if (other.Fingerprint is null) continue;

                    (double ber, int n) = Chromaprint.Score(track.Fingerprint, other.Fingerprint, offset);
                    if (n < 240) continue;
                    if (ber > 0.15) continue;

                    double coverage = (double)n / Math.Min(track.Fingerprint.Length, other.Fingerprint.Length);
                    if (coverage < 0.9) continue;

                    best[otherIndex] = Math.Min(ber, best.GetValueOrDefault(otherIndex, 1.0));
                }

                if (best.Count > 0)
                {
                    duplicates.Add(new Duplication(track, [
                        ..best.Select(v => (seen[v.Key], (float)(1.0 - v.Value)))
                    ]));
                }

                int id = seen.Count;
                seen.Add(track);

                for (int i = 0; i < track.Fingerprint.Length; i++)
                {
                    ref List<(int Track, int Pos)>? list = ref CollectionsMarshal.GetValueRefOrAddDefault(index, track.Fingerprint[i] >> 12, out _);
                    (list ??= []).Add((id, i));
                }
            }
        }

        await fingerprinterTask;

        return duplicates;
    }

    public static async Task<Duplication?> Detect(MusicFile reference, ImmutableArray<MusicFile> files, CancellationToken cancellationToken)
    {
        List<Duplication> duplicates = [];

        Channel<MusicFile> channel = Channel.CreateUnbounded<MusicFile>();

        Task fingerprinterTask = Task.Run(async () =>
        {
            await Parallel.ForAsync(0, files.Length - 1, async (i, cancellationToken) =>
            {
                files[i].Fingerprint = await Chromaprint.Fingerprint(files[i].Path, cancellationToken);
                await channel.Writer.WriteAsync(files[i], cancellationToken);
            });
            channel.Writer.Complete();
        }, cancellationToken);

        Dictionary<uint, List<(int Track, int Pos)>> index = [];
        List<MusicFile> seen = [];

        using (SteppingProgressBar progress = new(files.Length) { MaxWidth = 70 })
        {
            await foreach (MusicFile track in channel.Reader.ReadAllAsync(cancellationToken))
            {
                progress.Step($"[{track.Playlist.Title}] {track.Meta}", 1);
                cancellationToken.ThrowIfCancellationRequested();

                if (track.Fingerprint is null) continue;

                if (track == reference)
                {
                    Dictionary<(int Track, int Offset), int> votes = [];

                    for (int i = 0; i < track.Fingerprint.Length; i++)
                    {
                        if (!index.TryGetValue(track.Fingerprint[i] >> 12, out List<(int Track, int Pos)>? hits)) continue;
                        if (hits.Count >= 200) continue;

                        foreach ((int other, int j) in hits)
                        {
                            CollectionsMarshal.GetValueRefOrAddDefault(votes, (other, j - i), out _)++;
                        }
                    }

                    Dictionary<int, double> best = [];

                    foreach (((int otherIndex, int offset), int count) in votes.OrderByDescending(v => v.Value).Take(50))
                    {
                        if (count < 5) break;
                        var other = seen[otherIndex];
                        if (other.Fingerprint is null) continue;

                        (double ber, int n) = Chromaprint.Score(track.Fingerprint, other.Fingerprint, offset);
                        if (n < 240) continue;
                        if (ber > 0.15) continue;

                        double coverage = (double)n / Math.Min(track.Fingerprint.Length, other.Fingerprint.Length);
                        if (coverage < 0.9) continue;

                        best[otherIndex] = Math.Min(ber, best.GetValueOrDefault(otherIndex, 1.0));
                    }

                    if (best.Count > 0)
                    {
                        return new Duplication(track, [
                            ..best.Select(v => (seen[v.Key], (float)(1.0 - v.Value)))
                        ]);
                    }
                }

                int id = seen.Count;
                seen.Add(track);

                for (int i = 0; i < track.Fingerprint.Length; i++)
                {
                    ref List<(int Track, int Pos)>? list = ref CollectionsMarshal.GetValueRefOrAddDefault(index, track.Fingerprint[i] >> 12, out _);
                    (list ??= []).Add((id, i));
                }
            }
        }

        await fingerprinterTask;

        return null;
    }
}