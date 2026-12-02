using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services.Common;

namespace UavRoutePlanner.Tests;

public class WindProfileTests
{
    private static readonly IReadOnlyList<(double HeightM, Wind Wind)> Levels =
    [
        (10, new Wind(4, 90)),
        (110, new Wind(8, 90))
    ];

    [Fact]
    public void AtAltitude_BelowLowestLevel_ReturnsLowestLevelWind()
    {
        var wind = WindProfile.AtAltitude(Levels, 2);

        Assert.Equal(new Wind(4, 90), wind);
    }

    [Fact]
    public void AtAltitude_AboveHighestLevel_ReturnsHighestLevelWind()
    {
        var wind = WindProfile.AtAltitude(Levels, 500);

        Assert.Equal(new Wind(8, 90), wind);
    }

    [Fact]
    public void AtAltitude_BetweenLevels_InterpolatesSpeed()
    {
        var wind = WindProfile.AtAltitude(Levels, 60);

        Assert.Equal(6, wind.SpeedMs, 9);
        Assert.Equal(90, wind.DirectionFromDeg, 9);
    }

    [Fact]
    public void AtAltitude_OppositeWinds_CancelOut()
    {
        IReadOnlyList<(double HeightM, Wind Wind)> levels =
        [
            (10, new Wind(5, 0)),
            (110, new Wind(5, 180))
        ];

        var wind = WindProfile.AtAltitude(levels, 60);

        Assert.Equal(0, wind.SpeedMs, 9);
    }

    [Fact]
    public void AtAltitude_UnorderedLevels_AreSortedByHeight()
    {
        IReadOnlyList<(double HeightM, Wind Wind)> levels =
        [
            (110, new Wind(8, 90)),
            (10, new Wind(4, 90))
        ];

        var wind = WindProfile.AtAltitude(levels, 60);

        Assert.Equal(6, wind.SpeedMs, 9);
    }

    [Fact]
    public void AtAltitude_NoLevels_Throws()
    {
        Assert.Throws<ArgumentException>(() => WindProfile.AtAltitude([], 100));
    }
}
