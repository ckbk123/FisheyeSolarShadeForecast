using System.IO;
using SolarShade.Camera;
using SolarShade.Irradiance;
using SolarShade.Irradiance.Transposition;
using SolarShade.Shading;
using SolarShade.ShadingCorrection;
using Xunit;

public sealed class PaulSabatierPhotoTests
{
    [Theory]
    [InlineData(55, 372.8)]   // Panel bearing entered in the November trial, clockwise from north.
    [InlineData(235, 851.2)]  // Corrected panel bearing from the field notes.
    public void ReversingPhoneTiltRestoresTheAfternoonBeam(double panelBearing, double expectedBeam)
    {
        string fixture = Path.Combine(AppContext.BaseDirectory, "Fixtures", "PaulSabatier");
        var mask = SkyShadingModule.DecodeMask(File.ReadAllBytes(Path.Combine(fixture, "sky-mask.png")));
        var profile = CameraProfileFiles.Load(Path.Combine(fixture, "camera-profile.json"), mask.Width, mask.Height);
        var disk = new ImageDisk(1534.3750317891438, 1978.1250953674316, 1214.1667207082112);

        // The NASA POWER hour labelled 14 UTC represents 16:00–17:00 CEST at the site.
        var start = new DateTimeOffset(2023, 6, 24, 14, 0, 0, TimeSpan.Zero);
        var hour = new IrradianceSample(start, 693.12, 97.68) { GlobalHorizontal = 790.8 };
        var weather = IrradianceDatasets.FromSamples([hour], TimeSpan.FromHours(1),
            TimestampLabel.Start, "NASA POWER", "UTC", "Hourly start-labelled UTC");
        var sun = new SolarPositionModule(new(43.56104846125111, 1.4675839718791144, 0));
        var panel = TranspositionModule.ComputePrepared(sun.PrepareIntervals(weather, 60),
            new(28, panelBearing), DiffuseModel.HayDavies);

        PanelRun Shade(double signedTilt)
        {
            var pose = CameraPose.FromImageBottom(235, signedTilt, 0);
            return ShadingCorrectionModule.ApplyToPanel(panel, new PanelSkyScene(mask, profile.Calibration, pose, disk));
        }

        var downhill = Shade(28);
        var uphill = Shade(-28);
        var blocked = Assert.Single(downhill.Rows);
        var clear = Assert.Single(uphill.Rows);
        Assert.Equal(start, blocked.Start);
        Assert.Equal(start.AddHours(1), blocked.End);
        // The replay values are reported to 0.1 W/m².
        Assert.InRange(blocked.BeforeDirect, expectedBeam - 0.05, expectedBeam + 0.05);
        Assert.Equal(blocked.BeforeDirect, clear.BeforeDirect);
        Assert.Equal(0d, blocked.AfterDirect);
        Assert.Equal(clear.BeforeDirect, clear.AfterDirect);
        // Confirm the zero beam comes from observed obstruction inside the photo.
        Assert.NotEmpty(downhill.Visibility);
        Assert.All(downhill.Visibility, sample => Assert.Equal(1d, sample.Direct.Known, 8));
    }
}
