using System.Text.Json;
using System.Text.Json.Serialization;

namespace TAS.TRL.Engine.Trl;

public sealed record RuleSet
{
    [JsonPropertyName("$schema")]
    public string? Schema { get; init; }

    public string TrlVersion { get; init; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ExpectedChecksum { get; init; }

    public string Id { get; init; } = "";

    public IReadOnlyList<string> Uses { get; init; } = Array.Empty<string>();

    public IReadOnlyDictionary<string, string> Definitions { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, RuleWorkflow> Workflows { get; init; } =
        new Dictionary<string, RuleWorkflow>(StringComparer.Ordinal);

    [JsonIgnore]
    public TrlRuleChecksum Checksum { get; init; } = TrlRuleChecksum.Empty;
}

public sealed record RuleWorkflow
{
    public string Description { get; init; } = "";

    public string Input { get; init; } = "";

    public string Output { get; init; } = "";

    public IReadOnlyList<RuleStep> Steps { get; init; } = Array.Empty<RuleStep>();
}

public sealed record RuleStep
{
    public string Id { get; init; } = "";

    public string Op { get; init; } = "";

    public string From { get; init; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement> Args { get; init; } =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    public bool TryGet<T>(string name, out T? value)
    {
        if (!Args.TryGetValue(name, out var element))
        {
            value = default;
            return false;
        }

        value = element.Deserialize<T>(TrlRuleSetJson.Options);
        return true;
    }

    public T GetRequired<T>(string name)
    {
        if (!TryGet<T>(name, out var value) || value is null)
        {
            throw new InvalidOperationException($"Rule step '{Id}' requires argument '{name}'.");
        }

        return value;
    }
}

public sealed record TrlRuleChecksum(
    string Algorithm,
    string Value,
    IReadOnlyList<string> IncludedRules)
{
    public static TrlRuleChecksum Empty { get; } = new("", "", Array.Empty<string>());
}

public static class TrlRuleSetJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        WriteIndented = true
    };

    public static RuleSet Parse(string json)
    {
        return JsonSerializer.Deserialize<RuleSet>(json, Options)
            ?? throw new InvalidOperationException("Rule set JSON did not contain a valid rule set.");
    }

    public static SharedRuleLibrary ParseSharedLibrary(string json)
    {
        return JsonSerializer.Deserialize<SharedRuleLibrary>(json, Options)
            ?? throw new InvalidOperationException("Shared rule library JSON did not contain a valid library.");
    }

    public static RuleSet ParseFile(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var ruleSet = Parse(File.ReadAllText(fullPath));
        return RuleSetResolver.Resolve(ruleSet, Path.GetDirectoryName(fullPath)!);
    }

    public static string Serialize(RuleSet ruleSet)
    {
        return JsonSerializer.Serialize(ruleSet, Options);
    }
}
