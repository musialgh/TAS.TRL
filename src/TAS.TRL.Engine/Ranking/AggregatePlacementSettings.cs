using TAS.TRL.Engine.Trl;

namespace TAS.TRL.Engine.Ranking;

internal sealed record AggregatePlacementSettings(
    string Aggregation,
    IReadOnlyList<string> TieBreaks,
    string RawMarkThreshold)
{
    public static AggregatePlacementSettings FromStep(RuleStep step)
    {
        return new AggregatePlacementSettings(
            step.TryGet<string>("aggregation", out var aggregation) ? aggregation! : "sum(group_places)",
            step.TryGet<IReadOnlyList<string>>("tieBreaks", out var tieBreaks) ? tieBreaks! : Array.Empty<string>(),
            step.TryGet<string>("rawMarkThreshold", out var rawMarkThreshold) ? rawMarkThreshold! : "floor(mark_count / 2) + 1");
    }

    public bool UsesTieBreak(string tieBreak)
    {
        return TieBreaks.Contains(tieBreak, StringComparer.Ordinal);
    }
}
