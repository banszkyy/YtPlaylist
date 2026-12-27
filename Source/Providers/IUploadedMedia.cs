using System.Diagnostics.CodeAnalysis;

namespace YtPlaylist;

interface IUploadedMedia : IEquatable<IUploadedMedia>
{
    public string Uri { get; }
    public string? Artist { get; }
    public string? Title { get; }
    public TimeSpan? Duration { get; }
}

class UploadedMediaComparer : IEqualityComparer<IUploadedMedia>
{
    public static readonly UploadedMediaComparer Instance = new();

    public bool Equals(IUploadedMedia? x, IUploadedMedia? y)
    {
        if (x == y) return true;
        if (x is null || y is null) return false;
        return x.Equals(y);
    }

    public int GetHashCode([DisallowNull] IUploadedMedia obj) => obj.GetHashCode();
}
