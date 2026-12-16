using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class ConsentManagementJwt
{
    [JsonPropertyName("userId")] public string? UserId { get; init; }
    [JsonPropertyName("jwt")] public string? Jwt { get; init; }
}
