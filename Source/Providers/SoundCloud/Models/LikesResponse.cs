using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class LikesResponse
{
    [JsonPropertyName("collection")] public required IReadOnlyList<LikedTrack> Collection { get; init; }
    [JsonPropertyName("next_href")] public string? NextHref { get; init; }
    [JsonPropertyName("query_urn")] public string? QueryUrn { get; init; }
}
