using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Services.Common;

namespace UavRoutePlanner.Tests;

public class GeoMathTests
{
    [Fact]
    public void DistanceM_OneDegreeOfLatitude_IsAbout111Km()
    {
        var distance = GeoMath.DistanceM(new GeoPoint(0, 0), new GeoPoint(1, 0));

        Assert.InRange(distance, 111_100, 111_300);
    }

    [Fact]
    public void DistanceM_SamePoint_IsZero()
    {
        var point = new GeoPoint(50.45, 30.52);

        Assert.Equal(0, GeoMath.DistanceM(point, point), 6);
    }

    [Fact]
    public void DistanceM_IsSymmetric()
    {
        var a = new GeoPoint(50.45, 30.52);
        var b = new GeoPoint(49.84, 24.03);

        Assert.Equal(GeoMath.DistanceM(a, b), GeoMath.DistanceM(b, a), 6);
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 90)]
    [InlineData(-1, 0, 180)]
    [InlineData(0, -1, 270)]
    public void InitialBearingDeg_CardinalDirections(double lat, double lon, double expected)
    {
        var bearing = GeoMath.InitialBearingDeg(new GeoPoint(0, 0), new GeoPoint(lat, lon));

        Assert.Equal(expected, bearing, 6);
    }

    [Theory]
    [InlineData(-10, 350)]
    [InlineData(370, 10)]
    [InlineData(360, 0)]
    [InlineData(0, 0)]
    public void Normalize360_BringsAngleToRange(double input, double expected)
    {
        Assert.Equal(expected, GeoMath.Normalize360(input), 9);
    }

    [Theory]
    [InlineData(190, -170)]
    [InlineData(-190, 170)]
    [InlineData(180, 180)]
    [InlineData(-90, -90)]
    public void Normalize180_BringsAngleToRange(double input, double expected)
    {
        Assert.Equal(expected, GeoMath.Normalize180(input), 9);
    }
}
