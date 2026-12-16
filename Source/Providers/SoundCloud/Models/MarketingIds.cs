using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class MarketingIds
{
    [JsonPropertyName("gtm")] public string? Gtm { get; init; }
}
