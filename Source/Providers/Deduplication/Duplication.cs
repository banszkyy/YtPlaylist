using System.Collections.Immutable;

namespace YtPlaylist;

readonly struct Duplication(MusicFile reference, ImmutableArray<(MusicFile Other, float Similarity)> duplicates)
{
    public MusicFile Reference { get; } = reference;
    public ImmutableArray<(MusicFile Other, float Similarity)> Duplicates { get; } = duplicates;

    public IEnumerable<MusicFile> ToEnumerable() => [
        Reference,
        ..Duplicates.Select(v => v.Other),
    ];
}
