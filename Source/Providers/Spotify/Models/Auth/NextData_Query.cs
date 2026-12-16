using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace YtPlaylist.Spotify;

sealed class NextData_Query
{
    [J("code")] public required string Code { get; init; }
    [J("flow_ctx")] public required string FlowCtx { get; init; }
}
