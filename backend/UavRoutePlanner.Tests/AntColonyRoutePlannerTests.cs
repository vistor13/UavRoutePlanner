using UavRoutePlanner.BLL.Algorithm;
using UavRoutePlanner.BLL.Models.Flight;
using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class AntColonyRoutePlannerTests
{
    private readonly AntColonyRoutePlanner _planner = new(new TimeMatrixBuilder(new WindTriangleCalculator()));

    private static readonly AntColonySettings Settings = new(1.0, 2.0, 0.5, 100.0, 20, 50);

    private static readonly GeoPoint Start = new(50.00, 30.00);
    private static readonly GeoPoint Finish = new(50.00, 30.10);

    private static readonly List<GeoPoint> Objects =
    [
        new(50.02, 30.02),
        new(50.03, 30.04),
        new(50.01, 30.06),
        new(50.04, 30.08),
        new(50.02, 30.09)
    ];

    private static RoutePlanRequest Request(double maxTimeS, int? seed = 7, Wind? wind = null) =>
        new(Start, Finish, Objects, 15, wind ?? new Wind(0, 0), maxTimeS, Settings, seed);

    [Fact]
    public void Plan_EnoughTime_VisitsAllObjects()
    {
        var result = _planner.Plan(Request(maxTimeS: 10_000));

        Assert.False(result.IsError);
        Assert.Equal(Objects.Count, result.Value.VisitedObjects.Count);
        Assert.Equal(Objects.Count + 1, result.Value.Legs.Count);
    }

    [Fact]
    public void Plan_RouteStartsAtStartAndEndsAtFinish()
    {
        var result = _planner.Plan(Request(maxTimeS: 10_000));

        var legs = result.Value.Legs;
        Assert.Equal(0, legs[0].FromNode);
        Assert.Equal(Objects.Count + 1, legs[^1].ToNode);
    }

    [Fact]
    public void Plan_VisitedObjectsAreUnique()
    {
        var result = _planner.Plan(Request(maxTimeS: 10_000));

        Assert.Equal(result.Value.VisitedObjects.Count, result.Value.VisitedObjects.Distinct().Count());
    }

    [Fact]
    public void Plan_LimitedTime_NeverExceedsBudget()
    {
        var direct = _planner.Plan(Request(maxTimeS: 10_000, seed: 1)).Value;
        var budget = direct.TotalTimeS * 0.6;

        var result = _planner.Plan(Request(maxTimeS: budget));

        Assert.False(result.IsError);
        Assert.True(result.Value.TotalTimeS <= budget);
        Assert.True(result.Value.VisitedObjects.Count < Objects.Count);
    }

    [Fact]
    public void Plan_TotalTimeEqualsSumOfLegs()
    {
        var result = _planner.Plan(Request(maxTimeS: 10_000));

        var sum = result.Value.Legs.Sum(l => l.Leg.TimeS);
        Assert.Equal(sum, result.Value.TotalTimeS, 6);
    }

    [Fact]
    public void Plan_SameSeed_GivesSameRoute()
    {
        var first = _planner.Plan(Request(maxTimeS: 10_000, seed: 42)).Value;
        var second = _planner.Plan(Request(maxTimeS: 10_000, seed: 42)).Value;

        Assert.Equal(first.VisitedObjects, second.VisitedObjects);
        Assert.Equal(first.TotalTimeS, second.TotalTimeS, 9);
    }

    [Fact]
    public void Plan_TimeBudgetBelowDirectFlight_ReturnsError()
    {
        var result = _planner.Plan(Request(maxTimeS: 1));

        Assert.True(result.IsError);
        Assert.Equal("TimeBudgetTooSmall", result.FirstError.Code);
    }

    [Fact]
    public void Plan_WindExceedsAirspeed_ReturnsError()
    {
        var result = _planner.Plan(Request(maxTimeS: 10_000, wind: new Wind(20, 0)));

        Assert.True(result.IsError);
    }

    [Fact]
    public void Plan_NoObjects_FliesDirectlyToFinish()
    {
        var request = new RoutePlanRequest(Start, Finish, [], 15, new Wind(0, 0), 10_000, Settings, 1);

        var result = _planner.Plan(request);

        Assert.False(result.IsError);
        Assert.Empty(result.Value.VisitedObjects);
        Assert.Single(result.Value.Legs);
    }
}
