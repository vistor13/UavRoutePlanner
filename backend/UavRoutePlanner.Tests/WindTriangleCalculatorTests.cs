using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class WindTriangleCalculatorTests
{
    private static readonly GeoPoint From = new(50.0, 30.0);
    private static readonly GeoPoint ToNorth = new(51.0, 30.0);

    private readonly WindTriangleCalculator _calculator = new();

    [Fact]
    public void CalculateLeg_NoWind_GroundSpeedEqualsAirspeed()
    {
        var result = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(0, 0));

        Assert.False(result.IsError);
        Assert.Equal(20, result.Value.GroundSpeedMs, 9);
        Assert.Equal(result.Value.TrackDeg, result.Value.HeadingDeg, 9);
        Assert.Equal(result.Value.DistanceM / 20, result.Value.TimeS, 6);
    }

    [Fact]
    public void CalculateLeg_Tailwind_IncreasesGroundSpeed()
    {
        var result = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(5, 180));

        Assert.Equal(25, result.Value.GroundSpeedMs, 6);
    }

    [Fact]
    public void CalculateLeg_Headwind_DecreasesGroundSpeed()
    {
        var result = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(5, 0));

        Assert.Equal(15, result.Value.GroundSpeedMs, 6);
    }

    [Fact]
    public void CalculateLeg_Crosswind_TurnsHeadingIntoWind()
    {
        var result = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(5, 90));

        var expectedCorrection = Math.Asin(5.0 / 20.0) * 180.0 / Math.PI;
        Assert.Equal(expectedCorrection, result.Value.CorrectionDeg, 6);
        Assert.Equal(Math.Sqrt(20 * 20 - 5 * 5), result.Value.GroundSpeedMs, 6);
    }

    [Fact]
    public void CalculateLeg_HeadwindTakesLongerThanTailwind()
    {
        var head = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(5, 0));
        var tail = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(5, 180));

        Assert.True(head.Value.TimeS > tail.Value.TimeS);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void CalculateLeg_NonPositiveAirspeed_ReturnsError(double airspeed)
    {
        var result = _calculator.CalculateLeg(From, ToNorth, airspeed, new Wind(0, 0));

        Assert.True(result.IsError);
        Assert.Equal("AirspeedNotPositive", result.FirstError.Code);
    }

    [Fact]
    public void CalculateLeg_NegativeWindSpeed_ReturnsError()
    {
        var result = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(-1, 0));

        Assert.True(result.IsError);
        Assert.Equal("WindSpeedNegative", result.FirstError.Code);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(25)]
    public void CalculateLeg_WindNotBelowAirspeed_ReturnsError(double windSpeed)
    {
        var result = _calculator.CalculateLeg(From, ToNorth, 20, new Wind(windSpeed, 0));

        Assert.True(result.IsError);
        Assert.Equal("WindExceedsAirspeed", result.FirstError.Code);
    }

    [Fact]
    public void CalculateLeg_CoincidingPoints_ReturnsError()
    {
        var result = _calculator.CalculateLeg(From, From, 20, new Wind(0, 0));

        Assert.True(result.IsError);
        Assert.Equal("PointsCoincide", result.FirstError.Code);
    }
}
