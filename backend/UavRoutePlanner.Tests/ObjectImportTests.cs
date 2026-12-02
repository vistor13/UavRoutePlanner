using UavRoutePlanner.BLL.Models.Dto.Import;
using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class ObjectImportTests
{
    private readonly ObjectImportService _service =
        new([new CsvObjectFileParser(), new GeoJsonObjectFileParser()]);

    private static ObjectImportRequestDto Request(string fileName, string content) => new(fileName, content);

    [Fact]
    public void Parse_CsvWithHeader_ReadsNamesAndCoordinates()
    {
        var result = _service.Parse(Request("points.csv", "name,lat,lon\nTower,50.45,30.52\nBridge,50.46,30.53\n"));

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Objects.Count);
        Assert.Equal("Tower", result.Value.Objects[0].Name);
        Assert.Equal(50.45, result.Value.Objects[0].Latitude, 6);
        Assert.Equal(30.53, result.Value.Objects[1].Longitude, 6);
        Assert.Empty(result.Value.Errors);
    }

    [Fact]
    public void Parse_CsvWithoutHeader_ThreeColumns_UsesNameLatLon()
    {
        var result = _service.Parse(Request("p.csv", "Tower,50.45,30.52\n"));

        Assert.Equal("Tower", result.Value.Objects[0].Name);
        Assert.Equal(50.45, result.Value.Objects[0].Latitude, 6);
    }

    [Fact]
    public void Parse_CsvWithoutHeader_TwoColumns_GeneratesName()
    {
        var result = _service.Parse(Request("p.csv", "50.45,30.52\n50.46,30.53\n"));

        Assert.Equal(2, result.Value.Objects.Count);
        Assert.Equal("Об'єкт 1", result.Value.Objects[0].Name);
        Assert.Equal("Об'єкт 2", result.Value.Objects[1].Name);
    }

    [Fact]
    public void Parse_CsvSemicolonWithDecimalComma_ReadsNumbers()
    {
        var result = _service.Parse(Request("p.csv", "name;lat;lon\nTower;50,45;30,52\n"));

        Assert.Equal(50.45, result.Value.Objects[0].Latitude, 6);
        Assert.Equal(30.52, result.Value.Objects[0].Longitude, 6);
    }

    [Fact]
    public void Parse_CsvUkrainianHeaders_AreRecognized()
    {
        var result = _service.Parse(Request("p.csv", "назва;широта;довгота\nВежа;50,45;30,52\n"));

        Assert.Equal("Вежа", result.Value.Objects[0].Name);
    }

    [Fact]
    public void Parse_CsvWithBomAndCrLf_ReadsRows()
    {
        var result = _service.Parse(Request("p.csv", "﻿name,lat,lon\r\nTower,50.45,30.52\r\n"));

        Assert.Single(result.Value.Objects);
    }

    [Fact]
    public void Parse_CsvQuotedNameWithComma_KeepsWholeName()
    {
        var result = _service.Parse(Request("p.csv", "name,lat,lon\n\"Tower, north\",50.45,30.52\n"));

        Assert.Equal("Tower, north", result.Value.Objects[0].Name);
    }

    [Fact]
    public void Parse_CsvCommentsAndEmptyLines_AreSkipped()
    {
        var result = _service.Parse(Request("p.csv", "# comment\n\nname,lat,lon\nTower,50.45,30.52\n"));

        Assert.Single(result.Value.Objects);
        Assert.Empty(result.Value.Errors);
    }

    [Fact]
    public void Parse_CsvUnknownHeader_ReturnsError()
    {
        var result = _service.Parse(Request("p.csv", "a,b,c\n1,2,3\n"));

        Assert.True(result.IsError);
        Assert.Equal("ImportHeaderUnknown", result.FirstError.Code);
    }

    [Fact]
    public void Parse_CsvNotANumber_ReportsLineError()
    {
        var result = _service.Parse(Request("p.csv", "name,lat,lon\nTower,abc,30.52\nBridge,50.46,30.53\n"));

        Assert.Single(result.Value.Objects);
        Assert.Equal(2, Assert.Single(result.Value.Errors).Line);
    }

    [Fact]
    public void Parse_CsvRowTooShort_ReportsLineError()
    {
        var result = _service.Parse(Request("p.csv", "name,lat,lon\nTower,50.45\n"));

        Assert.Empty(result.Value.Objects);
        Assert.Equal(2, Assert.Single(result.Value.Errors).Line);
    }

    [Fact]
    public void Parse_CoordinatesOutOfRange_ReportsError()
    {
        var result = _service.Parse(Request("p.csv", "name,lat,lon\nTower,95,30\n"));

        Assert.Empty(result.Value.Objects);
        Assert.Single(result.Value.Errors);
    }

    [Fact]
    public void Parse_SwappedCoordinates_ReportsSwappedHint()
    {
        var result = _service.Parse(Request("p.csv", "name,lat,lon\nTower,120,45\n"));

        Assert.Empty(result.Value.Objects);
        Assert.Contains("swap", Assert.Single(result.Value.Errors).Message.ToLowerInvariant());
    }

    [Fact]
    public void Parse_DuplicatePoint_ReportsDuplicate()
    {
        var result = _service.Parse(Request("p.csv", "name,lat,lon\nA,50.45,30.52\nB,50.45,30.52\n"));

        Assert.Single(result.Value.Objects);
        Assert.Single(result.Value.Errors);
    }

    [Fact]
    public void Parse_MoreThan100Objects_KeepsFirst100AndReportsLimitOnce()
    {
        var rows = string.Join("\n", Enumerable.Range(0, 105).Select(i => FormattableString.Invariant($"O{i},{40 + i * 0.01:F4},30.0")));

        var result = _service.Parse(Request("p.csv", "name,lat,lon\n" + rows));

        Assert.Equal(100, result.Value.Objects.Count);
        Assert.Single(result.Value.Errors);
    }

    [Fact]
    public void Parse_NameLongerThan200_ReportsError()
    {
        var result = _service.Parse(Request("p.csv", $"name,lat,lon\n{new string('x', 201)},50.45,30.52\n"));

        Assert.Empty(result.Value.Objects);
        Assert.Single(result.Value.Errors);
    }

    [Fact]
    public void Parse_GeoJsonFeatureCollection_ReadsPointsAndSwapsAxes()
    {
        const string json = """
            {"type":"FeatureCollection","features":[
              {"type":"Feature","properties":{"name":"Tower"},"geometry":{"type":"Point","coordinates":[30.52,50.45]}},
              {"type":"Feature","properties":{},"geometry":{"type":"Point","coordinates":[30.53,50.46]}}
            ]}
            """;

        var result = _service.Parse(Request("points.geojson", json));

        Assert.Equal(2, result.Value.Objects.Count);
        Assert.Equal("Tower", result.Value.Objects[0].Name);
        Assert.Equal(50.45, result.Value.Objects[0].Latitude, 6);
        Assert.Equal(30.52, result.Value.Objects[0].Longitude, 6);
    }

    [Fact]
    public void Parse_GeoJsonSinglePointGeometry_IsAccepted()
    {
        var result = _service.Parse(Request("p.json", """{"type":"Point","coordinates":[30.52,50.45]}"""));

        Assert.Single(result.Value.Objects);
    }

    [Fact]
    public void Parse_GeoJsonMultiPoint_ReadsEachPosition()
    {
        var result = _service.Parse(Request("p.geojson",
            """{"type":"MultiPoint","coordinates":[[30.52,50.45],[30.53,50.46]]}"""));

        Assert.Equal(2, result.Value.Objects.Count);
    }

    [Fact]
    public void Parse_GeoJsonUnsupportedGeometry_ReportsError()
    {
        var result = _service.Parse(Request("p.geojson",
            """{"type":"FeatureCollection","features":[{"type":"Feature","geometry":{"type":"LineString","coordinates":[[30,50],[31,51]]}}]}"""));

        Assert.Empty(result.Value.Objects);
        Assert.Single(result.Value.Errors);
    }

    [Fact]
    public void Parse_GeoJsonFeatureWithoutGeometry_ReportsError()
    {
        var result = _service.Parse(Request("p.geojson",
            """{"type":"FeatureCollection","features":[{"type":"Feature","properties":{}}]}"""));

        Assert.Single(result.Value.Errors);
    }

    [Fact]
    public void Parse_InvalidJson_ReturnsInvalidJsonError()
    {
        var result = _service.Parse(Request("p.geojson", "{ not json"));

        Assert.True(result.IsError);
        Assert.Equal("ImportInvalidJson", result.FirstError.Code);
    }

    [Fact]
    public void Parse_EmptyContent_ReturnsEmptyError()
    {
        var result = _service.Parse(Request("p.csv", "   "));

        Assert.True(result.IsError);
        Assert.Equal("ImportEmpty", result.FirstError.Code);
    }

    [Fact]
    public void Parse_ContentLargerThanLimit_ReturnsTooLargeError()
    {
        var result = _service.Parse(Request("p.csv", new string('a', 1_000_001)));

        Assert.True(result.IsError);
        Assert.Equal("ImportTooLarge", result.FirstError.Code);
    }

    [Fact]
    public void Parse_OnlyCommentsInCsv_ReportsNoObjects()
    {
        var result = _service.Parse(Request("p.csv", "# nothing here\n"));

        Assert.Empty(result.Value.Objects);
        Assert.Single(result.Value.Errors);
    }

    [Fact]
    public void Parse_UnknownExtensionWithJsonBody_UsesGeoJsonParser()
    {
        var result = _service.Parse(Request("data.dat", """{"type":"Point","coordinates":[30.52,50.45]}"""));

        Assert.Single(result.Value.Objects);
    }

    [Fact]
    public void Parse_UnknownExtensionWithCsvBody_UsesCsvParser()
    {
        var result = _service.Parse(Request("data.dat", "name,lat,lon\nA,50.45,30.52\n"));

        Assert.Single(result.Value.Objects);
    }

    [Fact]
    public void Parse_NoParsers_ReturnsUnsupportedFormatError()
    {
        var result = new ObjectImportService([]).Parse(Request("p.csv", "a"));

        Assert.True(result.IsError);
        Assert.Equal("ImportFormatUnsupported", result.FirstError.Code);
    }

    [Theory]
    [InlineData("a.csv", true, false)]
    [InlineData("a.txt", true, false)]
    [InlineData("a.geojson", false, true)]
    [InlineData("a.json", false, true)]
    public void CanParse_ByExtension_SelectsMatchingParser(string file, bool csv, bool geoJson)
    {
        Assert.Equal(csv, new CsvObjectFileParser().CanParse(file, "x"));
        Assert.Equal(geoJson, new GeoJsonObjectFileParser().CanParse(file, "x"));
    }
}
