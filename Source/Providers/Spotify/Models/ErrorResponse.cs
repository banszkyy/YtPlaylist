using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace YtPlaylist.Spotify;

sealed class ErrorResponse
{
    [J("error")] public required Error Error { get; init; }
}
