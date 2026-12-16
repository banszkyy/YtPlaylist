using System.Text.Json.Serialization;
using J = System.Text.Json.Serialization.JsonPropertyNameAttribute;

namespace YtPlaylist.Spotify;

sealed class DeltaRequest
{
    [J("deltas")] public required IReadOnlyList<Delta> Deltas { get; set; }
}

sealed class Delta
{
    [J("ops")] public required IReadOnlyList<DeltaOperation> Operations { get; set; }
    [J("info")] public required DeltaInfo Info { get; set; }
}

sealed class DeltaInfo
{
    [J("source")] public required OperationSource2 Source { get; set; }
}

sealed class OperationSource2
{
    [J("client")] public required string Client { get; set; }
}

sealed class DeltaOperation
{
    [J("kind")] public required string Kind { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), J("rem")] public RemoveOperation? Remove { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), J("add")] public AddOperation? Add { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), J("updateItemAttributes")] public UpdateItemAttributesOperation? UpdateItemAttributes { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), J("updateListAttributes")] public UpdateListAttributesOperation? UpdateListAttributes { get; set; }
}

sealed class AddOperation
{
    [J("addFirst")] public required bool AddFirst { get; set; }
    [J("items")] public required IReadOnlyList<AddOperationItem> Items { get; set; }
}

sealed class AddOperationItem
{
    [J("attributes")] public required Dictionary<string, object> Attributes { get; set; }
    [J("uri")] public required string Uri { get; set; }
}

sealed class RemoveOperation
{
    [J("items")] public required IReadOnlyList<OperationItem> Items { get; set; }
    [J("itemsAsKey")] public required bool ItemsAsKey { get; set; }
}

sealed class UpdateItemAttributesOperation
{
    [J("item")] public required OperationItem Item { get; set; }
    [J("newAttributes")] public required UpdateAttributesOperationNewAttributes NewAttributes { get; set; }
}

sealed class UpdateListAttributesOperation
{
    [J("newAttributes")] public required UpdateAttributesOperationNewAttributes NewAttributes { get; set; }
}

sealed class UpdateAttributesOperationNewAttributes
{
    [J("values")] public required Dictionary<string, object> Values { get; set; }
}

sealed class OperationItem
{
    [J("uri")] public required string Uri { get; set; }

    public override string ToString() => $"<{Uri}>";
}

sealed class OperationsRequest
{
    [J("ops")] public required IReadOnlyList<OperationItem2> Operations { get; set; }
}

sealed class OperationItem2
{
    [J("kind")] public required string Kind { get; set; }
    [J("updateListAttributes")] public required UpdateListAttributes UpdateListAttributes { get; set; }
}

sealed class UpdateListAttributes
{
    [J("newAttributes")] public required NewAttributes NewAttributes { get; set; }
}

sealed class NewAttributes
{
    [J("values")] public required Values2 Values { get; set; }
}

sealed class Values2
{
    [J("name")] public required string Name { get; set; }

    public override string ToString() => Name;
}
