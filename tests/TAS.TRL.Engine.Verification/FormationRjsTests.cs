using TAS.TRL.Engine.Scoring;
using TAS.TRL.Engine.Trl;
using Xunit;

namespace TAS.TRL.Engine.Verification;

public sealed class FormationRjsTests
{
    [Fact]
    public void SelectionRoundDerivesCrosses()
    {
        var result = FormationEngine().Execute<CriterionRoundInput, CriterionRoundResult>("evaluateRound", new CriterionRoundInput(
            "VR",
            "preliminary",
            [
                TestSupport.Lower("J1", ("F1", 10, 10), ("F2", 9, 9), ("F3", 8, 8), ("F4", 7, 7), ("F5", 6, 6), ("F6", 5, 5)),
                TestSupport.Lower("J2", ("F1", 10, 9), ("F2", 9, 8), ("F3", 8, 7), ("F4", 7, 6), ("F5", 6, 5), ("F6", 5, 4)),
                TestSupport.Lower("J3", ("F1", 9, 10), ("F2", 8, 9), ("F3", 7, 8), ("F4", 6, 7), ("F5", 5, 6), ("F6", 4, 5)),
                TestSupport.Upper("J4", ("F1", 10, 10), ("F2", 9, 9), ("F3", 8, 8), ("F4", 7, 7), ("F5", 6, 6), ("F6", 5, 5)),
                TestSupport.Upper("J5", ("F1", 10, 9), ("F2", 9, 8), ("F3", 8, 7), ("F4", 7, 6), ("F5", 6, 5), ("F6", 5, 4)),
                TestSupport.Upper("J6", ("F1", 9, 10), ("F2", 8, 9), ("F3", 7, 8), ("F4", 6, 7), ("F5", 5, 6), ("F6", 4, 5))
            ]));

        Assert.Equal(4, result.SelectionTarget);
        TestSupport.AssertSelection(result.SelectionResults, ("F1", 6, true), ("F2", 6, true), ("F3", 6, true), ("F4", 6, true), ("F5", 0, false), ("F6", 0, false));
    }

    [Fact]
    public void PlacementRoundUsesThresholdColumnRanking()
    {
        var result = FormationEngine().Execute<CriterionRoundInput, CriterionRoundResult>("evaluateRound", new CriterionRoundInput(
            "GF",
            "final",
            [
                TestSupport.Lower("J1", ("F1", 10, 10), ("F2", 9, 9), ("F3", 7, 7), ("F4", 5, 5)),
                TestSupport.Lower("J2", ("F1", 10, 9), ("F2", 9, 8), ("F3", 8, 7), ("F4", 6, 5)),
                TestSupport.Lower("J3", ("F2", 10, 10), ("F1", 9, 9), ("F3", 7, 7), ("F4", 5, 5)),
                TestSupport.Upper("J4", ("F1", 9, 9), ("F2", 9, 8), ("F3", 8, 7), ("F4", 6, 5)),
                TestSupport.Upper("J5", ("F2", 10, 9), ("F1", 9, 8), ("F3", 8, 7), ("F4", 6, 5)),
                TestSupport.Upper("J6", ("F1", 10, 10), ("F2", 9, 9), ("F3", 8, 8), ("F4", 5, 5))
            ]));

        TestSupport.AssertCriterionPlaces(result.PlacementResults, ("F1", 1), ("F2", 2), ("F3", 3), ("F4", 4));
    }

    [Fact]
    public void PlacementTieUsesLowerAdjudicators()
    {
        var result = FormationEngine().Execute<CriterionRoundInput, CriterionRoundResult>("evaluateRound", new CriterionRoundInput(
            "ST",
            "final",
            [
                TestSupport.Lower("J1", ("F1", 10, 10), ("F2", 1, 1)),
                TestSupport.Lower("J2", ("F1", 10, 9), ("F2", 2, 1)),
                TestSupport.Lower("J3", ("F1", 9, 10), ("F2", 1, 2)),
                TestSupport.Upper("J4", ("F2", 10, 10), ("F1", 1, 1)),
                TestSupport.Upper("J5", ("F2", 10, 9), ("F1", 2, 1)),
                TestSupport.Upper("J6", ("F2", 9, 10), ("F1", 1, 2))
            ]));

        TestSupport.AssertCriterionPlaces(result.PlacementResults, ("F1", 1), ("F2", 2));
        Assert.Equal("group_placement_sum", result.PlacementResults[0].Decisions.Last().Rule);
    }

    private static TrlRuleEngine FormationEngine()
    {
        return TrlRuleEngine.FromFile(TestSupport.RulePath("dtv-formation-rjs.tas.json"));
    }
}
