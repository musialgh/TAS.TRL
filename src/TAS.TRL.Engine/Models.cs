namespace TAS.TRL.Engine;

public sealed record CompetitionInput(IReadOnlyList<DanceMarks> Dances);

public sealed record CompetitionResult(
    IReadOnlyList<DanceResult> DanceResults,
    RoundResult RoundResult);

public sealed record DanceMarks(
    string DanceId,
    IReadOnlyList<EntityMarks> Entities);

public sealed record EntityMarks(
    string EntityId,
    IReadOnlyDictionary<string, int> PlacesByJudge);

public sealed record ThresholdMetric(
    int PlaceColumn,
    int CountLe,
    decimal SumLe,
    int Threshold)
{
    public bool MeetsThreshold => CountLe >= Threshold;
}

public sealed record DecisionStep(
    string Scope,
    string Rule,
    IReadOnlyList<string> Entities,
    int? PlaceColumn = null,
    string? Detail = null);

public sealed record DancePlacement(
    string EntityId,
    decimal Place,
    IReadOnlyList<ThresholdMetric> ThresholdsByPlace,
    IReadOnlyList<DecisionStep> Decisions);

public sealed record DanceResult(
    string DanceId,
    int JudgeCount,
    int Threshold,
    IReadOnlyList<DancePlacement> Placements,
    IReadOnlyList<DecisionStep> Audit)
{
    public IReadOnlyDictionary<string, decimal> PlacesByEntity =>
        Placements.ToDictionary(placement => placement.EntityId, placement => placement.Place, StringComparer.Ordinal);
}

public sealed record EntityDancePlacements(
    string EntityId,
    IReadOnlyDictionary<string, decimal> PlacesByDance);

public sealed record RoundPlacement(
    string EntityId,
    decimal Place,
    decimal PlaceSum,
    IReadOnlyDictionary<string, decimal> PlacesByDance,
    IReadOnlyList<DecisionStep> Decisions);

public sealed record RoundResult(
    IReadOnlyList<RoundPlacement> Placements,
    IReadOnlyList<DecisionStep> Audit)
{
    public IReadOnlyDictionary<string, decimal> PlacesByEntity =>
        Placements.ToDictionary(placement => placement.EntityId, placement => placement.Place, StringComparer.Ordinal);
}
