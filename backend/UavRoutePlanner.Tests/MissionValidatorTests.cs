using UavRoutePlanner.BLL.Models.Dto.Mission;
using UavRoutePlanner.BLL.Services;

namespace UavRoutePlanner.Tests;

public class MissionValidatorTests
{
    private readonly MissionValidator _validator = new();

    private static MissionInputDto Valid() => new(
        "Mission",
        new GeoPointDto(50.00, 30.00),
        new GeoPointDto(50.00, 30.10),
        1,
        [
            new SurveyObjectInputDto("A", 50.01, 30.02),
            new SurveyObjectInputDto("B", 50.02, 30.04)
        ],
        null);

    [Fact]
    public void Validate_CorrectInput_ReturnsNull()
    {
        Assert.Null(_validator.Validate(Valid()));
    }

    [Fact]
    public void Validate_CorrectInputWithAlgorithm_ReturnsNull()
    {
        var input = Valid() with { Algorithm = AlgorithmSettingsDto.Default };

        Assert.Null(_validator.Validate(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyName_ReturnsMissionNameError(string name)
    {
        var error = _validator.Validate(Valid() with { Name = name });

        Assert.Equal("MissionName", error!.Value.Code);
    }

    [Fact]
    public void Validate_NameLongerThan200_ReturnsMissionNameError()
    {
        var error = _validator.Validate(Valid() with { Name = new string('a', 201) });

        Assert.Equal("MissionName", error!.Value.Code);
    }

    [Fact]
    public void Validate_NameOf200Characters_ReturnsNull()
    {
        Assert.Null(_validator.Validate(Valid() with { Name = new string('a', 200) }));
    }

    [Fact]
    public void Validate_MissingStart_ReturnsPointsMissingError()
    {
        var error = _validator.Validate(Valid() with { Start = null });

        Assert.Equal("MissionPointsMissing", error!.Value.Code);
    }

    [Fact]
    public void Validate_MissingFinish_ReturnsPointsMissingError()
    {
        var error = _validator.Validate(Valid() with { Finish = null });

        Assert.Equal("MissionPointsMissing", error!.Value.Code);
    }

    [Fact]
    public void Validate_NoObjects_ReturnsObjectsCountError()
    {
        var error = _validator.Validate(Valid() with { Objects = [] });

        Assert.Equal("MissionObjectsCount", error!.Value.Code);
    }

    [Fact]
    public void Validate_MoreThan100Objects_ReturnsObjectsCountError()
    {
        var objects = Enumerable.Range(0, 101)
            .Select(i => new SurveyObjectInputDto($"O{i}", 50.0 + i * 0.001, 30.0 + 0.5))
            .ToList();

        var error = _validator.Validate(Valid() with { Objects = objects });

        Assert.Equal("MissionObjectsCount", error!.Value.Code);
    }

    [Fact]
    public void Validate_Exactly100Objects_ReturnsNull()
    {
        var objects = Enumerable.Range(0, 100)
            .Select(i => new SurveyObjectInputDto($"O{i}", 50.0 + i * 0.001, 30.5))
            .ToList();

        var input = Valid() with
        {
            Objects = objects,
            Algorithm = new AlgorithmSettingsDto(1, 1, 0.1, 0.05, 5, 10)
        };

        Assert.Null(_validator.Validate(input));
    }

    [Theory]
    [InlineData(91.0, 30.0)]
    [InlineData(-91.0, 30.0)]
    [InlineData(50.0, 181.0)]
    [InlineData(50.0, -181.0)]
    [InlineData(double.NaN, 30.0)]
    [InlineData(50.0, double.PositiveInfinity)]
    public void Validate_StartOutOfRange_ReturnsCoordinatesError(double lat, double lon)
    {
        var error = _validator.Validate(Valid() with { Start = new GeoPointDto(lat, lon) });

        Assert.Equal("CoordinatesOutOfRange", error!.Value.Code);
    }

    [Fact]
    public void Validate_FinishOutOfRange_ReturnsCoordinatesError()
    {
        var error = _validator.Validate(Valid() with { Finish = new GeoPointDto(95, 30) });

        Assert.Equal("CoordinatesOutOfRange", error!.Value.Code);
    }

    [Fact]
    public void Validate_ObjectOutOfRange_ReturnsCoordinatesError()
    {
        var input = Valid() with
        {
            Objects = [new SurveyObjectInputDto("A", 50.01, 200)]
        };

        Assert.Equal("CoordinatesOutOfRange", _validator.Validate(input)!.Value.Code);
    }

    [Fact]
    public void Validate_ObjectNameLongerThan200_ReturnsNameTooLongError()
    {
        var input = Valid() with
        {
            Objects = [new SurveyObjectInputDto(new string('x', 201), 50.01, 30.02)]
        };

        Assert.Equal("ObjectNameTooLong", _validator.Validate(input)!.Value.Code);
    }

    [Fact]
    public void Validate_ObjectCoincidesWithStart_ReturnsCoincideError()
    {
        var input = Valid() with
        {
            Objects = [new SurveyObjectInputDto("A", 50.00, 30.00)]
        };

        Assert.Equal("ObjectsCoincide", _validator.Validate(input)!.Value.Code);
    }

    [Fact]
    public void Validate_ObjectCoincidesWithFinish_ReturnsCoincideError()
    {
        var input = Valid() with
        {
            Objects = [new SurveyObjectInputDto("A", 50.00, 30.10)]
        };

        Assert.Equal("ObjectsCoincide", _validator.Validate(input)!.Value.Code);
    }

    [Fact]
    public void Validate_TwoObjectsCoincide_ReturnsCoincideError()
    {
        var input = Valid() with
        {
            Objects =
            [
                new SurveyObjectInputDto("A", 50.01, 30.02),
                new SurveyObjectInputDto("B", 50.01, 30.02)
            ]
        };

        Assert.Equal("ObjectsCoincide", _validator.Validate(input)!.Value.Code);
    }

    [Fact]
    public void Validate_StartEqualsFinish_IsAllowed()
    {
        var input = Valid() with { Finish = new GeoPointDto(50.00, 30.00) };

        Assert.Null(_validator.Validate(input));
    }

    [Theory]
    [InlineData(-0.1, 1.0, 0.1, 0.05, 10, 10)]
    [InlineData(1.0, -0.1, 0.1, 0.05, 10, 10)]
    [InlineData(1.0, 1.0, 0.0, 0.05, 10, 10)]
    [InlineData(1.0, 1.0, 1.0, 0.05, 10, 10)]
    [InlineData(1.0, 1.0, 0.1, 0.0, 10, 10)]
    [InlineData(1.0, 1.0, 0.1, 0.05, 0, 10)]
    [InlineData(1.0, 1.0, 0.1, 0.05, 501, 10)]
    [InlineData(1.0, 1.0, 0.1, 0.05, 10, 0)]
    [InlineData(1.0, 1.0, 0.1, 0.05, 10, 5001)]
    public void Validate_InvalidAlgorithm_ReturnsAlgorithmError(
        double alpha, double beta, double evaporation, double deposit, int ants, int iterations)
    {
        var input = Valid() with
        {
            Algorithm = new AlgorithmSettingsDto(alpha, beta, evaporation, deposit, ants, iterations)
        };

        Assert.Equal("AlgorithmParameters", _validator.Validate(input)!.Value.Code);
    }

    [Fact]
    public void Validate_AlgorithmWithNaN_ReturnsAlgorithmError()
    {
        var input = Valid() with
        {
            Algorithm = new AlgorithmSettingsDto(double.NaN, 1, 0.1, 0.05, 10, 10)
        };

        Assert.Equal("AlgorithmParameters", _validator.Validate(input)!.Value.Code);
    }

    [Fact]
    public void Validate_TooHeavyComputation_ReturnsTooHeavyError()
    {
        var objects = Enumerable.Range(0, 100)
            .Select(i => new SurveyObjectInputDto($"O{i}", 50.0 + i * 0.001, 30.5))
            .ToList();

        var input = Valid() with
        {
            Objects = objects,
            Algorithm = new AlgorithmSettingsDto(1, 1, 0.1, 0.05, 500, 5000)
        };

        Assert.Equal("AlgorithmTooHeavy", _validator.Validate(input)!.Value.Code);
    }
}
