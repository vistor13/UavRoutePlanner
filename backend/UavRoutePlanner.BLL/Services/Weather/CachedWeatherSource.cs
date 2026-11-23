using Microsoft.Extensions.Options;
using UavRoutePlanner.BLL.Interfaces;
using UavRoutePlanner.BLL.Models.Options;
using UavRoutePlanner.BLL.Models.Weather;
using UavRoutePlanner.DAL.Entities;
using UavRoutePlanner.DAL.Interfaces;

namespace UavRoutePlanner.BLL.Services;

public class CachedWeatherSource(
    IWeatherSource inner,
    IWeatherForecastRepository forecastRepository,
    IOptions<OpenMeteoOptions> options,
    TimeProvider timeProvider) : IWeatherSource
{
    private const int MinCachedHours = 24;

    private readonly OpenMeteoOptions _options = options.Value;

    public IReadOnlyList<int> LevelsM => inner.LevelsM;

    public async Task<List<WindSample>?> Fetch(
        double latitude, double longitude, DateTime fromUtc, CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var toUtc = fromUtc.AddDays(_options.ForecastDays);

        var cached = await LoadCache(latitude, longitude, fromUtc, toUtc, ct);

        if (IsFresh(cached, now))
            return cached.Values.SelectMany(rows => rows).Select(ToSample).ToList();

        var fetched = await inner.Fetch(latitude, longitude, fromUtc, ct);
        if (fetched is null)
            return null;

        var rows = fetched.Select(s => new WeatherForecastEntity
        {
            Latitude = latitude,
            Longitude = longitude,
            ForecastTimeUtc = s.TimeUtc,
            HeightM = s.HeightM,
            WindSpeedMs = s.SpeedMs,
            WindDirectionFromDeg = s.DirectionFromDeg,
            FetchedAtUtc = now
        }).ToList();

        await forecastRepository.ReplaceFrom(latitude, longitude, fromUtc, rows, ct);

        return fetched;
    }

    private async Task<Dictionary<int, List<WeatherForecastEntity>>> LoadCache(
        double latitude, double longitude, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var result = new Dictionary<int, List<WeatherForecastEntity>>();
        foreach (var level in inner.LevelsM)
            result[level] = await forecastRepository.GetRangeAsync(latitude, longitude, level, fromUtc, toUtc, ct);

        return result;
    }

    private bool IsFresh(Dictionary<int, List<WeatherForecastEntity>> byLevel, DateTime now) =>
        byLevel.Values.All(rows =>
            rows.Count >= MinCachedHours
            && rows.All(r => now - r.FetchedAtUtc < TimeSpan.FromMinutes(_options.CacheMinutes)));

    private static WindSample ToSample(WeatherForecastEntity row) =>
        new(row.ForecastTimeUtc, row.HeightM, row.WindSpeedMs, row.WindDirectionFromDeg);
}
