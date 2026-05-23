namespace TAS.TRL.Engine.Ranking;

internal static class GroupMarksValidator
{
    public static void Validate(DanceMarks dance)
    {
        if (string.IsNullOrWhiteSpace(dance.DanceId))
        {
            throw new ArgumentException("Group id is required.", nameof(dance));
        }

        if (dance.Entities.Count == 0)
        {
            throw new ArgumentException("At least one entity is required.", nameof(dance));
        }

        var duplicateEntity = dance.Entities
            .GroupBy(entity => entity.EntityId, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicateEntity is not null)
        {
            throw new ArgumentException($"Duplicate entity '{duplicateEntity.Key}'.", nameof(dance));
        }

        var judges = dance.Entities[0].PlacesByJudge.Keys.Order(StringComparer.Ordinal).ToArray();
        if (judges.Length == 0)
        {
            throw new ArgumentException("At least one adjudicator mark is required.", nameof(dance));
        }

        foreach (var entity in dance.Entities)
        {
            var actualJudges = entity.PlacesByJudge.Keys.Order(StringComparer.Ordinal).ToArray();
            if (!judges.SequenceEqual(actualJudges, StringComparer.Ordinal))
            {
                throw new ArgumentException($"Entity '{entity.EntityId}' has inconsistent adjudicator marks.", nameof(dance));
            }
        }
    }
}
