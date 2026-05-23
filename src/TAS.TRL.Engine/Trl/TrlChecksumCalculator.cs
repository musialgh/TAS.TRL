using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TAS.TRL.Engine.Trl;

public static class TrlChecksumCalculator
{
    private const string Algorithm = "SHA-256";

    public static TrlRuleChecksum Compute(
        RuleSet ruleSet,
        IEnumerable<SharedRuleLibrary> sharedLibraries)
    {
        var libraries = sharedLibraries
            .OrderBy(library => library.Id, StringComparer.Ordinal)
            .ToArray();
        var includedRuleIds = new[] { ruleSet.Id }
            .Concat(libraries.Select(library => library.Id))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToArray();
        var payload = new
        {
            format = "TAS Rules Language checksum v2",
            ruleSet = SanitizeRuleSet(ruleSet),
            sharedLibraries = libraries.Select(SanitizeSharedLibrary).ToArray()
        };
        var node = JsonSerializer.SerializeToNode(payload, TrlRuleSetJson.Options)
            ?? throw new InvalidOperationException("Checksum payload could not be serialized.");
        var canonicalJson = Canonicalize(node);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson));

        return new TrlRuleChecksum(
            Algorithm,
            "sha256:" + Convert.ToHexString(hash).ToLowerInvariant(),
            includedRuleIds);
    }

    public static TrlRuleChecksum Compute(RuleSet ruleSet)
    {
        return Compute(ruleSet, Array.Empty<SharedRuleLibrary>());
    }

    private static object SanitizeRuleSet(RuleSet ruleSet)
    {
        return new
        {
            ruleSet.TrlVersion,
            ruleSet.Id,
            Uses = ruleSet.Uses.Order(StringComparer.Ordinal).ToArray(),
            Definitions = ruleSet.Definitions
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            Workflows = ruleSet.Workflows
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
        };
    }

    private static object SanitizeSharedLibrary(SharedRuleLibrary library)
    {
        return new
        {
            library.Id,
            library.TrlVersion,
            Definitions = library.Definitions
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            Fragments = library.Fragments
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => JsonNode.Parse(pair.Value.GetRawText()), StringComparer.Ordinal)
        };
    }

    private static string Canonicalize(JsonNode? node)
    {
        return node switch
        {
            null => "null",
            JsonArray array => "[" + string.Join(",", array.Select(Canonicalize)) + "]",
            JsonObject obj => "{" + string.Join(",", obj
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => JsonSerializer.Serialize(pair.Key) + ":" + Canonicalize(pair.Value))) + "}",
            _ => node.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
    }
}
