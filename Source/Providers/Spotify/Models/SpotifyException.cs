namespace YtPlaylist.Spotify;

sealed class SpotifyException(string message) : Exception(message);
