using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class CreatorSubscription
{
    [JsonPropertyName("product")] public Product? Product { get; init; }
}
