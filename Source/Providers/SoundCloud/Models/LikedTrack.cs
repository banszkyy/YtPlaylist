using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class LikedTrack
{
    [JsonPropertyName("created_at")] public DateTimeOffset CreatedAt { get; init; }
    [JsonPropertyName("kind")] public string? Kind { get; init; }
    [JsonPropertyName("track")] public required Track Track { get; init; }
}
