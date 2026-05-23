using TAS.TRL.Engine.Ranking;
using TAS.TRL.Engine.Scoring;

namespace TAS.TRL.Engine.Trl;

public sealed class TrlRuleEngine
{
    private readonly RuleSet _ruleSet;

    public TrlRuleEngine(RuleSet ruleSet)
    {
        var validation = new RuleSetValidator().ValidateDetailed(ruleSet);
        if (!validation.IsValid)
        {
            throw new ArgumentException("Invalid rule set: " + string.Join(" ", validation.Issues), nameof(ruleSet));
        }

        _ruleSet = ruleSet;
    }

    public RuleSet RuleSet => _ruleSet;

    public static bool IsSupportedOperation(string op)
    {
        return RuleOperationSchemas.IsSupported(op);
    }

    public static TrlRuleEngine FromJson(string json)
    {
        return new TrlRuleEngine(TrlRuleSetJson.Parse(json));
    }

    public static TrlRuleEngine FromFile(string path)
    {
        return new TrlRuleEngine(TrlRuleSetJson.ParseFile(path));
    }

    public TResult Execute<TInput, TResult>(string workflowId, TInput input)
        where TInput : notnull
    {
        if (!_ruleSet.Workflows.TryGetValue(workflowId, out var workflow))
        {
            throw new ArgumentException($"Workflow '{workflowId}' was not found.", nameof(workflowId));
        }

        var context = new RuleExecutionContext(input);
        foreach (var step in workflow.Steps)
        {
            context.Set(step.Id, ExecuteStep(step, context));
        }

        var outputId = string.IsNullOrWhiteSpace(workflow.Output)
            ? workflow.Steps.Last().Id
            : workflow.Output;
        return context.Get<TResult>(outputId);
    }

    private static object ExecuteStep(RuleStep step, RuleExecutionContext context)
    {
        return step.Op switch
        {
            "group.rankByThresholdColumns" => RankGroup(step, context),
            "group.rankAllByThresholdColumns" => RankGroups(step, context),
            "aggregate.rankPlacements" => RankAggregatePlacements(step, context),
            "aggregate.rankFromGroupResults" => RankAggregateFromGroupResults(step, context),
            "compose.competitionResult" => ComposeCompetitionResult(step, context),
            "criteria.evaluateRound" => EvaluateCriteriaRound(step, context),
            _ => throw new InvalidOperationException($"Unsupported rule operation '{step.Op}'.")
        };
    }

    private static DanceResult RankGroup(RuleStep step, RuleExecutionContext context)
    {
        var thresholdExpression = GetThresholdExpression(step);
        return new GroupPlacementEvaluator(thresholdExpression).Evaluate(context.Input<DanceMarks>());
    }

    private static IReadOnlyList<DanceResult> RankGroups(RuleStep step, RuleExecutionContext context)
    {
        var thresholdExpression = GetThresholdExpression(step);
        return context.Input<CompetitionInput>().Dances
            .Select(dance => new GroupPlacementEvaluator(thresholdExpression).Evaluate(dance))
            .ToArray();
    }

    private static RoundResult RankAggregatePlacements(RuleStep step, RuleExecutionContext context)
    {
        return new AggregatePlacementEvaluator(AggregatePlacementSettings.FromStep(step))
            .EvaluatePlacements(context.Input<IReadOnlyList<EntityDancePlacements>>());
    }

    private static RoundResult RankAggregateFromGroupResults(RuleStep step, RuleExecutionContext context)
    {
        return new AggregatePlacementEvaluator(AggregatePlacementSettings.FromStep(step)).Evaluate(
            context.Get<IReadOnlyList<DanceResult>>("danceResults"),
            context.Input<CompetitionInput>().Dances);
    }

    private static CompetitionResult ComposeCompetitionResult(RuleStep step, RuleExecutionContext context)
    {
        var danceResultsId = step.TryGet<string>("danceResults", out var configuredDanceResultsId)
            ? configuredDanceResultsId!
            : "danceResults";
        var roundResultId = step.TryGet<string>("roundResult", out var configuredRoundResultId)
            ? configuredRoundResultId!
            : "roundResult";

        return new CompetitionResult(
            context.Get<IReadOnlyList<DanceResult>>(danceResultsId),
            context.Get<RoundResult>(roundResultId));
    }

    private static CriterionRoundResult EvaluateCriteriaRound(RuleStep step, RuleExecutionContext context)
    {
        return new CriterionRoundEvaluator(CriterionRoundSettings.FromStep(step)).Evaluate(context.Input<CriterionRoundInput>());
    }

    private static string GetThresholdExpression(RuleStep step)
    {
        return step.TryGet<string>("threshold", out var thresholdExpression)
            ? thresholdExpression!
            : "floor(mark_count / 2) + 1";
    }

    private sealed class RuleExecutionContext
    {
        private readonly object _input;
        private readonly Dictionary<string, object> _outputs = new(StringComparer.Ordinal);

        public RuleExecutionContext(object input)
        {
            _input = input;
        }

        public T Input<T>()
        {
            if (_input is not T typed)
            {
                throw new InvalidOperationException($"Workflow input must be {typeof(T).Name}, actual {_input.GetType().Name}.");
            }

            return typed;
        }

        public void Set(string id, object value)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new InvalidOperationException("Rule step id is required.");
            }

            _outputs[id] = value;
        }

        public T Get<T>(string id)
        {
            if (!_outputs.TryGetValue(id, out var value))
            {
                throw new InvalidOperationException($"Rule step output '{id}' was not found.");
            }

            if (value is not T typed)
            {
                throw new InvalidOperationException($"Rule step output '{id}' must be {typeof(T).Name}, actual {value.GetType().Name}.");
            }

            return typed;
        }
    }
}
