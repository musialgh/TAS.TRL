namespace TAS.TRL.Engine.Ranking;

internal sealed record ThresholdPlacementBlock(
    IReadOnlyList<string> EntityIds,
    int PlaceColumn,
    int CountLe,
    decimal SumLe,
    bool IsShared);

internal sealed record ThresholdColumnResult(
    int BaseColumn,
    IReadOnlyList<ThresholdPlacementBlock> Blocks);

internal static class ThresholdColumnRanking
{
    public static ThresholdColumnResult RankNextCandidateBlocks(
        IReadOnlyDictionary<string, IReadOnlyList<decimal>> valuesByEntity,
        IReadOnlyCollection<string> entityIds,
        int startColumn,
        int maxColumn,
        int threshold,
        string scope,
        List<DecisionStep> audit)
    {
        if (startColumn < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(startColumn), "The place column must be positive.");
        }

        for (var placeColumn = startColumn; placeColumn <= maxColumn; placeColumn++)
        {
            var candidates = entityIds
                .Select(entityId => Score(valuesByEntity, entityId, placeColumn))
                .Where(score => score.CountLe >= threshold)
                .OrderBy(score => score.EntityId, StringComparer.Ordinal)
                .ToList();

            if (candidates.Count == 0)
            {
                audit.Add(new DecisionStep(
                    scope,
                    "threshold_column_no_candidate",
                    entityIds.Order(StringComparer.Ordinal).ToArray(),
                    placeColumn,
                    $"No entity reached the configured threshold of {threshold}."));

                continue;
            }

            audit.Add(new DecisionStep(
                scope,
                "threshold_column_candidates",
                candidates.Select(score => score.EntityId).ToArray(),
                placeColumn,
                $"Found {candidates.Count} candidate(s) with threshold {threshold}."));

            var blocks = ResolveCandidateGroups(
                valuesByEntity,
                candidates.Select(score => score.EntityId).ToArray(),
                placeColumn,
                maxColumn,
                scope,
                audit);

            return new ThresholdColumnResult(placeColumn, blocks);
        }

        throw new InvalidOperationException("No candidate could be found, even in the last place column.");
    }

    public static ThresholdMetric Metric(
        IReadOnlyDictionary<string, IReadOnlyList<decimal>> valuesByEntity,
        string entityId,
        int placeColumn,
        int threshold)
    {
        var score = Score(valuesByEntity, entityId, placeColumn);
        return new ThresholdMetric(placeColumn, score.CountLe, score.SumLe, threshold);
    }

    private static IReadOnlyList<ThresholdPlacementBlock> ResolveCandidateGroups(
        IReadOnlyDictionary<string, IReadOnlyList<decimal>> valuesByEntity,
        IReadOnlyList<string> entityIds,
        int placeColumn,
        int maxColumn,
        string scope,
        List<DecisionStep> audit)
    {
        var orderedGroups = entityIds
            .Select(entityId => Score(valuesByEntity, entityId, placeColumn))
            .GroupBy(score => new { score.CountLe, score.SumLe })
            .OrderByDescending(group => group.Key.CountLe)
            .ThenBy(group => group.Key.SumLe)
            .ThenBy(group => group.OrderBy(score => score.EntityId, StringComparer.Ordinal).First().EntityId, StringComparer.Ordinal);

        var blocks = new List<ThresholdPlacementBlock>();

        foreach (var group in orderedGroups)
        {
            var groupScores = group.OrderBy(score => score.EntityId, StringComparer.Ordinal).ToArray();
            var groupEntityIds = groupScores.Select(score => score.EntityId).ToArray();

            if (groupScores.Length == 1)
            {
                var score = groupScores[0];
                audit.Add(new DecisionStep(
                    scope,
                    "threshold_order_by_count_sum",
                    groupEntityIds,
                    placeColumn,
                    $"Count {score.CountLe}, sum {score.SumLe}."));

                blocks.Add(new ThresholdPlacementBlock(
                    groupEntityIds,
                    placeColumn,
                    score.CountLe,
                    score.SumLe,
                    IsShared: false));

                continue;
            }

            audit.Add(new DecisionStep(
                scope,
                "threshold_equal_count_sum",
                groupEntityIds,
                placeColumn,
                $"Equal count {group.Key.CountLe} and sum {group.Key.SumLe}."));

            if (placeColumn >= maxColumn)
            {
                audit.Add(new DecisionStep(
                    scope,
                    "threshold_shared_place",
                    groupEntityIds,
                    placeColumn,
                    "All place columns are exhausted; the place is shared."));

                blocks.Add(new ThresholdPlacementBlock(
                    groupEntityIds,
                    placeColumn,
                    group.Key.CountLe,
                    group.Key.SumLe,
                    IsShared: true));

                continue;
            }

            blocks.AddRange(ResolveCandidateGroups(
                valuesByEntity,
                groupEntityIds,
                placeColumn + 1,
                maxColumn,
                scope,
                audit));
        }

        return blocks;
    }

    private static ThresholdScore Score(
        IReadOnlyDictionary<string, IReadOnlyList<decimal>> valuesByEntity,
        string entityId,
        int placeColumn)
    {
        if (!valuesByEntity.TryGetValue(entityId, out var values))
        {
            throw new ArgumentException($"Unknown entity '{entityId}'.", nameof(entityId));
        }

        var included = values.Where(value => value <= placeColumn).ToArray();
        return new ThresholdScore(entityId, included.Length, included.Sum());
    }

    private sealed record ThresholdScore(string EntityId, int CountLe, decimal SumLe);
}
