using System.IO;
using SolarShade.Camera;
using SolarShade.Core.Models;
using SolarShade.Irradiance;
using SolarShade.Shading;
using SolarShade.SkyPhotoMasking;
using Xunit;
using Xunit.Abstractions;

public sealed class PelicanProjectionTests(ITestOutputHelper output)
{
    private static readonly string Fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Pelican");
    private static readonly SolarPositionModule Solar = new(new(43.56211301102519, 1.477605970001264, 0));
    private static readonly CameraPose Pose = CameraPose.FromImageBottom(180, 0, 0);

    // Independent visible scene-to-housing trace and the separate, frozen 0.3.22 detector result.
    private static readonly ImageDisk TracedRim = new(1551.380832768942, 1956.2935338025238, 1182.6348171428974);
    private static readonly ImageDisk HistoricalDisk = new(1390.625, 1946.8750953674316, 1166.0416920979817);

    [Fact]
    public void AnnualDaylightCoverageComparesDetectedAndHistoricalDisksWithTheTracedRim()
    {
        var mask = SkyMaskImporter.Import(Path.Combine(Fixture, "site.jpg"), Path.Combine(Fixture, "mask_FOV_180.png"));
        var fit = CameraProfileFiles.Load(Path.Combine(Fixture, "camera-profile.json"), mask.Width, mask.Height);
        var calibration = CalibrationRadialMap.WithApparentFullFov(fit.Calibration, 180);
        var disk = new ImageDisk(mask.Disk.CenterX, mask.Disk.CenterY, mask.Disk.Radius);
        var current = new CalibratedSkyProjection(calibration, Pose, disk);
        var historical = new CalibratedSkyProjection(calibration, Pose, HistoricalDisk);
        var traced = new CalibratedSkyProjection(calibration, Pose, TracedRim);

        var start = new DateTimeOffset(2022, 12, 31, 23, 0, 0, TimeSpan.Zero); // 2023 in Europe/Paris
        var hours = Enumerable.Range(0, 365 * 24).Select(i => new IrradianceSample(start.AddHours(i), 0, 0)).ToArray();
        var data = IrradianceDatasets.FromSamples(hours, TimeSpan.FromHours(1), TimestampLabel.Start,
            "Geometry only", "UTC", "Hour starting at the timestamp");
        var timeline = Solar.PrepareIntervals(data, 60);
        int daylight = 0;
        (int East, int West) detectedLoss = default, historicalLoss = default, tracedLoss = default;
        foreach (var interval in timeline.Intervals)
        foreach (var sample in interval.Samples)
        {
            if (sample.ApparentZenithDegrees >= 90) continue;
            daylight++;
            var ray = Direction.FromAngles(sample.AzimuthDegrees, sample.ApparentZenithDegrees);
            bool east = sample.AzimuthDegrees < 180;
            CountMiss(current, ray, east, ref detectedLoss);
            CountMiss(historical, ray, east, ref historicalLoss);
            CountMiss(traced, ray, east, ref tracedLoss);
        }

        output.WriteLine($"Daylight minutes {daylight}. Excluded (east, west): detected {detectedLoss}, " +
            $"historical {historicalLoss}, traced {tracedLoss}. Detected center ({disk.CenterX:F2}, {disk.CenterY:F2}), radius {disk.RadiusPixels:F2} px.");
        Assert.Equal(266481, daylight);
        Assert.Equal((0, 0), tracedLoss);
        Assert.Equal((0, 14505), historicalLoss);
        Assert.Equal(0, detectedLoss.East);
        Assert.InRange(detectedLoss.West, 0, historicalLoss.West);
        // An oversized disk can recover every ray while including more housing. Bound its worst boundary error too.
        double centerError = double.Hypot(disk.CenterX - TracedRim.CenterX, disk.CenterY - TracedRim.CenterY);
        Assert.InRange(centerError + Math.Abs(disk.RadiusPixels - TracedRim.RadiusPixels), 0, 178);
    }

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
        var projection = new CalibratedSkyProjection(CalibrationRadialMap.WithApparentFullFov(fit.Calibration, 180), Pose, TracedRim);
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
