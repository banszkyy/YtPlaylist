using System.Collections.Immutable;
using Logger;

namespace YtPlaylist;

static class MetaBasedDeduplication
{
    public static List<Duplication> Detect(ImmutableArray<MusicFile> files, CancellationToken cancellationToken)
    {
        List<Duplication> duplicates = [];

        using (ProgressBar progress = new() { MaxWidth = 70 })
        {
            for (int i = 0; i < files.Length; i++)
            {
                progress.Report(i, files.Length);

                cancellationToken.ThrowIfCancellationRequested();

                MusicFile reference = files[i];
                if (duplicates.Any(v => v.Reference == reference || v.Duplicates.Any(v => v.Other == reference))) continue;

                if (!Detect(reference, files[(i + 1)..], out Duplication duplication, cancellationToken)) continue;

                duplicates.Add(duplication);
            }
        }

        return duplicates;
    }

    public static bool Detect(MusicFile reference, ImmutableArray<MusicFile> others, out Duplication duplication, CancellationToken cancellationToken)
    {
        MusicFile a = reference;
        List<(MusicFile Other, float Similarity)> dups = [];

        using (ProgressBar progress = new() { MaxWidth = 70 })
        {
            for (int j = 0; j < others.Length; j++)
            {
                progress.Report(j, others.Length);

                cancellationToken.ThrowIfCancellationRequested();

                MusicFile other = others[j];
                int matches = 0;

                if (a.PlaylistVideo is not null && other.PlaylistVideo is not null
                    && MetaGuesser.Guess(a.PlaylistVideo) == MetaGuesser.Guess(other.PlaylistVideo))
                {
                    matches++;
                }

                if (a.Meta.Performers.SequenceEqual(other.Meta.Performers)
                    && a.Meta.Title == other.Meta.Title
                    && a.Meta.RemixedBy == other.Meta.RemixedBy)
                {
                    matches++;
                }

                if (MetaGuesser.Guess(Path.GetFileNameWithoutExtension(a.Path)) == MetaGuesser.Guess(Path.GetFileNameWithoutExtension(other.Path)))
                {
                    matches++;
                }

                if (matches == 0) continue;

                dups.Add((other, matches / 3f));
            }

            if (dups.Count > 0)
            {
                duplication = new Duplication(reference, [.. dups]);
                return true;
            }
        }

        duplication = default;
        return false;
    }
}