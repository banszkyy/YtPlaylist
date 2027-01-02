using System.Diagnostics.CodeAnalysis;

namespace YtPlaylist;

interface IUploadedMedia : IEquatable<IUploadedMedia>
{
    public string Uri { get; }
    public string? Artist { get; }
    public string? Title { get; }
    public TimeSpan? Duration { get; }
}

sealed class GenericMedia(string uri, string? artist = null, string? title = null, TimeSpan? duration = null) : IUploadedMedia
{
    public string Uri { get; } = uri;
    public string? Artist { get; } = artist;
    public string? Title { get; } = title;
    public TimeSpan? Duration { get; } = duration;

    public bool Equals(IUploadedMedia? other) => other is GenericMedia genericMedia && genericMedia.Uri == Uri;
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
