using System.IO;
using SolarShade.Camera;
using SolarShade.Core.Models;
using SolarShade.Irradiance;
using SolarShade.Irradiance.Transposition;
using SolarShade.Shading;
using SolarShade.ShadingCorrection;
using SolarShade.SkyPhotoMasking;
using Xunit;

public sealed class PelicanMaskTests
{
    private static readonly string Inputs = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Pelican");

    // NASA POWER hourly means in W/m², labeled by UTC start. These six hours include night,
    // morning, a meridian crossing, afternoon, diffuse-only twilight and low western Sun.
    private static readonly IrradianceSample[] Weather =
    [
        Hour(1, 3, 0, 0, 0),
        Hour(1, 7, 162.12, 170.28, 332.40),
        Hour(1, 11, 484.11, 300.69, 784.80),
        Hour(1, 17, 38.69, 103.51, 142.20),
        Hour(1, 18, 0, 25.42, 24.33),
        Hour(9, 18, 4.90, 33.25, 38.15)
    ];

    private static IrradianceSample Hour(int day, int hour, double direct, double diffuse, double ghi) =>
        new(new DateTimeOffset(2025, 5, day, hour, 0, 0, TimeSpan.Zero), direct, diffuse)
        { GlobalHorizontal = ghi };

    private static PreparedTranspositionResult Prepare(DiffuseModel model)
    {
        var dataset = IrradianceDatasets.FromSamples(Weather, TimeSpan.FromHours(1), TimestampLabel.Start,
            "NASA POWER", "Europe/Paris", "Hourly mean, UTC interval start");
        var solar = new SolarPositionModule(new SolarSite(43.56211301102519, 1.477605970001264, 0));
        return TranspositionModule.ComputePrepared(solar.PrepareIntervals(dataset, 60), new(0, 180), model);
    }

    private static SkyMask Import(string filename)
    {
        var imported = SkyMaskImporter.Import(Path.Combine(Inputs, "site.jpg"), Path.Combine(Inputs, filename));
        return SkyShadingModule.DecodeMask(imported.Png);
    }

    private static PanelRun Shade(PreparedTranspositionResult weather, SkyMask mask, double fullFov = 180)
    {
        var measured = CameraProfileFiles.Load(Path.Combine(Inputs, "camera-profile.json")).Calibration;
        var usable = CalibrationRadialMap.WithApparentFullFov(measured, fullFov);
        var pose = CameraPose.FromImageBottom(180, 0, 0);
        return ShadingCorrectionModule.ApplyToPanel(weather, new PanelSkyScene(mask, usable, pose, ImageDisk.FromFieldOfView(usable)));
    }

    [Fact]
    public void ComplementClosesAgainstWhiteWhileTheTwoSuppliedHalvesLeaveAGap()
    {
        var white = Import("sky-mask_no shad.png");
        var left = Import("sky-mask_half_left.png");
        var right = Import("sky-mask_demi droite_visible.png");
        var complement = new SkyMask(white.Width, white.Height, new byte[white.Pixels.Length]);
        int missingWhitePixels = 0, overlappingPixels = 0;
        for (int i = 0; i < white.Pixels.Length; i++)
        {
            bool isWhite = white.Pixels[i] != 0, isLeft = left.Pixels[i] != 0, isRight = right.Pixels[i] != 0;
            if (isWhite && !isLeft) complement.Pixels[i] = 255;
            if (isWhite && !isLeft && !isRight) missingWhitePixels++;
            if (isLeft && isRight) overlappingPixels++;
        }
        Assert.Equal(98_237, missingWhitePixels);
        Assert.Equal(0, overlappingPixels);

        var weather = Prepare(DiffuseModel.HayDavies);
        var clear = Shade(weather, white);
        var morning = Shade(weather, left);
        var afternoon = Shade(weather, right);
        var inverse = Shade(weather, complement);
        var black = Shade(weather, new SkyMask(white.Width, white.Height, new byte[white.Pixels.Length]));

        Assert.Equal(Weather.Length, clear.Rows.Count);
        for (int i = 0; i < Weather.Length; i++)
        {
            var row = clear.Rows[i];
            Assert.Equal(Weather[i].TimestampUtc, row.Start);
            Assert.Equal(Weather[i].DirectHorizontal, row.BeforeDirect, 9);
            Assert.Equal(Weather[i].DiffuseHorizontal, row.BeforeDiffuse, 9);
            Assert.Equal(0d, black.Rows[i].AfterDirect);
            Assert.Equal(0d, black.Rows[i].AfterDiffuse);
            Assert.Equal(row.AfterDirect!.Value, (morning.Rows[i].AfterDirect + inverse.Rows[i].AfterDirect)!.Value, 8);
            Assert.Equal(row.AfterDiffuse!.Value, (morning.Rows[i].AfterDiffuse + inverse.Rows[i].AfterDiffuse)!.Value, 8);
            CheckTransmission(row.BeforeDirect, row.DirectTransmission, morning.Rows[i].DirectTransmission, inverse.Rows[i].DirectTransmission);
            CheckTransmission(row.BeforeDiffuse, row.DiffuseTransmission, morning.Rows[i].DiffuseTransmission, inverse.Rows[i].DiffuseTransmission);
        }

        // The upward-facing photograph has east on its left. The supplied gap crosses the
        // midday path, so the two original masks lose a substantial part of the 11:00 UTC beam.
        PanelRow At(PanelRun run, int hour) => run.Rows.Single(row => row.Start.Day == 1 && row.Start.Hour == hour);
        Assert.Equal(1d, At(morning, 7).DirectTransmission!.Value, 8);
        Assert.Equal(0d, At(afternoon, 7).DirectTransmission);
        Assert.Equal(0d, At(morning, 17).DirectTransmission);
        Assert.Equal(1d, At(afternoon, 17).DirectTransmission!.Value, 8);
        Assert.InRange(At(morning, 11).DirectTransmission!.Value, 0.5455, 0.5465);
        double supplied = (At(morning, 11).DirectTransmission + At(afternoon, 11).DirectTransmission)!.Value;
        Assert.True(At(clear, 11).DirectTransmission!.Value - supplied > 0.25);

        // May 9 at 18 UTC is the sunset interval in Vincent's beam-factor screenshot.
        // A clear imported mask should admit the low western Sun through the optical field.
        var sunset = clear.Rows.Single(row => row.Start.Day == 9);
        Assert.Equal(1, sunset.DirectTransmission!.Value, 8);
    }

    private static void CheckTransmission(double baseline, double? white, double? left, double? complement)
    {
        if (baseline == 0)
        {
            Assert.Null(white);
            Assert.Null(left);
            Assert.Null(complement);
            return;
        }
        Assert.Equal(white!.Value, (left + complement)!.Value, 8);
    }

    [Fact]
    public void OpeningAndLimitedFieldTransmitThreeQuartersOfIsotropicDiffuseWithDifferentUpperBounds()
    {
        var white = Import("sky-mask_no shad.png");
        var aperture = Import("mask_FOV_120.png");
        var weather = Prepare(DiffuseModel.Isotropic);
        var opticalLimit = Shade(weather, white, fullFov: 120);
        var paintedOpening = Shade(weather, aperture);

        // On a level receiver the projected area of a 60-degree zenith cap is sin²(60°).
        // The input PNG rasterizes the circle. Allow 0.001 in transmission for pixels and quadrature.
        double expected = Math.Pow(Math.Sin(Math.PI / 3), 2);
        foreach (var run in new[] { opticalLimit, paintedOpening })
        {
            foreach (var row in run.Rows.Where(row => row.BeforeDiffuse > 0))
                Assert.InRange(row.DiffuseTransmission!.Value, expected - 0.001, expected + 0.001);
        }
        Assert.InRange(opticalLimit.SkyCoverage!.Value, expected - 0.001, expected + 0.001);
        Assert.InRange(paintedOpening.SkyCoverage!.Value, 0.98, 1);

        // With no horizontal beam the upper bound isolates unknown diffuse. The optical
        // limit leaves the outer annulus unobserved; the black pixels deliberately block it.
        var twilight = opticalLimit.Rows.Single(row => row.BeforeDirect == 0 && row.BeforeDiffuse > 0);
        var paintedTwilight = paintedOpening.Rows.Single(row => row.Start == twilight.Start);
        Assert.Equal(twilight.BeforeDiffuse, twilight.UpperTotal!.Value, 8);
        Assert.InRange(paintedTwilight.UpperTotal!.Value / twilight.BeforeDiffuse, expected - 0.001, expected + 0.021);
    }
}
