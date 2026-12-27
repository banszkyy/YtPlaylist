namespace YtPlaylist;

sealed class AppActionCopy : AppAction
{
    public required string Source { get; init; }
    public required string Destination { get; init; }
    public required string? IssuesFile { get; init; }
}
