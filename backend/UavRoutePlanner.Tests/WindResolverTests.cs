using ErrorOr;
using UavRoutePlanner.BLL.Interfaces;
using UavRoutePlanner.BLL.Models.Dto.Route;
using UavRoutePlanner.BLL.Models.Flight;
using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services;
using UavRoutePlanner.DAL.Entities;
using UavRoutePlanner.DAL.Entities.CommonEntity;

namespace UavRoutePlanner.Tests;

public class WindResolverTests
{
    private static readonly DateTime Hour = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    private sealed class StubProvider(ErrorOr<List<HourlyWind>> result) : IHourlyWindProvider
    {
        public int Calls { get; private set; }

        public Task<ErrorOr<List<HourlyWind>>> GetHourlyWind(
            GeoPoint point, double altitudeM, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private static MissionEntity Mission() => new()
    {
        Start = new GeoPointEntity { Latitude = 50, Longitude = 30 },
        Finish = new GeoPointEntity { Latitude = 50, Longitude = 30.1 },
        Uav = new UavParametersEntity { FlightAltitudeM = 100 },
        Objects = [new SurveyObjectEntity { Latitude = 50.01, Longitude = 30.05 }]
    };

    private static StubProvider Forecast() => new(new List<HourlyWind>
    {
        new(Hour, new Wind(7, 270)),
        new(Hour.AddHours(1), new Wind(9, 180))
    });

    [Fact]
    public async Task Resolve_NoWindMode_ReturnsZeroWindWithoutForecast()
    {
        var provider = Forecast();
        var resolver = new WindResolver(provider);

        var result = await resolver.Resolve(
            Mission(), new RouteRequestDto(WindMode.NoWind, null, null, null), Hour);

        Assert.Equal(new Wind(0, 0), result.Value);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Resolve_ManualWind_ReturnsManualValueWithoutForecast()
    {
        var provider = Forecast();
        var resolver = new WindResolver(provider);

        var result = await resolver.Resolve(
            Mission(), new RouteRequestDto(WindMode.WithWind, null, new ManualWindDto(5, 90), null), Hour);

        Assert.Equal(new Wind(5, 90), result.Value);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Resolve_ManualWindDirection360_IsNormalizedToZero()
    {
        var resolver = new WindResolver(Forecast());

        var result = await resolver.Resolve(
            Mission(), new RouteRequestDto(WindMode.WithWind, null, new ManualWindDto(5, 360), null), Hour);

        Assert.Equal(0.0, result.Value.DirectionFromDeg, 6);
    }

    [Theory]
    [InlineData(-1.0, 90.0)]
    [InlineData(5.0, -1.0)]
    [InlineData(5.0, 361.0)]
    [InlineData(double.NaN, 90.0)]
    [InlineData(5.0, double.NaN)]
    public async Task Resolve_InvalidManualWind_ReturnsValidationError(double speed, double direction)
    {
        var resolver = new WindResolver(Forecast());

        var result = await resolver.Resolve(
            Mission(), new RouteRequestDto(WindMode.WithWind, null, new ManualWindDto(speed, direction), null), Hour);

        Assert.True(result.IsError);
        Assert.Equal("ManualWindInvalid", result.FirstError.Code);
    }

    [Fact]
    public async Task Resolve_Forecast_ReturnsWindForRequestedHour()
    {
        var resolver = new WindResolver(Forecast());

        var result = await resolver.Resolve(
            Mission(), new RouteRequestDto(WindMode.WithWind, null, null, null), Hour.AddHours(1));

        Assert.Equal(new Wind(9, 180), result.Value);
    }

    [Fact]
    public async Task Resolve_HourMissingInForecast_ReturnsOutsideForecastError()
    {
        var resolver = new WindResolver(Forecast());

        var result = await resolver.Resolve(
            Mission(), new RouteRequestDto(WindMode.WithWind, null, null, null), Hour.AddHours(5));

        Assert.True(result.IsError);
        Assert.Equal("DepartureOutsideForecast", result.FirstError.Code);
    }

    [Fact]
    public async Task Resolve_ProviderFailure_PropagatesError()
    {
        var failing = new StubProvider(Error.Failure("WeatherServiceUnavailable", "down"));
        var resolver = new WindResolver(failing);

        var result = await resolver.Resolve(
            Mission(), new RouteRequestDto(WindMode.WithWind, null, null, null), Hour);

        Assert.True(result.IsError);
        Assert.Equal("WeatherServiceUnavailable", result.FirstError.Code);
    }
}
