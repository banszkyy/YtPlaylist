namespace YtPlaylist;

enum AppActionMatchType
{
    Soundcloud2Youtube,
}

sealed class AppActionMatch : AppAction
{
    public required AppActionMatchType Type { get; init; }
    public required string FilePath { get; init; }
}
