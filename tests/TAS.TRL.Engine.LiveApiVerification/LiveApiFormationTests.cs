using System.Text.Json.Nodes;
using TAS.TRL.Engine.Scoring;
using TAS.TRL.Engine.Trl;
using Xunit;

namespace TAS.TRL.Engine.LiveApiVerification;

public sealed class LiveApiFormationTests
{
    private const string FormationLeagueAreasUrl = "https://ev.tanzsport-portal.de/api/v2/ergebnisse/formationen/ligabereiche/stdlat";
    private const string FormationRiegeUrlPrefix = "https://ev.tanzsport-portal.de/api/v2/ergebnisse/formationen/riegen/";

    [Fact]
    public void LiveApi2026FormationResultsMatchInterpreter()
    {
        using var httpClient = new HttpClient();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ligabereiche = LiveApiTestSupport.GetJson(httpClient, FormationLeagueAreasUrl, cancellation.Token);
        Assert.Equal(2026, LiveApiTestSupport.ApiInt(ligabereiche["saison"]!["jahr"]!));

        var riegenIds = ligabereiche["ligabereiche"]!
            .AsArray()
            .SelectMany(area => area!["rigen"]!.AsArray())
            .Select(riege => LiveApiTestSupport.ApiInt(riege!["id"]!))
            .Distinct()
            .Order()
            .ToArray();

        Assert.Contains(584, riegenIds);

        var verifiedRounds = 0;
        foreach (var riegenId in riegenIds)
        {
            var riegenResult = LiveApiTestSupport.GetJson(httpClient, FormationRiegeUrlPrefix + riegenId, cancellation.Token);
            Assert.Equal("2026", riegenResult["jahr"]?.GetValue<string>() ?? "");

            foreach (var turnier in riegenResult["turniere"]!.AsArray())
            {
                verifiedRounds += VerifyApiTurnier(riegenId, turnier!);
            }
        }

        Assert.True(verifiedRounds > 0, "No API placement rounds were verified.");
    }

    private static int VerifyApiTurnier(int riegenId, JsonNode turnier)
    {
        var teilnehmer = turnier["teilnehmer"]?.AsArray()
            .Where(node => node is not null)
            .Select(node => node!)
            .Where(node => node["teilgenommen"]?.GetValue<bool>() == true)
            .Where(node => node["disqualifiziert"]?.GetValue<bool>() != true)
            .Where(node => node["platzwertung"] is JsonArray platzwertung && platzwertung.Count > 0)
            .ToArray() ?? [];

        if (teilnehmer.Length == 0)
        {
            return 0;
        }

        var verifiedRounds = 0;
        foreach (var roundGroup in teilnehmer.GroupBy(node => node["runde"]?.GetValue<string>() ?? ""))
        {
            var roundParticipants = roundGroup.ToArray();
            if (roundParticipants.Length == 0)
            {
                continue;
            }

            var firstPlace = roundParticipants
                .SelectMany(node => node["platzwertung"]![0]!["wertungen"]!.AsArray())
                .Min(wertung => LiveApiTestSupport.ApiInt(wertung!["platz"]!));
            var input = BuildCriterionInputFromApiPlacements(
                $"api-riege-{riegenId}-{turnier["datum"]?.GetValue<string>()}-{roundGroup.Key}",
                firstPlace,
                roundParticipants);
            var result = TrlRuleEngine
                .FromFile(LiveApiTestSupport.RulePath("dtv-formation-rjs.tas.json"))
                .Execute<CriterionRoundInput, CriterionRoundResult>("evaluateRound", input);
            var expected = roundParticipants
                .Select(node => (EntityId: LiveApiTestSupport.ApiEntityId(node), Place: LiveApiTestSupport.ApiDecimal(node["platz"]!)))
                .ToArray();

            LiveApiTestSupport.AssertCriterionPlaces(result.PlacementResults, expected);
            verifiedRounds++;
        }

        return verifiedRounds;
    }

    private static CriterionRoundInput BuildCriterionInputFromApiPlacements(
        string roundId,
        int firstPlace,
        IReadOnlyList<JsonNode> participants)
    {
        var participantCount = participants.Count;
        var valuesByJudge = participants
            .SelectMany(participant => participant["platzwertung"]![0]!["wertungen"]!.AsArray().Select(wertung => new
            {
                EntityId = LiveApiTestSupport.ApiEntityId(participant),
                Judge = wertung!["wr"]!.GetValue<string>(),
                IsLower = wertung["unten"]!.GetValue<bool>(),
                AbsolutePlace = LiveApiTestSupport.ApiInt(wertung["platz"]!)
            }))
            .GroupBy(item => item.Judge, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal);

        var sheets = new List<AdjudicatorSheet>();
        foreach (var judgeGroup in valuesByJudge)
        {
            var isLower = judgeGroup.First().IsLower;
            var group = isLower ? "lower" : "upper";
            var scores = judgeGroup
                .OrderBy(item => item.EntityId, StringComparer.Ordinal)
                .Select(item =>
                {
                    var relativePlace = item.AbsolutePlace - firstPlace + 1;
                    if (relativePlace < 1 || relativePlace > participantCount)
                    {
                        throw new InvalidOperationException($"API judge place {item.AbsolutePlace} does not fit round starting at {firstPlace} with {participantCount} participant(s).");
                    }

                    var points = participantCount - relativePlace + 1;
                    var criteria = isLower
                        ? new Dictionary<string, int>(StringComparer.Ordinal) { ["TQ"] = points, ["MM"] = points }
                        : new Dictionary<string, int>(StringComparer.Ordinal) { ["TS"] = points, ["CP"] = points };

                    return new CriterionScore(item.EntityId, criteria);
                })
                .ToArray();

            sheets.Add(new AdjudicatorSheet(judgeGroup.Key, group, scores));
        }

        return new CriterionRoundInput(roundId, "final", sheets)
        {
            FirstPlace = firstPlace
        };
    }
}
