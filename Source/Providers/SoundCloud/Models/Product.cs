using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class Product
{
    [JsonPropertyName("id")] public string? Id { get; init; }
}
