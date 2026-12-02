using ErrorOr;
using UavRoutePlanner.BLL.Interfaces;
using UavRoutePlanner.BLL.Models.Dto.Route;
using UavRoutePlanner.BLL.Models.Flight;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services;
using UavRoutePlanner.DAL.Entities;
using UavRoutePlanner.DAL.Entities.CommonEntity;
using UavRoutePlanner.DAL.Interfaces;

namespace UavRoutePlanner.Tests;

public class RouteComparisonServiceTests
{
    private static readonly DateTime Departure = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    private sealed class StubBuilder(RouteResultDto result) : IRouteBuildingService
    {
        public RouteRequestDto? LastRequest { get; private set; }

        public Task<ErrorOr<RouteResultDto>> Build(
            long userId, long missionId, RouteRequestDto request, CancellationToken ct = default)
        {
            LastRequest = request;
            return Task.FromResult<ErrorOr<RouteResultDto>>(result);
        }
    }

    private sealed class StubMissions(MissionEntity? mission) : IMissionRepository
    {
        public Task<List<MissionEntity>> GetByUserIdAsync(long userId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<MissionEntity?> GetFullAsync(long id, CancellationToken ct = default) => Task.FromResult(mission);
        public Task<MissionEntity?> GetOwnedFullAsync(long id, long userId, CancellationToken ct = default) => Task.FromResult(mission);
        public Task<bool> UpdateOwnedAsync(long id, long userId, MissionEntity source, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<MissionEntity>> GetAll(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<MissionEntity?> GetById(long id, CancellationToken ct = default) => Task.FromResult(mission);
        public Task Delete(long id, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<MissionEntity> Create(MissionEntity entity, CancellationToken ct = default) => throw new NotImplementedException();
        public Task Update(long id, MissionEntity entity, CancellationToken ct = default) => throw new NotImplementedException();
    }

    private sealed class StubResults : IRouteResultRepository
    {
        public RouteResultEntity? Saved { get; private set; }

        public Task<List<RouteResultEntity>> GetByMissionIdAsync(long missionId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<RouteResultEntity>> GetAll(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<RouteResultEntity?> GetById(long id, CancellationToken ct = default) => throw new NotImplementedException();
        public Task Delete(long id, CancellationToken ct = default) => throw new NotImplementedException();
        public Task Update(long id, RouteResultEntity entity, CancellationToken ct = default) => throw new NotImplementedException();

        public Task<RouteResultEntity> Create(RouteResultEntity entity, CancellationToken ct = default)
        {
            entity.Id = 99;
            Saved = entity;
            return Task.FromResult(entity);
        }
    }

    private sealed class StubPlanner(Func<RoutePlanRequest, ErrorOr<RoutePlan>> plan) : IRoutePlanner
    {
        public Wind? LastWind { get; private set; }

        public ErrorOr<RoutePlan> Plan(RoutePlanRequest request, CancellationToken ct = default)
        {
            LastWind = request.Wind;
            return plan(request);
        }
    }

    private static MissionEntity Mission(double maxFlightTimeMin) => new()
    {
        Id = 1,
        Name = "M",
        Start = new GeoPointEntity { Latitude = 50, Longitude = 30 },
        Finish = new GeoPointEntity { Latitude = 50, Longitude = 30.15 },
        Uav = new UavParametersEntity { AirspeedMs = 15, MaxFlightTimeMin = maxFlightTimeMin, ReservePercent = 0, FlightAltitudeM = 100 },
        Algorithm = new AlgorithmSettingsEntity { Alpha = 1, Beta = 1, EvaporationRate = 0.1, PheromoneDeposit = 0.05, AntsCount = 5, IterationsCount = 5 },
        Objects =
        [
            new SurveyObjectEntity { Number = 1, Name = "A", Latitude = 50, Longitude = 30.05 },
            new SurveyObjectEntity { Number = 2, Name = "B", Latitude = 50, Longitude = 30.10 }
        ]
    };

    private static RouteResultDto WindAware(double speed, double direction, int visited) => new(
        10, 1, Departure, WindMode.WithWind, Departure, speed, direction,
        visited, 2, 900, 1000, [], []);

    private static RoutePlan CalmPlan() => new([1, 2], [], 714);

    private static (RouteComparisonService Service, StubResults Results, StubPlanner Planner, StubBuilder Builder) Create(
        double maxFlightTimeMin, double windSpeed, double windDirection, int windAwareVisited)
    {
        var builder = new StubBuilder(WindAware(windSpeed, windDirection, windAwareVisited));
        var results = new StubResults();
        var planner = new StubPlanner(_ => CalmPlan());
        var service = new RouteComparisonService(
            builder, new StubMissions(Mission(maxFlightTimeMin)), results, planner, new WindTriangleCalculator());

        return (service, results, planner, builder);
    }

    private static RouteRequestDto Request() => new(WindMode.WithWind, Departure, null, 5);

    [Fact]
    public async Task Compare_PlansWithoutWindAndEvaluatesInActualWind()
    {
        var (service, _, planner, _) = Create(30, 5, 90, 2);

        var result = await service.Compare(1, 1, Request());

        Assert.False(result.IsError);
        Assert.Equal(new Wind(0, 0), planner.LastWind);
        Assert.Equal(5.0, result.Value.NoWind.WindSpeedMs, 6);
        Assert.Equal(90.0, result.Value.NoWind.WindDirectionFromDeg, 6);
    }

    [Fact]
    public async Task Compare_WindAwareRouteIsBuiltInWithWindMode()
    {
        var (service, _, _, builder) = Create(30, 5, 90, 2);

        await service.Compare(1, 1, Request() with { Mode = WindMode.NoWind });

        Assert.Equal(WindMode.WithWind, builder.LastRequest!.Mode);
    }

    [Fact]
    public async Task Compare_HeadwindIncreasesTimeOfWindIgnoredRoute()
    {
        var (service, _, _, _) = Create(30, 5, 90, 2);

        var result = await service.Compare(1, 1, Request());

        Assert.Equal(2, result.Value.NoWind.VisitedObjectsCount);
        Assert.True(result.Value.NoWind.TotalTimeS > 714 * 1.3);
        Assert.False(result.Value.NoWindPlanExceedsLimit);
    }

    [Fact]
    public async Task Compare_NoWind_FlownTimeMatchesCalmFlightTime()
    {
        var (service, _, _, _) = Create(30, 0, 0, 2);

        var result = await service.Compare(1, 1, Request());

        Assert.Equal(2, result.Value.NoWind.VisitedObjectsCount);
        Assert.InRange(result.Value.NoWind.TotalTimeS, 700.0, 730.0);
    }

    [Fact]
    public async Task Compare_WindMakesPlanTooLong_ObjectsAreDroppedAndLimitFlagged()
    {
        var (service, _, _, _) = Create(13, 5, 90, 1);

        var result = await service.Compare(1, 1, Request());

        Assert.Equal(2, result.Value.NoWindPlannedObjectsCount);
        Assert.Equal(0, result.Value.NoWind.VisitedObjectsCount);
        Assert.True(result.Value.NoWindPlanExceedsLimit);
        Assert.Equal(1, result.Value.ObjectsLostWhenWindIgnored);
    }

    [Fact]
    public async Task Compare_TimeDifferenceIsWindIgnoredMinusWindAware()
    {
        var (service, _, _, _) = Create(30, 5, 90, 2);

        var result = await service.Compare(1, 1, Request());

        Assert.Equal(
            result.Value.NoWind.TotalTimeS - result.Value.WithWind.TotalTimeS,
            result.Value.TimeDifferenceS, 6);
    }

    [Fact]
    public async Task Compare_SavesWindIgnoredRouteAsNoWindMode()
    {
        var (service, results, _, _) = Create(30, 5, 90, 2);

        var result = await service.Compare(1, 1, Request());

        Assert.NotNull(results.Saved);
        Assert.Equal(99, result.Value.NoWind.Id);
        Assert.Equal(WindMode.NoWind, result.Value.NoWind.WindMode);
        Assert.Equal(Departure, result.Value.NoWind.DepartureTimeUtc);
    }

    [Fact]
    public async Task Compare_WindIgnoredRouteHasLegForEachVisitedObjectAndFinish()
    {
        var (service, _, _, _) = Create(30, 5, 90, 2);

        var result = await service.Compare(1, 1, Request());

        Assert.Equal(3, result.Value.NoWind.Legs.Count);
        Assert.Equal("Фініш", result.Value.NoWind.Legs[^1].PointName);
    }

    [Fact]
    public async Task Compare_MissionNotFound_ReturnsNotFound()
    {
        var service = new RouteComparisonService(
            new StubBuilder(WindAware(5, 90, 2)), new StubMissions(null), new StubResults(),
            new StubPlanner(_ => CalmPlan()), new WindTriangleCalculator());

        var result = await service.Compare(1, 1, Request());

        Assert.Equal("MissionNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task Compare_PlannerFailure_ReturnsError()
    {
        var service = new RouteComparisonService(
            new StubBuilder(WindAware(5, 90, 2)), new StubMissions(Mission(30)), new StubResults(),
            new StubPlanner(_ => Error.Validation("NoFeasibleRoute", "x")), new WindTriangleCalculator());

        var result = await service.Compare(1, 1, Request());

        Assert.Equal("NoFeasibleRoute", result.FirstError.Code);
    }
}
