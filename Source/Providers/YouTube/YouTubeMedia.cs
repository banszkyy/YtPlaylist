using YoutubeExplode.Common;
using YoutubeExplode.Playlists;
using YoutubeExplode.Search;
using YoutubeExplode.Videos;

namespace YtPlaylist;

public class YouTubeMedia : Video, IUploadedMedia
{
    string IUploadedMedia.Uri => Url;
    string? IUploadedMedia.Artist => Author.ChannelTitle;
    string? IUploadedMedia.Title => Title;
    TimeSpan? IUploadedMedia.Duration => Duration;

    public YouTubeMedia(Video video) : base(video.Id, video.Title, video.Author, video.UploadDate, video.Description, video.Duration, video.IsShort, video.Thumbnails, video.Keywords, video.Engagement)
    {
    }

    public YouTubeMedia(VideoSearchResult video) : base(video.Id, video.Title, video.Author, default, string.Empty, video.Duration, false, video.Thumbnails, [], new Engagement(0, 0, 0))
    {
    }

    public YouTubeMedia(PlaylistVideo video) : base(video.Id, video.Title, video.Author, default, string.Empty, video.Duration, false, video.Thumbnails, [], new Engagement(0, 0, 0))
    {
    }

    bool IEquatable<IUploadedMedia>.Equals(IUploadedMedia? other) => other is Video video && video.Id == Id;
}
