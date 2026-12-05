using System.Text.Json;
using SolarShade.Calibration.Solver;
using SolarShade.Calibration.Validation;
using SolarShade.Core.Models;
using Xunit;

namespace SolarShade.Calibration.Tests;

public sealed class VincentFourSiteCalibrationTests
{
    [Theory]
    [InlineData(1, 11, 4.71, 185.84, 2)]
    [InlineData(2, 12, 2.26, 186.66, 2)]
    [InlineData(3, 12, 2.58, 183.447, 3)]
    [InlineData(4, 13, 1.30, 174.88, 2)]
    public void AcceptedBoardCornersReproduceTheReportedFit(
        int site, int acceptedBoards, double rmsePixels, double fullFieldDegrees, int fieldPrecision)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "VincentFourSites", $"site-{site}.json");
        using var file = File.OpenRead(path);
        var observations = JsonSerializer.Deserialize<CalibrationObservationDocument>(file)
            ?? throw new InvalidDataException($"Missing checkerboard observations for site {site}.");
        Assert.Equal(new[] { 6, 9 }, observations.InnerCornersColumnsRows);
        Assert.Equal(22.7, observations.SquareSizeMillimetres);

        var fit = new OmniCalibrator().Solve(observations);
        var validation = new OmniCalibrationValidator().Validate(observations, fit.ToReferenceSolution(observations));
        var profile = fit.ToCalibrationResult(observations, validation.Metrics);

        Assert.Equal(acceptedBoards, profile.UsedImageCount);
        Assert.Equal(acceptedBoards * 54, validation.Metrics.PointCount);
        Assert.Equal(rmsePixels, profile.RmsError!.Value, 2);
        Assert.Equal(fullFieldDegrees, 2 * profile.MaximumIncidentAngleDegrees, fieldPrecision);
    }
}
