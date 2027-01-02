using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class Track : IUploadedMedia
{
    [JsonPropertyName("artwork_url")] public string? ArtworkUrl { get; init; }
    [JsonPropertyName("caption")] public string? Caption { get; init; }
    [JsonPropertyName("commentable")] public bool? Commentable { get; init; }
    [JsonPropertyName("comment_count")] public long? CommentCount { get; init; }
    [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; init; }
    [JsonPropertyName("description")] public string? Description { get; init; }
    [JsonPropertyName("downloadable")] public bool? Downloadable { get; init; }
    [JsonPropertyName("download_count")] public long? DownloadCount { get; init; }
    [JsonPropertyName("duration")] public long? Duration { get; init; }
    [JsonPropertyName("full_duration")] public long? FullDuration { get; init; }
    [JsonPropertyName("embeddable_by")] public string? EmbeddableBy { get; init; }
    [JsonPropertyName("genre")] public string? Genre { get; init; }
    [JsonPropertyName("has_downloads_left")] public bool? HasDownloadsLeft { get; init; }
    [JsonPropertyName("id")] public required long Id { get; init; }
    [JsonPropertyName("kind")] public string? Kind { get; init; }
    [JsonPropertyName("label_name")] public string? LabelName { get; init; }
    [JsonPropertyName("last_modified")] public DateTimeOffset? LastModified { get; init; }
    [JsonPropertyName("license")] public string? License { get; init; }
    [JsonPropertyName("likes_count")] public long? LikesCount { get; init; }
    [JsonPropertyName("permalink")] public string? Permalink { get; init; }
    [JsonPropertyName("permalink_url")] public required string PermalinkUrl { get; init; }
    [JsonPropertyName("playback_count")] public long? PlaybackCount { get; init; }
    [JsonPropertyName("public")] public bool? Public { get; init; }
    [JsonPropertyName("publisher_metadata")] public PublisherMetadata? PublisherMetadata { get; init; }
    [JsonPropertyName("purchase_title")] public string? PurchaseTitle { get; init; }
    [JsonPropertyName("purchase_url")] public string? PurchaseUrl { get; init; }
    [JsonPropertyName("release_date")] public DateTimeOffset? ReleaseDate { get; init; }
    [JsonPropertyName("reposts_count")] public long? RepostsCount { get; init; }
    [JsonPropertyName("secret_token")] public object? SecretToken { get; init; }
    [JsonPropertyName("sharing")] public string? Sharing { get; init; }
    [JsonPropertyName("state")] public string? State { get; init; }
    [JsonPropertyName("streamable")] public bool? Streamable { get; init; }
    [JsonPropertyName("tag_list")] public string? TagList { get; init; }
    [JsonPropertyName("title")] public string? Title { get; init; }
    [JsonPropertyName("uri")] public string? Uri { get; init; }
    [JsonPropertyName("urn")] public string? Urn { get; init; }
    [JsonPropertyName("user_id")] public long? UserId { get; init; }
    [JsonPropertyName("visuals")] public Visuals? Visuals { get; init; }
    [JsonPropertyName("waveform_url")] public string? WaveformUrl { get; init; }
    [JsonPropertyName("display_date")] public DateTimeOffset? DisplayDate { get; init; }
    [JsonPropertyName("media")] public Media? Media { get; init; }
    [JsonPropertyName("station_urn")] public string? StationUrn { get; init; }
    [JsonPropertyName("station_permalink")] public string? StationPermalink { get; init; }
    [JsonPropertyName("track_authorization")] public string? TrackAuthorization { get; init; }
    [JsonPropertyName("monetization_model")] public string? MonetizationModel { get; init; }
    [JsonPropertyName("policy")] public string? Policy { get; init; }
    [JsonPropertyName("user")] public User? User { get; init; }

    string? IUploadedMedia.Title => Title;
    string? IUploadedMedia.Artist => PublisherMetadata?.Artist ?? User?.Username;
    string IUploadedMedia.Uri => PermalinkUrl;
    TimeSpan? IUploadedMedia.Duration => Duration.HasValue ? TimeSpan.FromMilliseconds(Duration.Value) : null;

    public bool Equals(IUploadedMedia? other) => other is Track track && track.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();

    public override string ToString() => Title ?? $"<{Id}>";
}
