using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class Media
{
    [JsonPropertyName("transcodings")] public IReadOnlyList<Transcoding>? Transcodings { get; init; }
}
