using UavRoutePlanner.BLL.Services.Common;
using UavRoutePlanner.DAL.Entities;
using UavRoutePlanner.DAL.Entities.CommonEntity;

namespace UavRoutePlanner.Tests;

public class MissionGeometryTests
{
    private static MissionEntity Mission(double maxTimeMin, double reservePercent) => new()
    {
        Start = new GeoPointEntity { Latitude = 50.0, Longitude = 30.0 },
        Finish = new GeoPointEntity { Latitude = 52.0, Longitude = 34.0 },
        Uav = new UavParametersEntity { MaxFlightTimeMin = maxTimeMin, ReservePercent = reservePercent },
        Objects =
        [
            new SurveyObjectEntity { Latitude = 51.0, Longitude = 32.0 },
            new SurveyObjectEntity { Latitude = 51.0, Longitude = 32.0 }
        ]
    };

    [Fact]
    public void GetCenter_ReturnsAverageOfAllPoints()
    {
        var center = Mission(30, 20).GetCenter();

        Assert.Equal(51.0, center.Latitude, 6);
        Assert.Equal(32.0, center.Longitude, 6);
    }

    [Fact]
    public void GetCenter_SingleObject_IncludesStartAndFinish()
    {
        var mission = Mission(30, 20);
        mission.Objects = [new SurveyObjectEntity { Latitude = 51.0, Longitude = 32.0 }];

        var center = mission.GetCenter();

        Assert.Equal(51.0, center.Latitude, 6);
        Assert.Equal(32.0, center.Longitude, 6);
    }

    [Fact]
    public void GetTimeLimitS_SubtractsReserve()
    {
        Assert.Equal(1440.0, Mission(30, 20).GetTimeLimitS(), 6);
    }

    [Fact]
    public void GetTimeLimitS_ZeroReserve_EqualsFullFlightTime()
    {
        Assert.Equal(1800.0, Mission(30, 0).GetTimeLimitS(), 6);
    }
}
