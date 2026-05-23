using TAS.TRL.Engine.Trl;

namespace TAS.TRL.Engine.Scoring;

internal sealed record CriterionRoundSettings(
    IReadOnlyList<CriterionDefinition> Criteria,
    ScoreScaleDefinition ScoreScale,
    IReadOnlyList<string> SelectionRoundKinds,
    string SelectionTarget,
    string SelectionThreshold,
    string DerivedPlacement,
    string PlacementEvaluation,
    string TieBreak,
    string TieBreakAdjudicatorGroup)
{
    public static CriterionRoundSettings FromStep(RuleStep step)
    {
        return new CriterionRoundSettings(
            step.GetRequired<IReadOnlyList<CriterionDefinition>>("criteria"),
            step.GetRequired<ScoreScaleDefinition>("scoreScale"),
            step.GetRequired<IReadOnlyList<string>>("selectionRoundKinds"),
            step.GetRequired<string>("selectionTarget"),
            step.GetRequired<string>("selectionThreshold"),
            step.GetRequired<string>("derivedPlacement"),
            step.GetRequired<string>("placementEvaluation"),
            step.GetRequired<string>("tieBreak"),
            step.GetRequired<string>("tieBreakAdjudicatorGroup"));
    }
}

internal sealed record CriterionDefinition
{
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public int Number { get; init; }

    public string AdjudicatorGroup { get; init; } = "";
}

internal sealed record ScoreScaleDefinition
{
    public int Min { get; init; }

    public int Max { get; init; }

    public bool HigherIsBetter { get; init; } = true;
}
