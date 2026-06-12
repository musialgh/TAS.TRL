using TAS.TRL.Engine;
using TAS.TRL.Engine.Trl;
using Xunit;

namespace TAS.TRL.Engine.Verification;

public sealed class Appendix2Tests
{
    [Fact]
    public void ExampleBUsesRule6()
    {
        var result = SingleCoupleEngine().Execute<DanceMarks, DanceResult>("rankDance", TestSupport.Dance(
            "B",
            ("12", [1, 1, 1, 4, 4]),
            ("22", [3, 2, 2, 1, 1]),
            ("32", [2, 5, 5, 2, 2]),
            ("42", [4, 3, 4, 5, 3]),
            ("52", [5, 4, 3, 3, 5]),
            ("62", [6, 6, 6, 6, 6])));

        TestSupport.AssertPlaces(result.PlacesByEntity, ("12", 1), ("22", 2), ("32", 3), ("42", 4), ("52", 5), ("62", 6));
    }

    [Fact]
    public void ExampleDUsesRule7b()
    {
        var result = SingleCoupleEngine().Execute<DanceMarks, DanceResult>("rankDance", TestSupport.Dance(
            "D",
            ("14", [2, 1, 5, 1, 1]),
            ("24", [1, 2, 2, 5, 5]),
            ("34", [5, 6, 1, 2, 2]),
            ("44", [3, 3, 3, 3, 6]),
            ("54", [4, 4, 4, 6, 4]),
            ("64", [6, 5, 6, 4, 3])));

        TestSupport.AssertPlaces(result.PlacesByEntity, ("14", 1), ("24", 2), ("34", 3), ("44", 4), ("54", 5), ("64", 6));
    }

    [Fact]
    public void ExampleEUsesRule8()
    {
        var result = SingleCoupleEngine().Execute<DanceMarks, DanceResult>("rankDance", TestSupport.Dance(
            "E",
            ("15", [1, 1, 3, 2, 3]),
            ("25", [6, 5, 4, 1, 1]),
            ("35", [2, 4, 1, 5, 5]),
            ("45", [4, 2, 5, 6, 2]),
            ("55", [5, 6, 2, 3, 4]),
            ("65", [3, 3, 6, 4, 6])));

        TestSupport.AssertPlaces(result.PlacesByEntity, ("15", 1), ("25", 2), ("35", 3), ("45", 4), ("55", 5), ("65", 6));
    }

    [Fact]
    public void ExampleKResolvesEqualPlaceSums()
    {
        var rows = new[]
        {
            TestSupport.Row("20", ("LW", 2), ("T", 1), ("WW", 5), ("SL", 3), ("Q", 2)),
            TestSupport.Row("30", ("LW", 1), ("T", 2), ("WW", 2), ("SL", 6), ("Q", 6)),
            TestSupport.Row("40", ("LW", 6), ("T", 6), ("WW", 1), ("SL", 1), ("Q", 3)),
            TestSupport.Row("50", ("LW", 4), ("T", 4), ("WW", 4), ("SL", 4), ("Q", 1)),
            TestSupport.Row("60", ("LW", 5), ("T", 3), ("WW", 3), ("SL", 2), ("Q", 4)),
            TestSupport.Row("70", ("LW", 3), ("T", 5), ("WW", 6), ("SL", 5), ("Q", 5))
        };

        var result = SingleCoupleEngine().Execute<IReadOnlyList<EntityDancePlacements>, RoundResult>("rankRoundPlacements", rows);
        TestSupport.AssertPlaces(result.PlacesByEntity, ("20", 1), ("30", 2), ("40", 3), ("50", 4), ("60", 5), ("70", 6));
    }

    [Fact]
    public void ExampleMResolvesRawMarkTie()
    {
        var input = new CompetitionInput([
            TestSupport.Dance(
                "LW",
                ("25", [1, 1, 2, 5, 3]),
                ("35", [2, 2, 5, 2, 5]),
                ("45", [4, 5, 3, 1, 1]),
                ("55", [3, 3, 6, 3, 6]),
                ("65", [6, 6, 1, 4, 4]),
                ("75", [5, 4, 4, 6, 2])),
            TestSupport.Dance(
                "T",
                ("25", [1, 2, 2, 3, 4]),
                ("35", [5, 3, 1, 2, 2]),
                ("45", [3, 1, 3, 1, 3]),
                ("55", [4, 4, 4, 4, 1]),
                ("65", [2, 5, 5, 5, 5]),
                ("75", [6, 6, 6, 6, 6])),
            TestSupport.Dance(
                "WW",
                ("25", [1, 1, 2, 2, 3]),
                ("35", [3, 2, 1, 1, 2]),
                ("45", [5, 3, 3, 6, 1]),
                ("55", [2, 6, 6, 3, 4]),
                ("65", [4, 4, 5, 5, 6]),
                ("75", [6, 5, 4, 4, 5])),
            TestSupport.Dance(
                "SL",
                ("25", [2, 2, 5, 1, 5]),
                ("35", [1, 1, 2, 5, 2]),
                ("45", [5, 6, 3, 2, 3]),
                ("55", [3, 3, 1, 3, 6]),
                ("65", [6, 4, 6, 6, 4]),
                ("75", [4, 5, 4, 4, 1])),
            TestSupport.Dance(
                "Q",
                ("25", [2, 6, 2, 6, 1]),
                ("35", [1, 5, 1, 5, 2]),
                ("45", [3, 2, 4, 2, 4]),
                ("55", [5, 1, 5, 1, 3]),
                ("65", [4, 4, 6, 3, 6]),
                ("75", [6, 3, 3, 4, 5]))
        ]);

        var result = SingleCoupleEngine().Execute<CompetitionInput, CompetitionResult>("evaluateCompetition", input);

        TestSupport.AssertPlaces(result.DanceResults.Single(dance => dance.DanceId == "WW").PlacesByEntity, ("25", 1.5m), ("35", 1.5m), ("45", 3), ("55", 4), ("65", 5.5m), ("75", 5.5m));
        TestSupport.AssertPlaces(result.RoundResult.PlacesByEntity, ("35", 1), ("25", 2), ("45", 3), ("55", 4), ("75", 5), ("65", 6));
    }

    [Fact]
    public void ExamplePResolvesRawMarkTie()
    {
        var input = new CompetitionInput([
            TestSupport.Dance(
                "SW",
                ("27", [2, 2, 5, 2, 5]),
                ("37", [3, 3, 6, 3, 6]),
                ("47", [4, 5, 3, 1, 1]),
                ("57", [1, 1, 2, 5, 3]),
                ("67", [6, 6, 1, 4, 4]),
                ("77", [5, 4, 4, 6, 2])),
            TestSupport.Dance(
                "TG",
                ("27", [1, 2, 2, 3, 4]),
                ("37", [3, 1, 3, 1, 3]),
                ("47", [2, 5, 5, 5, 5]),
                ("57", [4, 4, 4, 4, 1]),
                ("67", [6, 6, 6, 6, 6]),
                ("77", [5, 3, 1, 2, 2])),
            TestSupport.Dance(
                "VW",
                ("27", [1, 1, 1, 1, 1]),
                ("37", [2, 3, 4, 5, 6]),
                ("47", [3, 4, 5, 6, 2]),
                ("57", [4, 5, 6, 2, 3]),
                ("67", [5, 2, 2, 3, 4]),
                ("77", [6, 6, 3, 4, 5])),
            TestSupport.Dance(
                "SF",
                ("27", [3, 3, 1, 3, 6]),
                ("37", [1, 1, 2, 5, 2]),
                ("47", [4, 5, 4, 4, 1]),
                ("57", [5, 6, 3, 2, 3]),
                ("67", [2, 2, 5, 1, 5]),
                ("77", [6, 4, 6, 6, 4])),
            TestSupport.Dance(
                "QS",
                ("27", [2, 6, 2, 6, 1]),
                ("37", [4, 4, 6, 3, 6]),
                ("47", [1, 5, 1, 5, 2]),
                ("57", [6, 3, 3, 4, 5]),
                ("67", [5, 1, 5, 1, 4]),
                ("77", [3, 2, 4, 2, 3]))
        ]);

        var result = SingleCoupleEngine().Execute<CompetitionInput, CompetitionResult>("evaluateCompetition", input);

        TestSupport.AssertPlaces(result.DanceResults.Single(dance => dance.DanceId == "VW").PlacesByEntity, ("27", 1), ("67", 2), ("37", 4m), ("47", 4m), ("57", 4m), ("77", 6));
        TestSupport.AssertPlaces(result.RoundResult.PlacesByEntity, ("27", 1), ("37", 2), ("47", 3), ("57", 4), ("67", 5), ("77", 6));
    }

    private static TrlRuleEngine SingleCoupleEngine()
    {
        return TrlRuleEngine.FromFile(TestSupport.RulePath("dtv-single-couple-placement.tas.json"));
    }
}
