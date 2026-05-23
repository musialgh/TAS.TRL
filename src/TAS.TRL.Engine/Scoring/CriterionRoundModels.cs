namespace TAS.TRL.Engine.Scoring;

public sealed record CriterionRoundInput(
    string RoundId,
    string Kind,
    IReadOnlyList<AdjudicatorSheet> Adjudicators)
{
    public int FirstPlace { get; init; } = 1;
}

public sealed record AdjudicatorSheet(
    string AdjudicatorId,
    string Group,
    IReadOnlyList<CriterionScore> Scores);

public sealed record CriterionScore(
    string EntityId,
    IReadOnlyDictionary<string, int> PointsByCriterion);

public sealed record AdjudicatorMark(
    string AdjudicatorId,
    string Group,
    string EntityId,
    int TotalPoints,
    int Place,
    bool IsSelected);

public sealed record SelectionEntityResult(
    string EntityId,
    int SelectionMarkCount,
    bool MeetsSelectionThreshold,
    IReadOnlyList<AdjudicatorMark> Marks);

public sealed record PlacementEntityResult(
    string EntityId,
    decimal Place,
    int TieBreakPlaceSum,
    IReadOnlyList<ThresholdMetric> ThresholdsByPlace,
    IReadOnlyList<AdjudicatorMark> Marks,
    IReadOnlyList<DecisionStep> Decisions);

public sealed record CriterionRoundResult(
    string RoundId,
    string Kind,
    int AdjudicatorCount,
    int Threshold,
    int? SelectionTarget,
    IReadOnlyList<AdjudicatorMark> DerivedMarks,
    IReadOnlyList<SelectionEntityResult> SelectionResults,
    IReadOnlyList<PlacementEntityResult> PlacementResults,
    IReadOnlyList<DecisionStep> Audit);
