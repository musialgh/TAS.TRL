using TAS.TRL.Engine;
using TAS.TRL.Engine.Scoring;
using Xunit;

namespace TAS.TRL.Engine.Verification;

internal static class TestSupport
{
    public static DanceMarks Dance(string danceId, params (string EntityId, int[] Places)[] rows)
    {
        var judges = new[] { "A", "B", "C", "D", "E" };
        return new DanceMarks(
            danceId,
            rows.Select(row =>
            {
                if (row.Places.Length != judges.Length)
                {
                    throw new ArgumentException($"Dance '{danceId}', entity '{row.EntityId}' must contain {judges.Length} places.");
                }

                return new EntityMarks(
                    row.EntityId,
                    judges.Zip(row.Places).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal));
            }).ToArray());
    }

    public static EntityDancePlacements Row(string entityId, params (string DanceId, decimal Place)[] places)
    {
        return new EntityDancePlacements(
            entityId,
            places.ToDictionary(place => place.DanceId, place => place.Place, StringComparer.Ordinal));
    }

    public static AdjudicatorSheet Lower(string adjudicatorId, params (string EntityId, int Tq, int Mm)[] rows)
    {
        return new AdjudicatorSheet(
            adjudicatorId,
            "lower",
            rows.Select(row => new CriterionScore(
                row.EntityId,
                new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["TQ"] = row.Tq,
                    ["MM"] = row.Mm
                })).ToArray());
    }

    public static AdjudicatorSheet Upper(string adjudicatorId, params (string EntityId, int Ts, int Cp)[] rows)
    {
        return new AdjudicatorSheet(
            adjudicatorId,
            "upper",
            rows.Select(row => new CriterionScore(
                row.EntityId,
                new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["TS"] = row.Ts,
                    ["CP"] = row.Cp
                })).ToArray());
    }

    public static void AssertPlaces(
        IReadOnlyDictionary<string, decimal> actual,
        params (string EntityId, decimal Place)[] expected)
    {
        foreach (var (entityId, expectedPlace) in expected)
        {
            Assert.True(actual.TryGetValue(entityId, out var actualPlace), $"Missing entity '{entityId}'.");
            Assert.Equal(expectedPlace, actualPlace);
        }
    }

    public static void AssertSelection(
        IReadOnlyList<SelectionEntityResult> actual,
        params (string EntityId, int SelectionMarkCount, bool MeetsSelectionThreshold)[] expected)
    {
        var actualByEntity = actual.ToDictionary(result => result.EntityId, StringComparer.Ordinal);
        foreach (var expectedResult in expected)
        {
            Assert.True(actualByEntity.TryGetValue(expectedResult.EntityId, out var actualResult), $"Missing selection result '{expectedResult.EntityId}'.");
            Assert.Equal(expectedResult.SelectionMarkCount, actualResult.SelectionMarkCount);
            Assert.Equal(expectedResult.MeetsSelectionThreshold, actualResult.MeetsSelectionThreshold);
        }
    }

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

    public static string CopyRulesToTemp()
    {
        var source = Path.Combine(FindRepositoryRoot(), "rules");
        var target = Path.Combine(Path.GetTempPath(), "tas-trl-checksum-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(target);

        foreach (var sourceFile in Directory.EnumerateFiles(source, "*.tas.json", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(source, sourceFile);
            var targetFile = Path.Combine(target, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
            File.Copy(sourceFile, targetFile);
        }

        return target;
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
