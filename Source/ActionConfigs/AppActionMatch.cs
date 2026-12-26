namespace YtPlaylist;

enum AppActionMatchType
{
    Soundcloud2Youtube,
}

sealed class AppActionMatch : AppAction
{
    public required AppActionMatchType Type { get; init; }
    public required string? SourceFile { get; init; }
    public required string? SourcePlaylist { get; init; }
    public required string? DestinationFile { get; init; }
    public required string? DestinationPlaylist { get; init; }
    public required string? IssuesFile { get; init; }
}
