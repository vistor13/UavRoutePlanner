using System.Text;
using System.Text.Json;
using UavRoutePlanner.BLL.Models.Dto.Mission;
using UavRoutePlanner.BLL.Models.Dto.Route;
using UavRoutePlanner.BLL.Models.Flight;
using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class FlightTaskExportTests
{
    private static readonly DateTime Departure = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    private static MissionDto Mission() => new(
        7, "Mission", Departure,
        new GeoPointDto(50.0, 30.0), new GeoPointDto(50.0, 30.1),
        1, new UavParametersDto(15, 30, 20, 100), AlgorithmSettingsDto.Default,
        [], null);

    private static RouteResultDto Route(string firstName = "Tower") => new(
        3, 7, Departure, WindMode.WithWind, Departure, 6.5, 270,
        2, 3, 400.0, 1440.0,
        [
            new RouteLegDto(1, 1, firstName, 50.01, 30.02, 1500.0, 45.0, 50.0, 12.5, 120.0),
            new RouteLegDto(2, null, "Finish", 50.0, 30.1, 2500.0, 90.0, 92.0, 14.0, 180.0)
        ],
        [new SkippedObjectDto(3, "Far", 51.0, 31.0)]);

    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    [Fact]
    public void Csv_StartsWithBomAndHeader()
    {
        var file = new CsvFlightTaskFormatter().Create(Mission(), Route());

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, file.Content.Take(3).ToArray());
        Assert.Contains("Order,Point,Latitude,Longitude,DistanceM,TrackDeg,HeadingDeg,GroundSpeedMs,TimeS", Text(file.Content));
    }

    [Fact]
    public void Csv_FileNameAndContentType()
    {
        var file = new CsvFlightTaskFormatter().Create(Mission(), Route());

        Assert.Equal("route_7_3.csv", file.FileName);
        Assert.Equal("text/csv; charset=utf-8", file.ContentType);
    }

    [Fact]
    public void Csv_ContainsRowPerLegAndTotalRow()
    {
        var text = Text(new CsvFlightTaskFormatter().Create(Mission(), Route()).Content);
        var lines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(4, lines.Length);
        Assert.Equal("1,Tower,50.010000,30.020000,1500.0,45.0,50.0,12.50,120.0", lines[1]);
        Assert.Equal("Total,,,,4000.0,,,,400.0", lines[3]);
    }

    [Fact]
    public void Csv_NumbersUseInvariantCulture()
    {
        var text = Text(new CsvFlightTaskFormatter().Create(Mission(), Route()).Content);

        Assert.DoesNotContain("50,010000", text);
    }

    [Theory]
    [InlineData("=SUM(A1)", "'=SUM(A1)")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@cmd", "'@cmd")]
    public void Csv_FormulaPrefix_IsNeutralized(string name, string expected)
    {
        var text = Text(new CsvFlightTaskFormatter().Create(Mission(), Route(name)).Content);

        Assert.Contains("," + expected + ",", text);
    }

    [Fact]
    public void Csv_NameWithCommaAndQuote_IsEscaped()
    {
        var text = Text(new CsvFlightTaskFormatter().Create(Mission(), Route("A, \"B\"")).Content);

        Assert.Contains("\"A, \"\"B\"\"\"", text);
    }

    [Fact]
    public void GeoJson_IsValidFeatureCollectionWithRouteLine()
    {
        var file = new GeoJsonFlightTaskFormatter().Create(Mission(), Route());

        using var document = JsonDocument.Parse(file.Content);
        var root = document.RootElement;
        var features = root.GetProperty("features");

        Assert.Equal("FeatureCollection", root.GetProperty("type").GetString());
        Assert.Equal("LineString", features[0].GetProperty("geometry").GetProperty("type").GetString());
        Assert.Equal(3, features[0].GetProperty("geometry").GetProperty("coordinates").GetArrayLength());
        Assert.Equal("route_7_3.geojson", file.FileName);
        Assert.Equal("application/geo+json", file.ContentType);
    }

    [Fact]
    public void GeoJson_CoordinatesAreLongitudeFirst()
    {
        var file = new GeoJsonFlightTaskFormatter().Create(Mission(), Route());

        using var document = JsonDocument.Parse(file.Content);
        var first = document.RootElement.GetProperty("features")[0]
            .GetProperty("geometry").GetProperty("coordinates")[0];

        Assert.Equal(30.0, first[0].GetDouble(), 6);
        Assert.Equal(50.0, first[1].GetDouble(), 6);
    }

    [Fact]
    public void GeoJson_ContainsStartFinishAndSkippedObject()
    {
        var file = new GeoJsonFlightTaskFormatter().Create(Mission(), Route());

        using var document = JsonDocument.Parse(file.Content);
        var kinds = document.RootElement.GetProperty("features").EnumerateArray()
            .Select(f => f.GetProperty("properties").GetProperty("kind").GetString())
            .ToList();
        var skipped = document.RootElement.GetProperty("features").EnumerateArray()
            .Count(f => f.GetProperty("properties").TryGetProperty("skipped", out var s) && s.GetBoolean());

        Assert.Contains("start", kinds);
        Assert.Contains("finish", kinds);
        Assert.Equal(1, skipped);
        Assert.Equal(5, kinds.Count);
    }

    [Fact]
    public void GeoJson_RouteProperties_ContainWindAndTime()
    {
        var file = new GeoJsonFlightTaskFormatter().Create(Mission(), Route());

        using var document = JsonDocument.Parse(file.Content);
        var props = document.RootElement.GetProperty("features")[0].GetProperty("properties");

        Assert.Equal("WithWind", props.GetProperty("windMode").GetString());
        Assert.Equal(6.5, props.GetProperty("windSpeedMs").GetDouble(), 6);
        Assert.Equal(400.0, props.GetProperty("totalTimeS").GetDouble(), 6);
        Assert.Equal("2026-05-01T12:00:00Z", props.GetProperty("departureTimeUtc").GetString());
    }

    [Fact]
    public void Waypoints_HasHeaderAndExpectedRowCount()
    {
        var file = new WaypointsFlightTaskFormatter().Create(Mission(), Route());
        var lines = Text(file.Content).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("QGC WPL 110", lines[0]);
        Assert.Equal(1 + 2 + 1 + 1, lines.Length);
        Assert.Equal("route_7_3.waypoints", file.FileName);
    }

    [Fact]
    public void Waypoints_CommandsAreHomeTakeoffWaypointLand()
    {
        var lines = Text(new WaypointsFlightTaskFormatter().Create(Mission(), Route()).Content)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

        var commands = lines.Skip(1).Select(l => l.Split('\t')[3]).ToArray();

        Assert.Equal(new[] { "16", "22", "16", "21" }, commands);
    }

    [Fact]
    public void Waypoints_HomeIsCurrentAndUsesGlobalFrame()
    {
        var lines = Text(new WaypointsFlightTaskFormatter().Create(Mission(), Route()).Content)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var home = lines[1].Split('\t');

        Assert.Equal("0", home[0]);
        Assert.Equal("1", home[1]);
        Assert.Equal("0", home[2]);
    }

    [Fact]
    public void Waypoints_IntermediateRowUsesFlightAltitudeAndNextHeading()
    {
        var lines = Text(new WaypointsFlightTaskFormatter().Create(Mission(), Route()).Content)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var waypoint = lines[3].Split('\t');

        Assert.Equal("92.0", waypoint[7]);
        Assert.Equal("100.00", waypoint[10]);
    }

    [Fact]
    public void Waypoints_LandsAtFinishPoint()
    {
        var lines = Text(new WaypointsFlightTaskFormatter().Create(Mission(), Route()).Content)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var land = lines[^1].Split('\t');

        Assert.Equal("21", land[3]);
        Assert.Equal("50.0000000", land[8]);
        Assert.Equal("30.1000000", land[9]);
    }

    [Theory]
    [InlineData(ExportFormat.Csv, ".csv")]
    [InlineData(ExportFormat.GeoJson, ".geojson")]
    [InlineData(ExportFormat.Waypoints, ".waypoints")]
    public void Exporter_RoutesToMatchingFormatter(ExportFormat format, string extension)
    {
        var exporter = new FlightTaskExporter(
        [
            new CsvFlightTaskFormatter(),
            new GeoJsonFlightTaskFormatter(),
            new WaypointsFlightTaskFormatter()
        ]);

        var file = exporter.Export(Mission(), Route(), format);

        Assert.True(file.FileName.EndsWith(extension));
        Assert.True(file.Content.Length > 0);
    }

    [Fact]
    public void Exporter_UnknownFormat_Throws()
    {
        var exporter = new FlightTaskExporter([new CsvFlightTaskFormatter()]);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => exporter.Export(Mission(), Route(), ExportFormat.GeoJson));
    }
}
