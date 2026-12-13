using System.IO;
using SolarShade.Camera;
using SolarShade.Core.Models;
using SolarShade.Irradiance;
using SolarShade.Shading;
using SolarShade.SkyPhotoMasking;
using SolarShade.Desktop;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

[Collection("Manual update UI")]
public sealed class PelicanProjectionTests(ITestOutputHelper output)
{
    private static readonly string Fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Pelican");
    private static readonly SolarPositionModule Solar = new(new(43.56211301102519, 1.477605970001264, 0));
    private static readonly CameraPose Pose = CameraPose.FromImageBottom(180, 0, 0);

    // Independent visible scene-to-housing trace and the separate, frozen 0.3.22 detector result.
    private static readonly ImageDisk TracedRim = new(1551.380832768942, 1956.2935338025238, 1182.6348171428974);
    private static readonly ImageDisk HistoricalDisk = new(1390.625, 1946.8750953674316, 1166.0416920979817);

    [Fact]
    public void OpticalFieldRecoversAllDaylightComparedWithHistoricalAndTracedControls()
    {
        var mask = SkyMaskImporter.Import(Path.Combine(Fixture, "site.jpg"), Path.Combine(Fixture, "mask_FOV_180.png"));
        var fit = CameraProfileFiles.Load(Path.Combine(Fixture, "camera-profile.json"), mask.Width, mask.Height);
        var calibration = CalibrationRadialMap.WithApparentFullFov(fit.Calibration, 180);
        var disk = ImageDisk.FromFieldOfView(calibration);
        var current = new CalibratedSkyProjection(calibration, Pose, disk);
        var historical = new CalibratedSkyProjection(calibration, Pose, HistoricalDisk);
        var traced = new CalibratedSkyProjection(calibration, Pose, TracedRim);

        var start = new DateTimeOffset(2022, 12, 31, 23, 0, 0, TimeSpan.Zero); // 2023 in Europe/Paris
        var hours = Enumerable.Range(0, 365 * 24).Select(i => new IrradianceSample(start.AddHours(i), 0, 0)).ToArray();
        var data = IrradianceDatasets.FromSamples(hours, TimeSpan.FromHours(1), TimestampLabel.Start,
            "Geometry only", "UTC", "Hour starting at the timestamp");
        var timeline = Solar.PrepareIntervals(data, 60);
        int daylight = 0;
        (int East, int West) opticalLoss = default, historicalLoss = default, tracedLoss = default;
        foreach (var interval in timeline.Intervals)
        foreach (var sample in interval.Samples)
        {
            if (sample.ApparentZenithDegrees >= 90) continue;
            daylight++;
            var ray = Direction.FromAngles(sample.AzimuthDegrees, sample.ApparentZenithDegrees);
            bool east = sample.AzimuthDegrees < 180;
            CountMiss(current, ray, east, ref opticalLoss);
            CountMiss(historical, ray, east, ref historicalLoss);
            CountMiss(traced, ray, east, ref tracedLoss);
        }

        output.WriteLine($"Daylight minutes {daylight}. Excluded (east, west): optical {opticalLoss}, " +
            $"historical {historicalLoss}, traced {tracedLoss}. Optical center ({disk.CenterX:F2}, {disk.CenterY:F2}), radius {disk.RadiusPixels:F2} px.");
        Assert.Equal(266481, daylight);
        Assert.Equal((0, 0), tracedLoss);
        Assert.Equal((0, 14505), historicalLoss);
        Assert.Equal((0, 0), opticalLoss);
        Assert.Equal(fit.Calibration.PrincipalPoint[0], disk.CenterX);
        Assert.Equal(fit.Calibration.PrincipalPoint[1], disk.CenterY);
        Assert.Equal(new CalibrationRadialMap(calibration).RadiusAt(Math.PI / 2), disk.RadiusPixels, 8);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DesktopDrawsTheFinalWesternMinutesWithDefaultAndLegacySettings(bool legacy) => ManualUpdateTests.Sta(async () =>
    {
        using var fixture = new ManualUpdateTests.Fixture();
        var settings = fixture.Settings with
        {
            SkyImage = Path.Combine(Fixture, "site.jpg"), SkyFolder = Fixture,
            ProfilePath = Path.Combine(Fixture, "camera-profile.json"),
            PanelTilt = 0, CameraTilt = 0, CameraRoll = 0, BottomAzimuth = 180,
            Latitude = 43.56211301102519, Longitude = 1.477605970001264, Elevation = 0,
            Zone = "Romance Standard Time", Substeps = 60
        };
        // Synthetic weather isolates projection. On June 21 the old overlay stopped at 19:07 UTC.
        File.WriteAllLines(settings.ImportPath, ["Timestamp,BHI,DHI",
            "2023-06-21T19:00:00+00:00,0,100", "2023-06-21T20:00:00+00:00,0,0"]);
        settings.SelectedMaskId = ManualMaskStore.Import(settings.SkyImage,
            Path.Combine(Fixture, "sky-mask_no shad.png"), "Clear", centeredDisk: false).Id;
        if (legacy) settings.SetRefinedEdge(180);
        AppData.SaveSettings(settings);
        string file = AppData.PathFor("settings.json");
        if (legacy)
        {
            var json = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            json["ManualCoverageDisk"] = JsonNode.Parse("""{"CenterX":1390.625,"CenterY":1946.875,"RadiusPixels":1166.04}""");
            json["CoverageDiskPhotoSha256"] = AppData.FileKey(settings.SkyImage);
            File.WriteAllText(file, json.ToJsonString());
        }
        using var service = new AppServices(fixture.Debug);
        var window = new MainWindow(applicationServices: service, loadExampleOnFirstRun: false);
        try
        {
            await window.InputsSettled;
            window.Calculate();
            await ManualUpdateTests.Until(() => !window.UpdatingForTest);
            var result = Assert.IsType<Evaluation>(window.Completed);
            var optics = result.Cardinals!.Projection;
            Assert.Equal(legacy ? 180 : 183.4474646326695, 2 * optics.MaximumIncidentAngleDegrees, 6);
            Assert.Equal(optics.PrincipalPointX, optics.ImageDisk.CenterX);
            Assert.Equal(optics.PrincipalPointY, optics.ImageDisk.CenterY);
            Assert.Equal(2, result.Run.Rows.Count);
            var path = result.SunPath!;
            Assert.Equal(0, path.UnprojectedSampleCount);
            Assert.Equal(37, path.ProjectedSampleCount);
            Assert.Equal(new DateTimeOffset(2023, 6, 21, 19, 36, 30, TimeSpan.Zero), path.Vertices.Last().Timestamp);
            Assert.Equal(1, result.Run.SkyCoverage!.Value, 8);
            Assert.Equal(100, result.Run.Rows[0].AfterDiffuse!.Value, 8);
            output.WriteLine($"Full FOV {2 * optics.MaximumIncidentAngleDegrees:F3}, last point {path.Vertices.Last().Timestamp:O}, projected {path.ProjectedSampleCount}.");
            AppData.SaveSettings(result.Settings);
            Assert.DoesNotContain("ManualCoverageDisk", File.ReadAllText(file));
            Assert.DoesNotContain("CoverageDiskPhotoSha256", File.ReadAllText(file));
        }
        finally { window.Close(); }
    });

    private static void CountMiss(CalibratedSkyProjection projection, Direction ray, bool east, ref (int East, int West) loss)
    {
        if (projection.TryProject(ray, out _, out _)) return;
        if (east) loss.East++;
        else loss.West++;
    }

    [Fact]
    public void JuneMeridianCrossesTheFittedAxisWithMorningOnTheLeft()
    {
        var fit = CameraProfileFiles.Load(Path.Combine(Fixture, "camera-profile.json"));
        var calibration = CalibrationRadialMap.WithApparentFullFov(fit.Calibration, 180);
        var projection = new CalibratedSkyProjection(calibration, Pose, ImageDisk.FromFieldOfView(calibration));
        var transit = new DateTimeOffset(2023, 6, 21, 11, 55, 50, TimeSpan.Zero).AddTicks(8053765);
        var rows = new[] { -4, 0, 4 }.Select(h => new IrradianceSample(transit.AddHours(h), 0, 0)).ToArray();
        var data = IrradianceDatasets.FromSamples(rows, TimeSpan.FromMinutes(1), TimestampLabel.Center,
            "Geometry only", "UTC", "One-minute centered interval");
        var track = SunPathOverlayGenerator.Generate(Solar.PrepareIntervals(data, 1), projection, TimeZoneInfo.Utc);
        Assert.Equal(3, track.Vertices.Count);
        var morning = track.Vertices[0];
        var noon = track.Vertices[1];
        var afternoon = track.Vertices[2];
        Assert.InRange(double.Hypot(morning.PixelX - 902.08, morning.PixelY - 2005.93), 0, 0.02);
        Assert.InRange(Math.Abs(noon.PixelX - fit.Calibration.PrincipalPoint[0]), 0, 0.01);
        Assert.InRange(double.Hypot(afternoon.PixelX - 2172.11, afternoon.PixelY - 2005.93), 0, 0.02);
        Assert.InRange(Math.Abs((noon.PixelX - morning.PixelX) - (afternoon.PixelX - noon.PixelX)), 0, 0.01);
        Assert.InRange(Math.Abs(morning.PixelY - afternoon.PixelY), 0, 0.01);
    }
}
