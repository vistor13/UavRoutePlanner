using ErrorOr;
using Microsoft.Extensions.Time.Testing;
using UavRoutePlanner.BLL.Interfaces;
using UavRoutePlanner.BLL.Models.Dto.Route;
using UavRoutePlanner.BLL.Models.Flight;
using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services;
using UavRoutePlanner.DAL.Entities;
using UavRoutePlanner.DAL.Entities.CommonEntity;
using UavRoutePlanner.DAL.Interfaces;

namespace UavRoutePlanner.Tests;

public class DepartureTimeServiceTests
{
    private static readonly DateTime Now = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private sealed class StubMissions(MissionEntity? mission) : IMissionRepository
    {
        public Task<List<MissionEntity>> GetByUserIdAsync(long userId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<MissionEntity?> GetFullAsync(long id, CancellationToken ct = default) => Task.FromResult(mission);
        public Task<MissionEntity?> GetOwnedFullAsync(long id, long userId, CancellationToken ct = default) => Task.FromResult(mission);
        public Task<bool> UpdateOwnedAsync(long id, long userId, MissionEntity source, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<MissionEntity>> GetAll(CancellationToken ct = default) => throw new NotImplementedException();
        public Task<MissionEntity?> GetById(long id, CancellationToken ct = default) => Task.FromResult(mission);
        public Task Delete(long id, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<MissionEntity> Create(MissionEntity entity, CancellationToken ct = default) => Task.FromResult(entity);
        public Task Update(long id, MissionEntity entity, CancellationToken ct = default) => throw new NotImplementedException();
    }

    private sealed class StubWind(List<HourlyWind> hours) : IHourlyWindProvider
    {
        public Task<ErrorOr<List<HourlyWind>>> GetHourlyWind(GeoPoint point, double altitudeM, CancellationToken ct = default) =>
            Task.FromResult<ErrorOr<List<HourlyWind>>>(hours);
    }

    private sealed class StubPlanner(Func<Wind, ErrorOr<RoutePlan>> plan) : IRoutePlanner
    {
        public ErrorOr<RoutePlan> Plan(RoutePlanRequest request, CancellationToken ct = default) => plan(request.Wind);
    }

    private static MissionEntity Mission() => new()
    {
        Id = 1,
        Name = "M",
        Start = new GeoPointEntity { Latitude = 50, Longitude = 30 },
        Finish = new GeoPointEntity { Latitude = 50, Longitude = 30.1 },
        Uav = new UavParametersEntity { AirspeedMs = 15, MaxFlightTimeMin = 30, ReservePercent = 20, FlightAltitudeM = 100 },
        Algorithm = new AlgorithmSettingsEntity { Alpha = 1, Beta = 1, EvaporationRate = 0.1, PheromoneDeposit = 0.05, AntsCount = 5, IterationsCount = 5 },
        Objects = [new SurveyObjectEntity { Number = 1, Name = "A", Latitude = 50.01, Longitude = 30.05 }]
    };

    private static List<HourlyWind> Forecast() =>
        Enumerable.Range(0, 5).Select(i => new HourlyWind(Now.AddHours(i), new Wind(i * 2, 270))).ToList();

    private static RoutePlan PlanOf(int visited, double time) => new(
        Enumerable.Range(0, visited).ToList(), [], time);

    private static DepartureTimeService Create(Func<Wind, ErrorOr<RoutePlan>> plan, MissionEntity? mission = null) => new(
        new StubMissions(mission ?? Mission()),
        new StubWind(Forecast()),
        new StubPlanner(plan),
        new FakeTimeProvider());

    [Fact]
    public async Task FindBest_PicksHourWithMoreObjects()
    {
        var service = Create(w => w.SpeedMs == 4 ? PlanOf(3, 900) : PlanOf(2, 500));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now, Now.AddHours(4), 1));

        Assert.Equal(Now.AddHours(2), result.Value.BestDepartureTimeUtc);
        Assert.Single(result.Value.Hours.Where(h => h.IsBest));
    }

    [Fact]
    public async Task FindBest_EqualObjects_PicksShorterTime()
    {
        var service = Create(w => PlanOf(2, 1000 - w.SpeedMs * 10));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now, Now.AddHours(4), 1));

        Assert.Equal(Now.AddHours(4), result.Value.BestDepartureTimeUtc);
    }

    [Fact]
    public async Task FindBest_ReturnsRowForEachHourInRange()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now.AddHours(1), Now.AddHours(3), 1));

        Assert.Equal(3, result.Value.Hours.Count);
        Assert.Equal(Now.AddHours(1), result.Value.Hours[0].TimeUtc);
    }

    [Fact]
    public async Task FindBest_FailedHour_IsReportedWithErrorCodeAndNotChosen()
    {
        var service = Create(w => w.SpeedMs == 0
            ? Error.Validation("NoFeasibleRoute", "x")
            : PlanOf(1, 100));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now, Now.AddHours(2), 1));

        var first = result.Value.Hours[0];
        Assert.Equal("NoFeasibleRoute", first.ErrorCode);
        Assert.False(first.IsBest);
        Assert.Null(first.Route);
    }

    [Fact]
    public async Task FindBest_AllHoursFail_ReturnsNoFeasibleDeparture()
    {
        var service = Create(_ => Error.Validation("NoFeasibleRoute", "x"));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now, Now.AddHours(2), 1));

        Assert.True(result.IsError);
        Assert.Equal("NoFeasibleDeparture", result.FirstError.Code);
    }

    [Fact]
    public async Task FindBest_ReturnsNoWindBaseline()
    {
        var service = Create(w => w.SpeedMs == 0 ? PlanOf(3, 400) : PlanOf(2, 500));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now, Now.AddHours(2), 1));

        Assert.Equal(3, result.Value.NoWindBaseline!.VisitedObjectsCount);
        Assert.Equal(400.0, result.Value.NoWindBaseline.TotalTimeS, 6);
    }

    [Fact]
    public async Task FindBest_GivenSeed_IsEchoedBack()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now, Now.AddHours(1), 77));

        Assert.Equal(77, result.Value.Seed);
    }

    [Fact]
    public async Task FindBest_ToBeforeFrom_ReturnsRangeInvalid()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now.AddHours(5), Now, 1));

        Assert.Equal("DepartureRangeInvalid", result.FirstError.Code);
    }

    [Fact]
    public async Task FindBest_MoreThan72Hours_ReturnsHoursOutOfRange()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now, Now.AddHours(72), 1));

        Assert.Equal("DepartureHoursOutOfRange", result.FirstError.Code);
    }

    [Fact]
    public async Task FindBest_RangeOutsideForecast_ReturnsOutsideForecast()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.FindBest(1, 1, new DepartureSearchDto(Now.AddHours(30), Now.AddHours(32), 1));

        Assert.Equal("DepartureOutsideForecast", result.FirstError.Code);
    }

    [Fact]
    public async Task FindBest_MissionNotOwned_ReturnsNotFound()
    {
        var service = new DepartureTimeService(
            new StubMissions(null), new StubWind(Forecast()),
            new StubPlanner(_ => PlanOf(1, 100)), new FakeTimeProvider());

        var result = await service.FindBest(1, 99, new DepartureSearchDto(Now, Now.AddHours(1), 1));

        Assert.Equal("MissionNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task FindBest_NoRange_DefaultsTo24HoursFromCurrentHour()
    {
        var provider = new StubWind(Enumerable.Range(0, 48)
            .Select(i => new HourlyWind(Now.AddHours(i), new Wind(1, 0))).ToList());
        var service = new DepartureTimeService(
            new StubMissions(Mission()), provider, new StubPlanner(_ => PlanOf(1, 100)), new FakeTimeProvider());

        var result = await service.FindBest(1, 1, new DepartureSearchDto(null, null, 1));

        Assert.Equal(24, result.Value.Hours.Count);
    }

    [Fact]
    public async Task SavePlan_EmptyName_ReturnsMissionNameError()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.SavePlan(1, 1, new SaveDeparturePlanDto("  ", Now, 1));

        Assert.Equal("MissionName", result.FirstError.Code);
    }

    [Fact]
    public async Task SavePlan_HourNotInForecast_ReturnsError()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.SavePlan(1, 1, new SaveDeparturePlanDto("Copy", Now.AddHours(40), 1));

        Assert.Equal("DepartureHourNotInForecast", result.FirstError.Code);
    }

    [Fact]
    public async Task SavePlan_Valid_CreatesCopyWithDepartureAndSingleResult()
    {
        var service = Create(_ => PlanOf(1, 100));

        var result = await service.SavePlan(1, 1, new SaveDeparturePlanDto(" Copy ", Now.AddHours(2).AddMinutes(25), 5));

        Assert.False(result.IsError);
        Assert.Equal("Copy", result.Value.Name);
        Assert.Equal(Now.AddHours(2), result.Value.PlannedDepartureUtc);
        Assert.Equal(1, result.Value.Objects.Count);
    }
}
