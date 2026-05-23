namespace TAS.TRL.Engine.Trl;

public sealed class RuleSetValidator
{
    public IReadOnlyList<string> Validate(RuleSet ruleSet)
    {
        return ValidateDetailed(ruleSet).Issues;
    }

    public RuleSetValidationResult ValidateDetailed(
        RuleSet ruleSet,
        string? expectedChecksum = null)
    {
        var issues = new List<string>();
        var checksum = string.IsNullOrWhiteSpace(ruleSet.Checksum.Value)
            ? TrlChecksumCalculator.Compute(ruleSet)
            : ruleSet.Checksum;

        if (string.IsNullOrWhiteSpace(ruleSet.TrlVersion))
        {
            issues.Add("trlVersion is required.");
        }

        if (string.IsNullOrWhiteSpace(ruleSet.Id))
        {
            issues.Add("id is required.");
        }

        if (ruleSet.Workflows.Count == 0)
        {
            issues.Add("At least one workflow is required.");
        }

        foreach (var (workflowId, workflow) in ruleSet.Workflows)
        {
            if (string.IsNullOrWhiteSpace(workflowId))
            {
                issues.Add("Workflow id is required.");
            }

            if (workflow.Steps.Count == 0)
            {
                issues.Add($"Workflow '{workflowId}' must contain at least one step.");
            }

            var duplicateStep = workflow.Steps
                .Where(step => !string.IsNullOrWhiteSpace(step.Id))
                .GroupBy(step => step.Id, StringComparer.Ordinal)
                .FirstOrDefault(group => group.Count() > 1);
            if (duplicateStep is not null)
            {
                issues.Add($"Workflow '{workflowId}' contains duplicate step id '{duplicateStep.Key}'.");
            }

            foreach (var step in workflow.Steps)
            {
                ValidateStep(workflowId, step, issues);
            }
        }

        var effectiveExpectedChecksum = !string.IsNullOrWhiteSpace(expectedChecksum)
            ? expectedChecksum
            : ruleSet.ExpectedChecksum;
        if (!string.IsNullOrWhiteSpace(effectiveExpectedChecksum)
            && !StringComparer.OrdinalIgnoreCase.Equals(effectiveExpectedChecksum, checksum.Value))
        {
            issues.Add($"Rule checksum mismatch. Expected '{effectiveExpectedChecksum}', actual '{checksum.Value}'.");
        }

        return new RuleSetValidationResult(issues, checksum);
    }

    private static void ValidateStep(string workflowId, RuleStep step, List<string> issues)
    {
        if (string.IsNullOrWhiteSpace(step.Id))
        {
            issues.Add($"Workflow '{workflowId}' contains a step without id.");
        }

        if (string.IsNullOrWhiteSpace(step.Op))
        {
            issues.Add($"Workflow '{workflowId}' step '{step.Id}' must define op.");
            return;
        }

        if (!TrlRuleEngine.IsSupportedOperation(step.Op))
        {
            issues.Add($"Workflow '{workflowId}' step '{step.Id}' uses unsupported op '{step.Op}'.");
            return;
        }

        foreach (var schemaIssue in RuleOperationSchemas.Validate(step))
        {
            issues.Add($"Workflow '{workflowId}' step '{step.Id}': {schemaIssue}");
        }
    }
}

public sealed record RuleSetValidationResult(
    IReadOnlyList<string> Issues,
    TrlRuleChecksum Checksum)
{
    public bool IsValid => Issues.Count == 0;
}
