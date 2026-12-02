using UavRoutePlanner.BLL.Models.Dto.Mission;
using UavRoutePlanner.BLL.Models.Dto.Route;

namespace UavRoutePlanner.BLL.Interfaces;


public interface IFlightTaskFormatter
{
    ExportFormat Format { get; }

    ExportedFileDto Create(MissionDto mission, RouteResultDto route);
}
