namespace TAS.TRL.Engine.Trl;

internal sealed record RuleOperationSchema(
    string Op,
    IReadOnlySet<string> RequiredArgs);

internal static class RuleOperationSchemas
{
    private static readonly IReadOnlyDictionary<string, RuleOperationSchema> Schemas =
        new[]
        {
            new RuleOperationSchema("group.rankByThresholdColumns", Required("threshold")),
            new RuleOperationSchema("group.rankAllByThresholdColumns", Required("threshold")),
            new RuleOperationSchema("aggregate.rankPlacements", Required("aggregation", "tieBreaks", "rawMarkThreshold")),
            new RuleOperationSchema("aggregate.rankFromGroupResults", Required("aggregation", "tieBreaks", "rawMarkThreshold")),
            new RuleOperationSchema("compose.competitionResult", Required("danceResults", "roundResult")),
            new RuleOperationSchema("criteria.evaluateRound", Required(
                "criteria",
                "scoreScale",
                "selectionRoundKinds",
                "selectionTarget",
                "selectionThreshold",
                "derivedPlacement",
                "placementEvaluation",
                "tieBreak",
                "tieBreakAdjudicatorGroup"))
        }.ToDictionary(schema => schema.Op, StringComparer.Ordinal);

    public static bool IsSupported(string op)
    {
        return Schemas.ContainsKey(op);
    }

    public static IReadOnlyList<string> Validate(RuleStep step)
    {
        if (!Schemas.TryGetValue(step.Op, out var schema))
        {
            return [$"Unsupported op '{step.Op}'."];
        }

        return schema.RequiredArgs
            .Where(arg => !step.Args.ContainsKey(arg))
            .Select(arg => $"Operation '{step.Op}' requires argument '{arg}'.")
            .ToArray();
    }

    private static IReadOnlySet<string> Required(params string[] args)
    {
        return new HashSet<string>(args, StringComparer.Ordinal);
    }
}
