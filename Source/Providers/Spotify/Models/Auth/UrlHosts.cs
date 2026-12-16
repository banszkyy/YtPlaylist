using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace YtPlaylist.Spotify;

sealed class UrlHosts
{
    [J("login")] public string? Login { get; init; }
    [J("signup")] public string? Signup { get; init; }
}