using System.Text.Json;
using System.Text.Json.Serialization;

namespace TAS.TRL.Engine.Trl;

public sealed record SharedRuleLibrary
{
    [JsonPropertyName("$schema")]
    public string? Schema { get; init; }

    public string Id { get; init; } = "";

    public string TrlVersion { get; init; } = "";

    public IReadOnlyDictionary<string, string> Definitions { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, JsonElement> Fragments { get; init; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);
}
