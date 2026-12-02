using ErrorOr;
using UavRoutePlanner.BLL.Interfaces;
using UavRoutePlanner.BLL.Models.Dto.Route;
using UavRoutePlanner.BLL.Models.Flight;
using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services.Common;
using UavRoutePlanner.DAL.Entities;
using UavRoutePlanner.DAL.Interfaces;
using Errors = UavRoutePlanner.BLL.Messages.Messages.Error;

namespace UavRoutePlanner.BLL.Services;

public class RouteComparisonService(
    IRouteBuildingService routeBuilder,
    IMissionRepository missionRepository,
    IRouteResultRepository routeResultRepository,
    IRoutePlanner planner,
    IWindTriangleCalculator calculator) : IRouteComparisonService
{
    private const double CoincideThresholdM = 1.0;
    private const double LimitToleranceS = 1e-6;

    public async Task<ErrorOr<RouteComparisonDto>> Compare(
        long userId, long missionId, RouteRequestDto request, CancellationToken ct = default)
    {
        var seed = request.Seed ?? Random.Shared.Next();

        var withWind = await routeBuilder.Build(userId, missionId, request with { Mode = WindMode.WithWind, Seed = seed }, ct);
        if (withWind.IsError)
            return withWind.Errors;

        var mission = await missionRepository.GetOwnedFullAsync(missionId, userId, ct);
        if (mission is null)
            return Error.NotFound("MissionNotFound", Errors.MissionNotFound);

        var plan = planner.Plan(mission.ToPlanRequest(new Wind(0, 0), seed), ct);
        if (plan.IsError)
            return plan.Errors;

        var actualWind = new Wind(withWind.Value.WindSpeedMs, withWind.Value.WindDirectionFromDeg);

        var flown = FlyPlan(mission, plan.Value, actualWind);
        if (flown.IsError)
            return flown.Errors;

        var entity = flown.Value.Plan.ToEntity(mission, WindMode.NoWind, withWind.Value.DepartureTimeUtc, actualWind);
        var created = await routeResultRepository.Create(entity, ct);
        var noWind = created.ToDto(mission);

        return new RouteComparisonDto(
            withWind.Value,
            noWind,
            withWind.Value.VisitedObjectsCount - noWind.VisitedObjectsCount,
            noWind.TotalTimeS - withWind.Value.TotalTimeS,
            plan.Value.VisitedObjects.Count,
            flown.Value.ExceedsLimit);
    }

    private ErrorOr<(RoutePlan Plan, bool ExceedsLimit)> FlyPlan(
        MissionEntity mission, RoutePlan planned, Wind wind)
    {
        var objects = mission.Objects.OrderBy(o => o.Number).ToList();
        var finish = objects.Count + 1;

        var points = new List<GeoPoint> { new(mission.Start.Latitude, mission.Start.Longitude) };
        points.AddRange(objects.Select(o => new GeoPoint(o.Latitude, o.Longitude)));
        points.Add(new GeoPoint(mission.Finish.Latitude, mission.Finish.Longitude));

        var limit = mission.GetTimeLimitS();
        var airspeed = mission.Uav.AirspeedMs;

        var fullTime = 0.0;
        var previous = 0;
        foreach (var node in planned.VisitedObjects.Append(finish))
        {
            var leg = Leg(points, previous, node, airspeed, wind);
            if (leg.IsError)
                return leg.Errors;

            fullTime += leg.Value.TimeS;
            previous = node;
        }

        var visited = new List<int>();
        var legs = new List<PlannedLeg>();
        var elapsed = 0.0;
        var current = 0;

        foreach (var node in planned.VisitedObjects)
        {
            var toObject = Leg(points, current, node, airspeed, wind);
            var toFinish = Leg(points, node, finish, airspeed, wind);
            if (toObject.IsError)
                return toObject.Errors;
            if (toFinish.IsError)
                return toFinish.Errors;

            if (elapsed + toObject.Value.TimeS + toFinish.Value.TimeS > limit + LimitToleranceS)
                break;

            legs.Add(new PlannedLeg(current, node, toObject.Value));
            visited.Add(node);
            elapsed += toObject.Value.TimeS;
            current = node;
        }

        var last = Leg(points, current, finish, airspeed, wind);
        if (last.IsError)
            return last.Errors;

        legs.Add(new PlannedLeg(current, finish, last.Value));
        elapsed += last.Value.TimeS;

        return (new RoutePlan(visited, legs, elapsed), fullTime > limit + LimitToleranceS);
    }

    private ErrorOr<LegResult> Leg(
        IReadOnlyList<GeoPoint> points, int from, int to, double airspeed, Wind wind) =>
        GeoMath.DistanceM(points[from], points[to]) < CoincideThresholdM
            ? new LegResult(0, 0, 0, 0, airspeed, 0)
            : calculator.CalculateLeg(points[from], points[to], airspeed, wind);
}
