using TAS.TRL.Engine;
using TAS.TRL.Engine.Trl;
using Xunit;

namespace TAS.TRL.Engine.Verification;

public sealed class RuleSetTests
{
    [Fact]
    public void SingleCoupleRuleSetValidates()
    {
        var ruleSet = TrlRuleSetJson.ParseFile(TestSupport.RulePath("dtv-single-couple-placement.tas.json"));
        var issues = new RuleSetValidator().Validate(ruleSet);

        Assert.Empty(issues);
        _ = new TrlRuleEngine(ruleSet);
    }

    [Fact]
    public void FormationRjsRuleSetValidates()
    {
        var ruleSet = TrlRuleSetJson.ParseFile(TestSupport.RulePath("dtv-formation-rjs.tas.json"));
        var issues = new RuleSetValidator().Validate(ruleSet);

        Assert.Empty(issues);
        _ = new TrlRuleEngine(ruleSet);
    }

    [Fact]
    public void RuleChecksumIsComputedFromResolvedRules()
    {
        var singleCoupleRuleSet = TrlRuleSetJson.ParseFile(TestSupport.RulePath("dtv-single-couple-placement.tas.json"));
        var formationRuleSet = TrlRuleSetJson.ParseFile(TestSupport.RulePath("dtv-formation-rjs.tas.json"));
        var singleValidation = new RuleSetValidator().ValidateDetailed(singleCoupleRuleSet);
        var formationValidation = new RuleSetValidator().ValidateDetailed(formationRuleSet);

        Assert.Empty(singleValidation.Issues);
        Assert.Empty(formationValidation.Issues);
        Assert.Equal("SHA-256", singleValidation.Checksum.Algorithm);
        Assert.Equal(71, singleValidation.Checksum.Value.Length);
        Assert.StartsWith("sha256:", singleValidation.Checksum.Value, StringComparison.Ordinal);
        Assert.Equal(singleCoupleRuleSet.Checksum.Value, singleValidation.Checksum.Value);
        Assert.Contains("DTV_SingleCouple_Placement", singleValidation.Checksum.IncludedRules);
        Assert.Contains("ThresholdColumnRanking", singleValidation.Checksum.IncludedRules);
        Assert.Contains("PlaceSumAggregation", singleValidation.Checksum.IncludedRules);
        Assert.Contains("AggregatePlacementTieResolution", singleValidation.Checksum.IncludedRules);

        Assert.StartsWith("sha256:", formationValidation.Checksum.Value, StringComparison.Ordinal);
        Assert.Contains("DTV_Formation_RJS", formationValidation.Checksum.IncludedRules);
        Assert.Contains("RelativeJudgingSystem", formationValidation.Checksum.IncludedRules);
        Assert.Contains("ThresholdColumnRanking", formationValidation.Checksum.IncludedRules);
        Assert.Contains("SelectionByTwoThirds", formationValidation.Checksum.IncludedRules);
        Assert.Contains("CriterionPlacementFromPoints", formationValidation.Checksum.IncludedRules);
        Assert.Contains("LowerAdjudicatorTieBreak", formationValidation.Checksum.IncludedRules);
    }

    [Fact]
    public void ValidatorReportsRuleChecksumMismatch()
    {
        var ruleSet = TrlRuleSetJson.ParseFile(TestSupport.RulePath("dtv-single-couple-placement.tas.json"));
        var validation = new RuleSetValidator().ValidateDetailed(ruleSet, "sha256:0000000000000000000000000000000000000000000000000000000000000000");

        Assert.Contains(validation.Issues, issue => issue.Contains("Rule checksum mismatch", StringComparison.Ordinal));
    }

    [Fact]
    public void RuleSetIdDoesNotControlExecution()
    {
        var tempRules = TestSupport.CopyRulesToTemp();
        try
        {
            var rulePath = Path.Combine(tempRules, "dtv-single-couple-placement.tas.json");
            var json = File.ReadAllText(rulePath).Replace(
                "\"id\": \"DTV_SingleCouple_Placement\"",
                "\"id\": \"Future_Custom_Ranking_Workflow\"",
                StringComparison.Ordinal);
            File.WriteAllText(rulePath, json);

            var engine = TrlRuleEngine.FromFile(rulePath);
            var result = engine.Execute<DanceMarks, DanceResult>("rankDance", TestSupport.Dance(
                "B",
                ("12", [1, 1, 1, 4, 4]),
                ("22", [3, 2, 2, 1, 1]),
                ("32", [2, 5, 5, 2, 2]),
                ("42", [4, 3, 4, 5, 3]),
                ("52", [5, 4, 3, 3, 5]),
                ("62", [6, 6, 6, 6, 6])));

            TestSupport.AssertPlaces(result.PlacesByEntity, ("12", 1), ("22", 2), ("32", 3), ("42", 4), ("52", 5), ("62", 6));
        }
        finally
        {
            if (Directory.Exists(tempRules))
            {
                Directory.Delete(tempRules, recursive: true);
            }
        }
    }

    [Fact]
    public void RuleChecksumChangesWhenUsedSharedLibraryChanges()
    {
        var tempRules = TestSupport.CopyRulesToTemp();
        try
        {
            var rulePath = Path.Combine(tempRules, "dtv-single-couple-placement.tas.json");
            var original = TrlRuleSetJson.ParseFile(rulePath);
            var rankingLibraryPath = Path.Combine(tempRules, "shared", "threshold-column-ranking.tas.json");
            var originalLibraryJson = File.ReadAllText(rankingLibraryPath);
            var changedLibraryJson = originalLibraryJson.Replace(
                "\"threshold_sum(place)\": \"if count_le(place) >= threshold then sum_le(place) else 0\"",
                "\"threshold_sum(place)\": \"if count_le(place) >= threshold then sum_le(place) else -1\"",
                StringComparison.Ordinal);

            Assert.NotEqual(originalLibraryJson, changedLibraryJson);
            File.WriteAllText(rankingLibraryPath, changedLibraryJson);

            var changed = TrlRuleSetJson.ParseFile(rulePath);
            Assert.NotEqual(original.Checksum.Value, changed.Checksum.Value);
        }
        finally
        {
            if (Directory.Exists(tempRules))
            {
                Directory.Delete(tempRules, recursive: true);
            }
        }
    }
}
