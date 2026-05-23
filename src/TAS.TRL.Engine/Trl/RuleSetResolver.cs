using System.Text.Json;
using System.Text.Json.Nodes;

namespace TAS.TRL.Engine.Trl;

public static class RuleSetResolver
{
    public static RuleSet Resolve(RuleSet ruleSet, string baseDirectory)
    {
        var libraries = LoadLibraries(baseDirectory);
        var usedLibraryIds = new HashSet<string>(ruleSet.Uses, StringComparer.Ordinal);
        var resolvedWorkflows = ruleSet.Workflows.ToDictionary(
            pair => pair.Key,
            pair => ResolveWorkflow(pair.Value, libraries, usedLibraryIds),
            StringComparer.Ordinal);
        var resolved = ruleSet with
        {
            Workflows = resolvedWorkflows
        };
        var usedLibraries = usedLibraryIds
            .Where(libraries.ContainsKey)
            .Order(StringComparer.Ordinal)
            .Select(id => libraries[id])
            .ToArray();

        return resolved with
        {
            Checksum = TrlChecksumCalculator.Compute(resolved, usedLibraries)
        };
    }

    private static RuleWorkflow ResolveWorkflow(
        RuleWorkflow workflow,
        IReadOnlyDictionary<string, SharedRuleLibrary> libraries,
        HashSet<string> usedLibraryIds)
    {
        return workflow with
        {
            Steps = workflow.Steps
                .Select(step => ResolveStep(step, libraries, usedLibraryIds))
                .ToArray()
        };
    }

    private static RuleStep ResolveStep(
        RuleStep step,
        IReadOnlyDictionary<string, SharedRuleLibrary> libraries,
        HashSet<string> usedLibraryIds)
    {
        if (string.IsNullOrWhiteSpace(step.From))
        {
            return step;
        }

        var fragment = ResolveFragment(libraries, step.From, usedLibraryIds);
        var shared = JsonNode.Parse(fragment.GetRawText())?.AsObject()
            ?? throw new InvalidOperationException($"Shared rule fragment '{step.From}' is not an object.");
        var local = JsonSerializer.SerializeToNode(step, TrlRuleSetJson.Options)?.AsObject()
            ?? throw new InvalidOperationException($"Rule step '{step.Id}' could not be serialized.");
        var merged = MergeObjects(shared, local);

        return merged.Deserialize<RuleStep>(TrlRuleSetJson.Options)
            ?? throw new InvalidOperationException($"Rule step '{step.Id}' could not be resolved.");
    }

    private static JsonElement ResolveFragment(
        IReadOnlyDictionary<string, SharedRuleLibrary> libraries,
        string reference,
        HashSet<string> usedLibraryIds)
    {
        var parts = reference.Split('.', 2);
        if (parts.Length != 2)
        {
            throw new InvalidOperationException($"Shared rule reference '{reference}' must be '<library>.<fragment>'.");
        }

        if (!libraries.TryGetValue(parts[0], out var library))
        {
            throw new InvalidOperationException($"Shared rule library '{parts[0]}' was not found.");
        }

        if (!library.Fragments.TryGetValue(parts[1], out var fragment))
        {
            throw new InvalidOperationException($"Shared rule fragment '{reference}' was not found.");
        }

        usedLibraryIds.Add(parts[0]);
        return fragment;
    }

    private static JsonObject MergeObjects(JsonObject shared, JsonObject local)
    {
        var merged = JsonNode.Parse(shared.ToJsonString())!.AsObject();
        foreach (var (key, value) in local)
        {
            if (value is null)
            {
                continue;
            }

            if (value is JsonValue jsonValue
                && jsonValue.TryGetValue<string>(out var stringValue)
                && string.IsNullOrWhiteSpace(stringValue)
                && !StringComparer.Ordinal.Equals(key, "id"))
            {
                continue;
            }

            merged[key] = JsonNode.Parse(value.ToJsonString());
        }

        return merged;
    }

    private static IReadOnlyDictionary<string, SharedRuleLibrary> LoadLibraries(string baseDirectory)
    {
        var sharedDirectory = Path.Combine(baseDirectory, "shared");
        if (!Directory.Exists(sharedDirectory))
        {
            return new Dictionary<string, SharedRuleLibrary>(StringComparer.Ordinal);
        }

        return Directory.EnumerateFiles(sharedDirectory, "*.tas.json")
            .Select(path => TrlRuleSetJson.ParseSharedLibrary(File.ReadAllText(path)))
            .ToDictionary(library => library.Id, StringComparer.Ordinal);
    }
}
