using UavRoutePlanner.BLL.Algorithm;
using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class TimeMatrixBuilderTests
{
    private readonly TimeMatrixBuilder _builder = new(new WindTriangleCalculator());

    private static readonly List<GeoPoint> Points =
    [
        new(50.00, 30.00),
        new(50.05, 30.05),
        new(50.10, 30.00)
    ];

    [Fact]
    public void Build_ReturnsSquareMatrixWithZeroDiagonal()
    {
        var result = _builder.Build(Points, 15, new Wind(0, 0));

        Assert.False(result.IsError);
        Assert.Equal(3, result.Value.Times.GetLength(0));
        Assert.Equal(3, result.Value.Times.GetLength(1));
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(0, result.Value.Times[i, i]);
            Assert.Null(result.Value.Legs[i, i]);
        }
    }

    [Fact]
    public void Build_NoWind_MatrixIsSymmetric()
    {
        var result = _builder.Build(Points, 15, new Wind(0, 0));

        Assert.Equal(result.Value.Times[0, 2], result.Value.Times[2, 0], 6);
    }

    [Fact]
    public void Build_WithWind_MatrixIsAsymmetric()
    {
        var result = _builder.Build(Points, 15, new Wind(6, 0));

        Assert.NotEqual(result.Value.Times[0, 2], result.Value.Times[2, 0]);
    }

    [Fact]
    public void Build_CoincidingPoints_AreSkipped()
    {
        List<GeoPoint> points = [new(50.0, 30.0), new(50.0, 30.0), new(50.1, 30.0)];

        var result = _builder.Build(points, 15, new Wind(0, 0));

        Assert.False(result.IsError);
        Assert.Equal(0, result.Value.Times[0, 1]);
        Assert.Null(result.Value.Legs[0, 1]);
    }

    [Fact]
    public void Build_WindExceedsAirspeed_ReturnsError()
    {
        var result = _builder.Build(Points, 15, new Wind(20, 0));

        Assert.True(result.IsError);
    }
}
