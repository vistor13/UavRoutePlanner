namespace UavRoutePlanner.BLL.Models.Flight;

public readonly record struct RouteQuality(int ObjectsCount, double TimeS)
{
    public bool IsBetterThan(RouteQuality other) =>
        ObjectsCount > other.ObjectsCount
        || (ObjectsCount == other.ObjectsCount && TimeS < other.TimeS);
}
