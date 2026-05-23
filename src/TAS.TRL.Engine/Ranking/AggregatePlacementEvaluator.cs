using TAS.TRL.Engine.Trl;

namespace TAS.TRL.Engine.Ranking;

internal sealed class AggregatePlacementEvaluator
{
    private readonly AggregatePlacementSettings _settings;

    public AggregatePlacementEvaluator(AggregatePlacementSettings settings)
    {
        _settings = settings;
    }

    public RoundResult Evaluate(
        IReadOnlyList<DanceResult> groupResults,
        IReadOnlyList<DanceMarks>? rawGroups = null)
    {
        if (groupResults.Count == 0)
        {
            throw new ArgumentException("At least one group result is required.", nameof(groupResults));
        }

        var groupIds = groupResults.Select(result => result.DanceId).ToArray();
        var entityIds = groupResults
            .SelectMany(result => result.Placements.Select(placement => placement.EntityId))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        var rows = entityIds
            .Select(entityId => new EntityDancePlacements(
                entityId,
                groupResults.ToDictionary(
                    result => result.DanceId,
                    result => result.PlacesByEntity[entityId],
                    StringComparer.Ordinal)))
            .ToArray();

        return EvaluatePlacements(rows, rawGroups, groupIds);
    }

    public RoundResult EvaluatePlacements(
        IReadOnlyList<EntityDancePlacements> rows,
        IReadOnlyList<DanceMarks>? rawGroups = null,
        IReadOnlyList<string>? expectedGroupIds = null)
    {
        ValidateRows(rows, expectedGroupIds);
        ValidateAggregation();

        var audit = new List<DecisionStep>();
        var decisionsByEntity = rows.ToDictionary(
            row => row.EntityId,
            _ => new List<DecisionStep>(),
            StringComparer.Ordinal);
        var rowsByEntity = rows.ToDictionary(row => row.EntityId, StringComparer.Ordinal);
        var placeSums = rows.ToDictionary(
            row => row.EntityId,
            row => row.PlacesByDance.Values.Sum(),
            StringComparer.Ordinal);

        var assignedPlaces = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var nextFreePlace = 1;

        foreach (var sumGroup in placeSums
            .GroupBy(pair => pair.Value)
            .OrderBy(group => group.Key))
        {
            var tiedEntityIds = sumGroup
                .Select(pair => pair.Key)
                .Order(StringComparer.Ordinal)
                .ToArray();

            IReadOnlyList<RoundPlacementBlock> blocks = tiedEntityIds.Length == 1
                ? [new RoundPlacementBlock(tiedEntityIds, "aggregate_place_sum", $"Place sum {sumGroup.Key}.")]
                : ResolvePlaceOrBetterTie(tiedEntityIds, nextFreePlace, rowsByEntity, rawGroups, audit);

            foreach (var block in blocks)
            {
                var place = PlacementMath.AveragePlace(nextFreePlace, block.EntityIds.Count);
                var decision = new DecisionStep(
                    "round",
                    block.Rule,
                    block.EntityIds,
                    nextFreePlace,
                    $"{block.Detail} Assigned place {place}.");

                audit.Add(decision);

                foreach (var entityId in block.EntityIds)
                {
                    assignedPlaces.Add(entityId, place);
                    decisionsByEntity[entityId].Add(decision);
                }

                nextFreePlace += block.EntityIds.Count;
            }
        }

        var placements = assignedPlaces
            .OrderBy(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new RoundPlacement(
                pair.Key,
                pair.Value,
                placeSums[pair.Key],
                rowsByEntity[pair.Key].PlacesByDance,
                decisionsByEntity[pair.Key]))
            .ToArray();

        return new RoundResult(placements, audit);
    }

    private IReadOnlyList<RoundPlacementBlock> ResolvePlaceOrBetterTie(
        IReadOnlyList<string> entityIds,
        int firstFreePlace,
        IReadOnlyDictionary<string, EntityDancePlacements> rowsByEntity,
        IReadOnlyList<DanceMarks>? rawGroups,
        List<DecisionStep> audit)
    {
        if (!_settings.UsesTieBreak("place_or_better_count_sum"))
        {
            return ResolveFallbackTie(entityIds, firstFreePlace, rawGroups, audit);
        }

        var remaining = new SortedSet<string>(entityIds, StringComparer.Ordinal);
        var blocks = new List<RoundPlacementBlock>();
        var soughtPlace = firstFreePlace;

        while (remaining.Count > 0)
        {
            if (remaining.Count == 1)
            {
                var entityId = remaining.Single();
                blocks.Add(new RoundPlacementBlock([entityId], "place_or_better_remaining_single_entity", $"Only {entityId} remains from the place-sum tie."));
                remaining.Remove(entityId);
                continue;
            }

            var scores = remaining
                .Select(entityId => PlaceOrBetterScore(rowsByEntity[entityId], soughtPlace))
                .OrderBy(score => score.EntityId, StringComparer.Ordinal)
                .ToArray();
            var maxCount = scores.Max(score => score.CountLe);

            if (maxCount == 0)
            {
                var fallbackBlock = ResolveFallbackTie(remaining.ToArray(), soughtPlace, rawGroups, audit)[0];
                blocks.Add(fallbackBlock);
                foreach (var entityId in fallbackBlock.EntityIds)
                {
                    remaining.Remove(entityId);
                }

                soughtPlace += fallbackBlock.EntityIds.Count;
                continue;
            }

            var bestByCount = scores.Where(score => score.CountLe == maxCount).ToArray();
            var minSum = bestByCount.Min(score => score.SumLe);
            var bestByCountAndSum = bestByCount
                .Where(score => score.SumLe == minSum)
                .Select(score => score.EntityId)
                .Order(StringComparer.Ordinal)
                .ToArray();

            if (bestByCountAndSum.Length == 1)
            {
                var entityId = bestByCountAndSum[0];
                var rule = bestByCount.Length == 1 ? "place_or_better_count" : "place_or_better_sum";
                blocks.Add(new RoundPlacementBlock(
                    [entityId],
                    rule,
                    $"For place {soughtPlace}: count {maxCount}, sum {minSum}."));
                remaining.Remove(entityId);
                soughtPlace++;
                continue;
            }

            audit.Add(new DecisionStep(
                "round",
                "place_or_better_unresolved",
                bestByCountAndSum,
                soughtPlace,
                $"Equal count {maxCount} and sum {minSum}; applying configured fallback tie break."));

            var resolvedBlock = ResolveFallbackTie(bestByCountAndSum, soughtPlace, rawGroups, audit)[0];
            blocks.Add(resolvedBlock);
            foreach (var entityId in resolvedBlock.EntityIds)
            {
                remaining.Remove(entityId);
            }

            soughtPlace += resolvedBlock.EntityIds.Count;
        }

        return blocks;
    }

    private IReadOnlyList<RoundPlacementBlock> ResolveFallbackTie(
        IReadOnlyList<string> entityIds,
        int soughtPlace,
        IReadOnlyList<DanceMarks>? rawGroups,
        List<DecisionStep> audit)
    {
        if (_settings.UsesTieBreak("raw_mark_threshold_columns"))
        {
            return [ResolveRawMarkThresholdTopBlock(entityIds, soughtPlace, rawGroups, audit)];
        }

        if (_settings.UsesTieBreak("shared_average_place"))
        {
            return [new RoundPlacementBlock(entityIds.Order(StringComparer.Ordinal).ToArray(), "shared_average_place", "Configured tie breaks did not split the entities.")];
        }

        throw new InvalidOperationException("The aggregate placement rule requires a configured fallback tie break.");
    }

    private RoundPlacementBlock ResolveRawMarkThresholdTopBlock(
        IReadOnlyList<string> entityIds,
        int soughtPlace,
        IReadOnlyList<DanceMarks>? rawGroups,
        List<DecisionStep> audit)
    {
        if (rawGroups is null)
        {
            throw new InvalidOperationException("The raw mark threshold tie break requires the original adjudicator marks across all groups.");
        }

        var valuesByEntity = FlattenRawMarks(entityIds, rawGroups);
        var valueCounts = valuesByEntity.Values.Select(values => values.Count).Distinct().ToArray();
        if (valueCounts.Length != 1)
        {
            throw new ArgumentException("The raw mark threshold tie break requires each tied entity to have the same number of raw marks.", nameof(rawGroups));
        }

        var threshold = (int)NumericExpressionEvaluator.Evaluate(
            _settings.RawMarkThreshold,
            new Dictionary<string, decimal>(StringComparer.Ordinal)
            {
                ["mark_count"] = valueCounts[0],
                ["judge_count"] = valueCounts[0],
                ["entity_count"] = entityIds.Count,
                ["sought_place"] = soughtPlace
            });
        var maxColumn = (int)valuesByEntity.Values.SelectMany(values => values).Max();
        var columnResult = ThresholdColumnRanking.RankNextCandidateBlocks(
            valuesByEntity,
            entityIds,
            soughtPlace,
            maxColumn,
            threshold,
            "round:raw_mark_threshold",
            audit);

        var topBlock = columnResult.Blocks[0];
        var rule = topBlock.IsShared ? "raw_mark_threshold_shared_average_place" : "raw_mark_threshold";
        return new RoundPlacementBlock(
            topBlock.EntityIds,
            rule,
            $"Raw mark threshold over {valueCounts[0]} marks, threshold {threshold}, column {topBlock.PlaceColumn}, count {topBlock.CountLe}, sum {topBlock.SumLe}.");
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<decimal>> FlattenRawMarks(
        IReadOnlyList<string> entityIds,
        IReadOnlyList<DanceMarks> rawGroups)
    {
        var valuesByEntity = entityIds.ToDictionary(
            entityId => entityId,
            _ => new List<decimal>(),
            StringComparer.Ordinal);

        foreach (var group in rawGroups)
        {
            var entitiesById = group.Entities.ToDictionary(entity => entity.EntityId, StringComparer.Ordinal);
            foreach (var entityId in entityIds)
            {
                if (!entitiesById.TryGetValue(entityId, out var entity))
                {
                    throw new ArgumentException($"Raw group '{group.DanceId}' does not contain entity '{entityId}'.", nameof(rawGroups));
                }

                valuesByEntity[entityId].AddRange(entity.PlacesByJudge
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => (decimal)pair.Value));
            }
        }

        return valuesByEntity.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<decimal>)pair.Value.ToArray(),
            StringComparer.Ordinal);
    }

    private static RoundScore PlaceOrBetterScore(EntityDancePlacements row, int soughtPlace)
    {
        var included = row.PlacesByDance.Values.Where(place => place <= soughtPlace).ToArray();
        return new RoundScore(row.EntityId, included.Length, included.Sum());
    }

    private void ValidateAggregation()
    {
        if (!StringComparer.Ordinal.Equals(_settings.Aggregation, "sum(group_places)"))
        {
            throw new InvalidOperationException($"Unsupported aggregate placement expression '{_settings.Aggregation}'.");
        }
    }

    private static void ValidateRows(
        IReadOnlyList<EntityDancePlacements> rows,
        IReadOnlyList<string>? expectedGroupIds)
    {
        if (rows.Count == 0)
        {
            throw new ArgumentException("At least one placement row is required.", nameof(rows));
        }

        var duplicateEntity = rows
            .GroupBy(row => row.EntityId, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicateEntity is not null)
        {
            throw new ArgumentException($"Duplicate entity '{duplicateEntity.Key}'.", nameof(rows));
        }

        var expected = expectedGroupIds?.Order(StringComparer.Ordinal).ToArray()
            ?? rows[0].PlacesByDance.Keys.Order(StringComparer.Ordinal).ToArray();

        foreach (var row in rows)
        {
            var actual = row.PlacesByDance.Keys.Order(StringComparer.Ordinal).ToArray();
            if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
            {
                throw new ArgumentException($"Entity '{row.EntityId}' has inconsistent group places.", nameof(rows));
            }
        }
    }

    private sealed record RoundPlacementBlock(
        IReadOnlyList<string> EntityIds,
        string Rule,
        string Detail);

    private sealed record RoundScore(string EntityId, int CountLe, decimal SumLe);
}
