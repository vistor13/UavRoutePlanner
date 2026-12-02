using UavRoutePlanner.DAL.Entities.CommonEntity;

namespace UavRoutePlanner.DAL.Entities;

public class RouteLegEntity : BaseEntity
{
    public int Order { get; set; }

    public string PointName { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    public double DistanceM { get; set; }
    public double TrackDeg { get; set; }
    public double HeadingDeg { get; set; }
    public double GroundSpeedMs { get; set; }
    public double TimeS { get; set; }

    public long RouteResultId { get; set; }
    public RouteResultEntity RouteResult { get; set; } = null!;
}
