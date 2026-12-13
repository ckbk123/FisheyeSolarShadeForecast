using SolarShade.Core.Models;
using SolarShade.Shading;
using Xunit;

public sealed class PanelVisibilityTests
{
    private static PanelSkyScene Scene(bool open, double coverage = 90)
    {
        const int n = 501;
        var pixels = Enumerable.Repeat(open ? (byte)255 : (byte)0, n * n).ToArray();
        var calibration = new CalibrationResult(2, CameraModelKind.OmniCalibIncidentAnglePolynomial,
            n, n, [250, 250], [0, 500 / Math.PI], coverage, 250, null, 0, [], DateTimeOffset.UtcNow, "Synthetic");
        return new(new(n, n, pixels), calibration, new(), new(250, 250, 250));
    }
    [Theory][InlineData(0)][InlineData(60)][InlineData(90)]
    public void OpenAndBlockedMasksGivePhysicalReceiverBounds(double tilt)
    {
        var normal = Direction.FromAngles(90, tilt);
        var open = Scene(true); var blocked = Scene(false);
        Assert.InRange(open.Dome(normal).Visible, .999, 1);
        Assert.Equal(0, blocked.Dome(normal).Visible);
        var sun = Direction.FromAngles(90, 45);
        Assert.Equal(1, open.Disk(sun, normal).Visible, 10);
        Assert.Equal(0, blocked.Disk(sun, normal).Visible);
    }
    [Fact] public void UnobservedSkyIsSeparateFromObstruction()
    {
        var scene = Scene(true, 50); var normal = new Direction(0, 0, 1);
        var dome = scene.Dome(normal);
        Assert.InRange(dome.Known, .55, .65); Assert.Equal(dome.Known, dome.Visible, 10);
        var outside = scene.Disk(Direction.FromAngles(90, 70), normal);
        Assert.Equal(0, outside.Known); Assert.Equal(0, outside.Visible);
    }
    [Fact] public void GrazingReceiverAndHorizonAreClipped()
    {
        var scene = Scene(true);
        var normal = Direction.FromAngles(90, 90);
        var tangent = scene.Disk(Direction.FromAngles(0, 80), normal);
        Assert.InRange(tangent.Visible, .999, 1);
        var below = scene.Disk(Direction.FromAngles(90, 100), new(0, 0, 1));
        Assert.Equal(0, below.Visible); Assert.Equal(0, below.Known);
    }
    [Fact] public void InvalidDirectionsCannotPoisonMomentCache()
    {
        var scene = Scene(true);
        Assert.Throws<ArgumentException>(() => scene.Moments(new(2, 0, 0)));
        Assert.Equal(0, scene.CachedSolarDirections);
    }

    [Fact]
    public void BehindAxisSunCanBeVisibleAboveTheHorizonButRaysBeyondThePhotoRemainUnknown()
    {
        // With the axis tilted 60° north, a sun 60° from zenith in the south is 120° from the lens axis.
        var sun = Direction.FromAngles(180, 60);
        var normal = new Direction(0, 0, 1);
        var pose = new CameraPose(0, 60);
        FluxVisibility Visibility(double fullFov, int height, byte value)
        {
            var calibration = new CalibrationResult(2, CameraModelKind.OmniCalibIncidentAnglePolynomial,
                301, height, [150, 150], [0, 180 / Math.PI], 60, 145, null, 0, [], DateTimeOffset.UnixEpoch, "equidistant");
            var effective = CalibrationRadialMap.WithApparentFullFov(calibration, fullFov);
            var mask = new SkyMask(301, height, Enumerable.Repeat(value, 301 * height).ToArray());
            var scene = new PanelSkyScene(mask, effective, pose, new(150, 150, 145), domeSamples: 64);
            return scene.Disk(sun, normal);
        }
        Assert.Equal(new FluxVisibility(1, 1), Visibility(270, 301, 255));
        Assert.Equal(new FluxVisibility(0, 1), Visibility(270, 301, 0));
        Assert.Equal(new FluxVisibility(0, 0), Visibility(180, 301, 255));
        Assert.Equal(new FluxVisibility(0, 0), Visibility(270, 250, 255));
    }

    [Fact]
    public void ClassifierPaddingIsUnknownOnlyOnTheExtensionIncludingDisksThatStraddleTheJoin()
    {
        var measured = new CalibrationResult(2, CameraModelKind.OmniCalibIncidentAnglePolynomial,
            501, 501, [250, 250], [0, 150], 60, 250, null, 0, [], DateTimeOffset.UnixEpoch, "Synthetic");
        var effective = CalibrationRadialMap.ExtendTo(measured, 90);
        var mask = new SkyMask(501, 501, Enumerable.Repeat((byte)255, 501 * 501).ToArray());
        static bool Observed(int x, int y) => x >= 250;
        var scene = new PanelSkyScene(mask, effective, new(), new(250, 250, 250), isObservedExtensionPixel: Observed);
        var normal = new Direction(0, 0, 1);
        Assert.Equal(new FluxVisibility(1, 1), scene.Disk(Direction.FromAngles(90, 45), normal));
        Assert.Equal(new FluxVisibility(0, 0), scene.Disk(Direction.FromAngles(90, 75), normal));
        Assert.Equal(new FluxVisibility(1, 1), scene.Disk(Direction.FromAngles(270, 75), normal));
        var horizonJoin = scene.Disk(Direction.FromAngles(90, 60), normal);
        Assert.InRange(horizonJoin.Known, .4, .6); Assert.Equal(horizonJoin.Known, horizonJoin.Visible);
        // The inner cone contributes sin²(60°) = .75. Half the outer annulus is observed.
        Assert.InRange(scene.Dome(normal).Known, .874, .876);

        var site = new SolarSite(0, 0, 0);
        var angles = new[] { new SolarAngles(90, 45), new SolarAngles(90, 60), new SolarAngles(90, 75), new SolarAngles(270, 75) };
        var sequence = new SolarSequence(site, TimeSampling.Instant, angles.Select(a =>
            new SolarRow(DateTimeOffset.UnixEpoch, 100, a, [a.Direction])).ToArray());
        foreach (bool shortcut in new[] { true, false })
        {
            var module = new SkyShadingModule(mask, effective, options: new() { UseUniformRegionShortcut = shortcut,
                DiskSamples = 256, DiffuseSamples = 8192 }, isObservedExtensionPixel: Observed);
            var output = module.Evaluate(sequence);
            Assert.Equal(1, output.Rows[0].Direct.Coverage, 10);
            Assert.InRange(output.Rows[1].Direct.Coverage, .4, .6);
            Assert.Equal(0, output.Rows[2].Direct.Coverage);
            Assert.Equal(1, output.Rows[3].Direct.Coverage, 10);
            Assert.InRange(output.Diffuse.Coverage, .874, .876);
        }
    }

    [Fact]
    public void ExpandingTheCoverageDiskPreservesUnknownClassifierPaddingInsideTheMeasuredField()
    {
        const int size = 501;
        var calibration = new CalibrationResult(2, CameraModelKind.OmniCalibIncidentAnglePolynomial,
            size, size, [250, 250], [0, 500 / Math.PI], 90, 250, null, 0, [], DateTimeOffset.UnixEpoch, "Synthetic");
        static bool Observed(int x, int y) => (x - 250) * (x - 250) + (y - 250) * (y - 250) <= 120 * 120;
        var pixels = new byte[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            pixels[y * size + x] = Observed(x, y) ? (byte)255 : (byte)0;
        var mask = new SkyMask(size, size, pixels);
        var expanded = new ImageDisk(250, 250, 250);
        var normal = new Direction(0, 0, 1);
        var inside = Direction.FromAngles(90, 30);
        var padding = Direction.FromAngles(90, 60);
        var legacy = new PanelSkyScene(mask, calibration, new(), expanded);
        var guarded = new PanelSkyScene(mask, calibration, new(), expanded, isObservedPixel: Observed);
        Assert.Equal(new FluxVisibility(1, 1), guarded.Disk(inside, normal));
        Assert.Equal(new FluxVisibility(0, 1), legacy.Disk(padding, normal));
        Assert.Equal(new FluxVisibility(0, 0), guarded.Disk(padding, normal));
        Assert.InRange(guarded.Dome(normal).Known, .465, .473);
        Assert.InRange(legacy.Dome(normal).Known, .999, 1);
        Assert.InRange(guarded.Dome(normal).Known - guarded.Dome(normal).Visible, 0, .005);

        var angles = new[] { new SolarAngles(90, 30), new SolarAngles(90, 60) };
        var sequence = new SolarSequence(new(0, 0, 0), TimeSampling.Instant, angles.Select(a =>
            new SolarRow(DateTimeOffset.UnixEpoch, 100, a, [a.Direction])).ToArray());
        foreach (bool shortcut in new[] { true, false })
        {
            var module = new SkyShadingModule(mask, calibration, imageDisk: expanded,
                options: new() { UseUniformRegionShortcut = shortcut, DiffuseSamples = 8192 }, isObservedPixel: Observed);
            var result = module.Evaluate(sequence);
            Assert.Equal(1, result.Rows[0].Direct.Coverage, 10);
            Assert.Equal(0, result.Rows[1].Direct.Coverage);
            Assert.Equal(0, result.Rows[1].Direct.ShadingLowerBound);
            Assert.Equal(1, result.Rows[1].Direct.ShadingUpperBound);
            Assert.InRange(result.Diffuse.Coverage, .465, .473);
            Assert.True(result.Diffuse.ShadingUpperBound > .52);
            Assert.True(result.Diffuse.ShadingLowerBound < .005);
        }
    }
}
