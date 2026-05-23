using TAS.TRL.Engine.Trl;

namespace TAS.TRL.Engine.Ranking;

internal sealed class GroupPlacementEvaluator
{
    private readonly string _thresholdExpression;

    public GroupPlacementEvaluator(string thresholdExpression)
    {
        _thresholdExpression = thresholdExpression;
    }

    public DanceResult Evaluate(DanceMarks dance)
    {
        GroupMarksValidator.Validate(dance);

        var judgeCount = dance.Entities[0].PlacesByJudge.Count;
        var threshold = (int)NumericExpressionEvaluator.Evaluate(
            _thresholdExpression,
            new Dictionary<string, decimal>(StringComparer.Ordinal)
            {
                ["mark_count"] = judgeCount,
                ["judge_count"] = judgeCount
            });
        var maxPlace = dance.Entities.Count;
        var audit = new List<DecisionStep>();
        var valuesByEntity = dance.Entities.ToDictionary(
            entity => entity.EntityId,
            entity => (IReadOnlyList<decimal>)entity.PlacesByJudge
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => (decimal)pair.Value)
                .ToArray(),
            StringComparer.Ordinal);

        var metricsByEntity = valuesByEntity.Keys.ToDictionary(
            entityId => entityId,
            entityId => Enumerable
                .Range(1, maxPlace)
                .Select(placeColumn => ThresholdColumnRanking.Metric(valuesByEntity, entityId, placeColumn, threshold))
                .ToArray(),
            StringComparer.Ordinal);

        var unplaced = new SortedSet<string>(valuesByEntity.Keys, StringComparer.Ordinal);
        var placesByEntity = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var currentPlaceColumn = 1;
        var nextFreePlace = 1;

        while (unplaced.Count > 0)
        {
            var result = ThresholdColumnRanking.RankNextCandidateBlocks(
                valuesByEntity,
                unplaced,
                currentPlaceColumn,
                maxPlace,
                threshold,
                $"group:{dance.DanceId}",
                audit);

            foreach (var block in result.Blocks)
            {
                var assignedPlace = PlacementMath.AveragePlace(nextFreePlace, block.EntityIds.Count);
                foreach (var entityId in block.EntityIds)
                {
                    placesByEntity.Add(entityId, assignedPlace);
                    unplaced.Remove(entityId);
                }

                audit.Add(new DecisionStep(
                    $"group:{dance.DanceId}",
                    block.IsShared ? "assign_shared_average_place" : "assign_place",
                    block.EntityIds,
                    block.PlaceColumn,
                    $"Assigned place {assignedPlace}."));

                nextFreePlace += block.EntityIds.Count;
            }

            currentPlaceColumn = result.BaseColumn + 1;
        }

        var placements = placesByEntity
            .OrderBy(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new DancePlacement(
                pair.Key,
                pair.Value,
                metricsByEntity[pair.Key],
                audit.Where(step => step.Entities.Contains(pair.Key, StringComparer.Ordinal)).ToArray()))
            .ToArray();

        return new DanceResult(dance.DanceId, judgeCount, threshold, placements, audit);
    }
}
