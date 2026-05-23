using TAS.TRL.Engine.Ranking;
using TAS.TRL.Engine.Trl;

namespace TAS.TRL.Engine.Scoring;

internal sealed class CriterionRoundEvaluator
{
    private readonly CriterionRoundSettings _settings;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _criteriaByGroup;

    public CriterionRoundEvaluator(CriterionRoundSettings settings)
    {
        _settings = settings;
        _criteriaByGroup = settings.Criteria
            .GroupBy(criterion => criterion.AdjudicatorGroup, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .OrderBy(criterion => criterion.Number)
                    .Select(criterion => criterion.Id)
                    .ToArray(),
                StringComparer.Ordinal);
    }

    public CriterionRoundResult Evaluate(CriterionRoundInput input)
    {
        ValidateInput(input);

        var audit = new List<DecisionStep>();
        var entityCount = input.Adjudicators[0].Scores.Count;
        var markCount = input.Adjudicators.Count;
        var variables = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["entity_count"] = entityCount,
            ["mark_count"] = markCount,
            ["judge_count"] = markCount
        };
        var selectionTarget = IsSelectionRound(input.Kind)
            ? (int)NumericExpressionEvaluator.Evaluate(_settings.SelectionTarget, variables)
            : (int?)null;
        var threshold = (int)NumericExpressionEvaluator.Evaluate(_settings.SelectionThreshold, variables);
        var marks = DeriveAdjudicatorMarks(input, selectionTarget, audit);

        return IsSelectionRound(input.Kind)
            ? EvaluateSelectionRound(input, threshold, selectionTarget!.Value, marks, audit)
            : EvaluatePlacementRound(input, threshold, marks, audit);
    }

    private CriterionRoundResult EvaluateSelectionRound(
        CriterionRoundInput input,
        int threshold,
        int selectionTarget,
        IReadOnlyList<AdjudicatorMark> marks,
        List<DecisionStep> audit)
    {
        var results = marks
            .GroupBy(mark => mark.EntityId, StringComparer.Ordinal)
            .Select(group =>
            {
                var entityMarks = group.OrderBy(mark => mark.AdjudicatorId, StringComparer.Ordinal).ToArray();
                var markCount = entityMarks.Count(mark => mark.IsSelected);
                return new SelectionEntityResult(
                    group.Key,
                    markCount,
                    markCount >= threshold,
                    entityMarks);
            })
            .OrderByDescending(result => result.SelectionMarkCount)
            .ThenBy(result => result.EntityId, StringComparer.Ordinal)
            .ToArray();

        foreach (var result in results)
        {
            audit.Add(new DecisionStep(
                $"criterion-round:{input.RoundId}",
                "selection_sum",
                [result.EntityId],
                Detail: $"Selection marks {result.SelectionMarkCount}, threshold {threshold}, selected by threshold {result.MeetsSelectionThreshold}."));
        }

        return new CriterionRoundResult(
            input.RoundId,
            input.Kind,
            input.Adjudicators.Count,
            threshold,
            selectionTarget,
            marks,
            results,
            Array.Empty<PlacementEntityResult>(),
            audit);
    }

    private CriterionRoundResult EvaluatePlacementRound(
        CriterionRoundInput input,
        int threshold,
        IReadOnlyList<AdjudicatorMark> marks,
        List<DecisionStep> audit)
    {
        var entityIds = marks
            .Select(mark => mark.EntityId)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var maxPlace = entityIds.Length;
        var valuesByEntity = entityIds.ToDictionary(
            entityId => entityId,
            entityId => (IReadOnlyList<decimal>)marks
                .Where(mark => StringComparer.Ordinal.Equals(mark.EntityId, entityId))
                .OrderBy(mark => mark.AdjudicatorId, StringComparer.Ordinal)
                .Select(mark => (decimal)mark.Place)
                .ToArray(),
            StringComparer.Ordinal);
        var tieBreakValuesByEntity = entityIds.ToDictionary(
            entityId => entityId,
            entityId => marks
                .Where(mark =>
                    StringComparer.Ordinal.Equals(mark.EntityId, entityId)
                    && StringComparer.Ordinal.Equals(mark.Group, _settings.TieBreakAdjudicatorGroup))
                .OrderBy(mark => mark.AdjudicatorId, StringComparer.Ordinal)
                .Select(mark => mark.Place)
                .ToArray(),
            StringComparer.Ordinal);
        var tieBreakPlaceSums = tieBreakValuesByEntity.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Sum(),
            StringComparer.Ordinal);
        var metricsByEntity = entityIds.ToDictionary(
            entityId => entityId,
            entityId => Enumerable
                .Range(1, maxPlace)
                .Select(placeColumn => ThresholdColumnRanking.Metric(valuesByEntity, entityId, placeColumn, threshold))
                .ToArray(),
            StringComparer.Ordinal);

        var unplaced = new SortedSet<string>(entityIds, StringComparer.Ordinal);
        var assignedPlaces = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var decisionsByEntity = entityIds.ToDictionary(
            entityId => entityId,
            _ => new List<DecisionStep>(),
            StringComparer.Ordinal);
        var nextFreePlace = input.FirstPlace;
        var currentPlaceColumn = 1;

        while (unplaced.Count > 0)
        {
            var columnResult = ThresholdColumnRanking.RankNextCandidateBlocks(
                valuesByEntity,
                unplaced,
                currentPlaceColumn,
                maxPlace,
                threshold,
                $"criterion-round:{input.RoundId}",
                audit);

            foreach (var thresholdBlock in columnResult.Blocks)
            {
                var assignmentBlocks = thresholdBlock.IsShared && thresholdBlock.EntityIds.Count > 1
                    ? ResolveConfiguredTie(thresholdBlock.EntityIds, tieBreakPlaceSums, audit, input.RoundId, thresholdBlock.PlaceColumn)
                    : [new PlacementAssignmentBlock(thresholdBlock.EntityIds, "threshold_column_ranking", $"Column {thresholdBlock.PlaceColumn}, count {thresholdBlock.CountLe}, sum {thresholdBlock.SumLe}.")];

                foreach (var block in assignmentBlocks)
                {
                    var place = PlacementMath.AveragePlace(nextFreePlace, block.EntityIds.Count);
                    var decision = new DecisionStep(
                        $"criterion-round:{input.RoundId}",
                        block.Rule,
                        block.EntityIds,
                        thresholdBlock.PlaceColumn,
                        $"{block.Detail} Assigned place {place}.");

                    audit.Add(decision);
                    foreach (var entityId in block.EntityIds)
                    {
                        assignedPlaces.Add(entityId, place);
                        unplaced.Remove(entityId);
                        decisionsByEntity[entityId].Add(decision);
                    }

                    nextFreePlace += block.EntityIds.Count;
                }
            }

            currentPlaceColumn = columnResult.BaseColumn + 1;
        }

        var placementResults = assignedPlaces
            .OrderBy(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new PlacementEntityResult(
                pair.Key,
                pair.Value,
                tieBreakPlaceSums[pair.Key],
                metricsByEntity[pair.Key],
                marks
                    .Where(mark => StringComparer.Ordinal.Equals(mark.EntityId, pair.Key))
                    .OrderBy(mark => mark.AdjudicatorId, StringComparer.Ordinal)
                    .ToArray(),
                decisionsByEntity[pair.Key]))
            .ToArray();

        return new CriterionRoundResult(
            input.RoundId,
            input.Kind,
            input.Adjudicators.Count,
            threshold,
            null,
            marks,
            Array.Empty<SelectionEntityResult>(),
            placementResults,
            audit);
    }

    private IReadOnlyList<PlacementAssignmentBlock> ResolveConfiguredTie(
        IReadOnlyList<string> entityIds,
        IReadOnlyDictionary<string, int> tieBreakPlaceSums,
        List<DecisionStep> audit,
        string roundId,
        int placeColumn)
    {
        if (!StringComparer.Ordinal.Equals(_settings.TieBreak, "group_placement_sum"))
        {
            return [new PlacementAssignmentBlock(entityIds.Order(StringComparer.Ordinal).ToArray(), "shared_average_place", "Configured tie break leaves the place shared.")];
        }

        audit.Add(new DecisionStep(
            $"criterion-round:{roundId}",
            "group_placement_sum_tie_break",
            entityIds,
            placeColumn,
            $"Threshold column ranking remained tied; comparing placements from adjudicator group '{_settings.TieBreakAdjudicatorGroup}'."));

        return entityIds
            .GroupBy(entityId => tieBreakPlaceSums[entityId])
            .OrderBy(group => group.Key)
            .ThenBy(group => group.Order(StringComparer.Ordinal).First(), StringComparer.Ordinal)
            .Select(group =>
            {
                var ordered = group.Order(StringComparer.Ordinal).ToArray();
                var isShared = ordered.Length > 1;
                return new PlacementAssignmentBlock(
                    ordered,
                    isShared ? "group_placement_sum_tie_unresolved" : "group_placement_sum",
                    $"Configured adjudicator group place sum {group.Key}.");
            })
            .ToArray();
    }

    private IReadOnlyList<AdjudicatorMark> DeriveAdjudicatorMarks(
        CriterionRoundInput input,
        int? selectionTarget,
        List<DecisionStep> audit)
    {
        var marks = new List<AdjudicatorMark>();

        foreach (var sheet in input.Adjudicators.OrderBy(sheet => sheet.AdjudicatorId, StringComparer.Ordinal))
        {
            var totals = sheet.Scores
                .Select(score => new
                {
                    score.EntityId,
                    Total = score.PointsByCriterion.Values.Sum()
                });
            var orderedTotals = (_settings.ScoreScale.HigherIsBetter
                    ? totals.OrderByDescending(score => score.Total)
                    : totals.OrderBy(score => score.Total))
                .ThenBy(score => score.EntityId, StringComparer.Ordinal)
                .ToArray();

            var duplicateTotal = orderedTotals
                .GroupBy(score => score.Total)
                .FirstOrDefault(group => group.Count() > 1);

            if (duplicateTotal is not null)
            {
                throw new ArgumentException($"Adjudicator '{sheet.AdjudicatorId}' has tied point totals. A unique derived placement is required.");
            }

            for (var index = 0; index < orderedTotals.Length; index++)
            {
                var place = index + 1;
                marks.Add(new AdjudicatorMark(
                    sheet.AdjudicatorId,
                    sheet.Group,
                    orderedTotals[index].EntityId,
                    orderedTotals[index].Total,
                    place,
                    selectionTarget is not null && place <= selectionTarget.Value));
            }

            audit.Add(new DecisionStep(
                $"criterion-round:{input.RoundId}",
                "rank_sum_criteria_points",
                orderedTotals.Select(score => score.EntityId).ToArray(),
                Detail: $"Adjudicator {sheet.AdjudicatorId} derived placements from total criterion points."));
        }

        return marks;
    }

    private void ValidateInput(CriterionRoundInput input)
    {
        if (string.IsNullOrWhiteSpace(input.RoundId))
        {
            throw new ArgumentException("Round id is required.", nameof(input));
        }

        if (string.IsNullOrWhiteSpace(input.Kind))
        {
            throw new ArgumentException("Round kind is required.", nameof(input));
        }

        if (input.Adjudicators.Count == 0)
        {
            throw new ArgumentException("At least one adjudicator sheet is required.", nameof(input));
        }

        if (!_criteriaByGroup.ContainsKey(_settings.TieBreakAdjudicatorGroup))
        {
            throw new ArgumentException($"No criteria are configured for tie-break adjudicator group '{_settings.TieBreakAdjudicatorGroup}'.", nameof(input));
        }

        var duplicateAdjudicator = input.Adjudicators
            .GroupBy(sheet => sheet.AdjudicatorId, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicateAdjudicator is not null)
        {
            throw new ArgumentException($"Duplicate adjudicator '{duplicateAdjudicator.Key}'.", nameof(input));
        }

        var expectedEntityIds = input.Adjudicators[0].Scores
            .Select(score => score.EntityId)
            .Order(StringComparer.Ordinal)
            .ToArray();

        if (expectedEntityIds.Length == 0)
        {
            throw new ArgumentException("At least one score is required.", nameof(input));
        }

        foreach (var sheet in input.Adjudicators)
        {
            if (!_criteriaByGroup.TryGetValue(sheet.Group, out var expectedCriteria))
            {
                throw new ArgumentException($"No criteria are configured for adjudicator group '{sheet.Group}'.", nameof(input));
            }

            var actualEntityIds = sheet.Scores
                .Select(score => score.EntityId)
                .Order(StringComparer.Ordinal)
                .ToArray();

            if (!expectedEntityIds.SequenceEqual(actualEntityIds, StringComparer.Ordinal))
            {
                throw new ArgumentException($"Adjudicator '{sheet.AdjudicatorId}' has inconsistent scores.", nameof(input));
            }

            foreach (var score in sheet.Scores)
            {
                var actualCriteria = score.PointsByCriterion.Keys.Order(StringComparer.Ordinal).ToArray();
                var sortedExpectedCriteria = expectedCriteria.Order(StringComparer.Ordinal).ToArray();
                if (!sortedExpectedCriteria.SequenceEqual(actualCriteria, StringComparer.Ordinal))
                {
                    throw new ArgumentException($"Adjudicator '{sheet.AdjudicatorId}' has invalid criteria for entity '{score.EntityId}'.", nameof(input));
                }

                foreach (var (criterion, points) in score.PointsByCriterion)
                {
                    if (points < _settings.ScoreScale.Min || points > _settings.ScoreScale.Max)
                    {
                        throw new ArgumentException($"Points for criterion '{criterion}' must be between {_settings.ScoreScale.Min} and {_settings.ScoreScale.Max}.", nameof(input));
                    }
                }
            }
        }
    }

    private bool IsSelectionRound(string kind)
    {
        return _settings.SelectionRoundKinds.Contains(kind, StringComparer.Ordinal);
    }

    private sealed record PlacementAssignmentBlock(
        IReadOnlyList<string> EntityIds,
        string Rule,
        string Detail);
}
