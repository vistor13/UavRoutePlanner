using UavRoutePlanner.BLL.Models.Flight;

namespace UavRoutePlanner.Tests;

public class RouteQualityTests
{
    [Fact]
    public void IsBetterThan_MoreObjects_WinsEvenIfSlower()
    {
        Assert.True(new RouteQuality(5, 900).IsBetterThan(new RouteQuality(4, 500)));
    }

    [Fact]
    public void IsBetterThan_SameObjects_FasterWins()
    {
        Assert.True(new RouteQuality(5, 500).IsBetterThan(new RouteQuality(5, 900)));
    }

    [Fact]
    public void IsBetterThan_EqualQuality_IsNotBetter()
    {
        Assert.False(new RouteQuality(5, 500).IsBetterThan(new RouteQuality(5, 500)));
    }
}
