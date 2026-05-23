using System.Text.Json;
using System.Text.Json.Nodes;
using TAS.TRL.Engine.Scoring;
using Xunit;

namespace TAS.TRL.Engine.LiveApiVerification;

internal static class LiveApiTestSupport
{
    public static void AssertCriterionPlaces(
        IReadOnlyList<PlacementEntityResult> actual,
        params (string EntityId, decimal Place)[] expected)
    {
        var actualByEntity = actual.ToDictionary(result => result.EntityId, StringComparer.Ordinal);
        foreach (var (entityId, expectedPlace) in expected)
        {
            Assert.True(actualByEntity.TryGetValue(entityId, out var actualResult), $"Missing placement result '{entityId}'.");
            Assert.Equal(expectedPlace, actualResult.Place);
        }
    }

    public static JsonNode GetJson(HttpClient httpClient, string url, CancellationToken cancellationToken)
    {
        var content = httpClient.GetStringAsync(url, cancellationToken).GetAwaiter().GetResult();
        return JsonNode.Parse(content) ?? throw new InvalidOperationException($"API response from '{url}' was empty.");
    }

    public static string ApiEntityId(JsonNode participant)
    {
        return ApiInt(participant["nr"]!).ToString();
    }

    public static int ApiInt(JsonNode node)
    {
        return node.GetValue<JsonElement>().GetInt32();
    }

    public static decimal ApiDecimal(JsonNode node)
    {
        return node.GetValue<JsonElement>().GetDecimal();
    }

    public static string RulePath(string fileName)
    {
        return Path.Combine(FindRepositoryRoot(), "rules", fileName);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "TAS.TRL.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Could not find repository root.");
    }
}
