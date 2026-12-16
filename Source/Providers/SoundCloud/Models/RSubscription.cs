using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class RSubscription
{
    [JsonPropertyName("product")] public Product? Product { get; init; }
}
