using System.Diagnostics.CodeAnalysis;

namespace YtPlaylist;

interface IUploadedMedia : IEquatable<IUploadedMedia>
{
    public string Uri { get; }
    public string? Artist { get; }
    public string? Title { get; }
    public TimeSpan? Duration { get; }
}

sealed class GenericMedia : IUploadedMedia
{
    public string Uri { get; }
    public string? Artist { get; }
    public string? Title { get; }
    public TimeSpan? Duration { get; }

    public GenericMedia(string uri, string? artist = null, string? title = null, TimeSpan? duration = null)
    {
        Uri = uri;
        Artist = artist;
        Title = title;
        Duration = duration;
    }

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
