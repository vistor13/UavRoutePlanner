using ErrorOr;
using UavRoutePlanner.BLL.Interfaces;
using UavRoutePlanner.BLL.Models.Geo;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.BLL.Services.Common;
using Errors = UavRoutePlanner.BLL.Messages.Messages.Error;

namespace UavRoutePlanner.BLL.Services;

public class HourlyWindProvider(IWeatherSource source, TimeProvider timeProvider) : IHourlyWindProvider
{
    private const double MaxAltitudeM = 180;

    public const int CoordinateDecimals = 2;

    public async Task<ErrorOr<List<HourlyWind>>> GetHourlyWind(
        GeoPoint point, double altitudeM, CancellationToken ct = default)
    {
        if (!double.IsFinite(point.Latitude) || !double.IsFinite(point.Longitude)
            || point.Latitude is < -90 or > 90 || point.Longitude is < -180 or > 180)
            return Error.Validation("CoordinatesOutOfRange", Errors.CoordinatesOutOfRange);

        if (!double.IsFinite(altitudeM) || altitudeM is <= 0 or > MaxAltitudeM)
            return Error.Validation("AltitudeOutOfRange", Errors.AltitudeOutOfRange);

        var lat = Math.Round(point.Latitude, CoordinateDecimals);
        var lon = Math.Round(point.Longitude, CoordinateDecimals);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var fromUtc = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);

        var samples = await source.Fetch(lat, lon, fromUtc, ct);
        if (samples is null)
            return Error.Failure("WeatherServiceUnavailable", Errors.WeatherServiceUnavailable);

        var hours = BuildHourly(samples, altitudeM);

        return hours.Count == 0
            ? Error.Failure("WeatherServiceUnavailable", Errors.WeatherServiceUnavailable)
            : hours;
    }

    private List<HourlyWind> BuildHourly(List<WindSample> samples, double altitudeM)
    {
        var lookup = source.LevelsM.ToDictionary(
            l => l,
            l => samples.Where(s => s.HeightM == l).ToDictionary(s => s.TimeUtc));

        var commonTimes = lookup.Values
            .Select(d => d.Keys.AsEnumerable())
            .Aggregate((a, b) => a.Intersect(b))
            .OrderBy(t => t);

        return commonTimes
            .Select(time => new HourlyWind(
                time,
                WindProfile.AtAltitude(
                    source.LevelsM.Select(l => ((double)l, new Wind(
                        lookup[l][time].SpeedMs,
                        lookup[l][time].DirectionFromDeg))).ToList(),
                    altitudeM)))
            .ToList();
    }
}
