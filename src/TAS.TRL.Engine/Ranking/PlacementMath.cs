namespace TAS.TRL.Engine.Ranking;

internal static class PlacementMath
{
    public static decimal AveragePlace(int firstFreePlace, int entityCount)
    {
        if (entityCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(entityCount), "At least one entity is required.");
        }

        return firstFreePlace + (entityCount - 1) / 2m;
    }
}
