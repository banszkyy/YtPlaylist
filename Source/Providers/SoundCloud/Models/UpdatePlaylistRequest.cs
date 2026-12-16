using System.Text.Json.Serialization;

namespace YtPlaylist.SoundCloud;

sealed class UpdatePlaylistRequest
{
    [JsonPropertyName("playlist")] public required UpdatePlaylistContent Playlist { get; set; }
}
