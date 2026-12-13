using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using OpenCvSharp;
using SolarShade.Camera;
using SolarShade.Core.Models;
using SolarShade.Desktop;
using SolarShade.Irradiance;
using SolarShade.Shading;
using Xunit;
using Xunit.Abstractions;
using static ManualUpdateTests;

[Collection("Manual update UI")]
public sealed class ManualCoverageDiskTests(ITestOutputHelper output)
{
    private static readonly string Inputs = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Pelican");
    private static readonly ImageDisk Rim = new(1551.380832768942, 1956.2935338025238, 1182.6348171428974);

    [Fact]
    public void PelicanManualDiskSavesThroughTheEditorAndRecoversEveryDaylightRay() => Sta(async () =>
    {
        using var fixture = new Fixture();
        var settings = fixture.Settings with
        {
            SkyImage = Path.Combine(Inputs, "site.jpg"), SkyFolder = Inputs,
            ProfilePath = Path.Combine(Inputs, "camera-profile.json"),
            ImportPath = Path.Combine(Inputs, "twilight-weather.csv"), ImportWindow = 1,
            PanelTilt = 0, CameraTilt = 0, CameraRoll = 0, BottomAzimuth = 180, ApparentFullFovDegrees = 180,
            Latitude = 43.56211301102519, Longitude = 1.477605970001264, Elevation = 0,
            Zone = "Romance Standard Time", UseSystemTimeZone = false, Substeps = 60
        };
        var imported = ManualMaskStore.Import(settings.SkyImage, Path.Combine(Inputs, "sky-mask_no shad.png"),
            "Pelican white reference", centeredDisk: false);
        settings.SelectedMaskId = imported.Id;
        AppData.SaveSettings(settings);
        using var service = new AppServices(fixture.Debug);
        var window = new MainWindow(loadExampleOnFirstRun: false, applicationServices: service) { ShowActivated = false };
        Evaluation automatic;
        Evaluation corrected;
        try
        {
            window.Show(); await window.RecheckSourcesAsync(); await window.InputsSettled;
            window.Calculate(); await Until(() => !window.UpdatingForTest);
            automatic = Assert.IsType<Evaluation>(window.Completed);
            Assert.Null(automatic.Settings.ManualCoverageDisk);
            Assert.Equal((0, 14505), AnnualLoss(automatic));

            var dialog = await Open();
            var preview = Tree(dialog).OfType<SkyPhotoViewport>().Single();
            var optical = preview.EdgeOutline!.Bounds;
            var save = Find<Button>(dialog, "SaveRefinedEdge");
            Find<TextBox>(dialog, "CoverageDiskCenterX").Text = "2999.5";
            Assert.False(save.IsEnabled);
            Find<TextBox>(dialog, "CoverageDiskCenterX").Text = Rim.CenterX.ToString("R", CultureInfo.InvariantCulture);
            Find<TextBox>(dialog, "CoverageDiskCenterY").Text = Rim.CenterY.ToString("R", CultureInfo.InvariantCulture);
            foreach (string bad in new[] { "", "0", "-1", "NaN", "5001" })
            {
                Find<TextBox>(dialog, "CoverageDiskRadius").Text = bad;
                Assert.False(save.IsEnabled);
                Assert.Null(preview.CoverageOutline);
            }
            Find<TextBox>(dialog, "CoverageDiskRadius").Text = Rim.RadiusPixels.ToString("R", CultureInfo.InvariantCulture);
            Assert.True(save.IsEnabled);
            Assert.Equal(optical, preview.EdgeOutline!.Bounds);
            Assert.Equal(Rim.RadiusPixels * 2, preview.CoverageOutline!.Bounds.Width, 8);
            Assert.Equal(Rim.CenterX + .5, preview.CoverageOutline.Bounds.X + preview.CoverageOutline.Bounds.Width / 2, 8);
            Click(save); await window.InputsSettled;
            Assert.False(window.ExportEnabledForTest);
            var saved = AppData.ReadSettings()!;
            Assert.Equal(Rim, saved.ManualCoverageDisk);
            Assert.Equal(AppData.FileKey(settings.SkyImage), saved.CoverageDiskPhotoSha256);
            Assert.Equal(180, saved.ApparentFullFovDegrees);
            window.Calculate(); await Until(() => !window.UpdatingForTest);
            corrected = Assert.IsType<Evaluation>(window.Completed);
            Assert.Equal(Rim, corrected.Cardinals!.Projection.ImageDisk);
            Assert.Equal((0, 0), AnnualLoss(corrected));
            Assert.Equal(automatic.Cardinals!.Projection.PrincipalPointX, corrected.Cardinals.Projection.PrincipalPointX);
            Assert.Equal(automatic.Cardinals.Projection.PrincipalPointY, corrected.Cardinals.Projection.PrincipalPointY);
            Assert.Equal(90, corrected.Cardinals.Projection.MaximumIncidentAngleDegrees);
            Assert.Equal(automatic.Cardinals.Projection.IncidentAngleToRadiusPolynomial,
                corrected.Cardinals.Projection.IncidentAngleToRadiusPolynomial);
            AssertJuneMeridian(corrected);
            Assert.Equal(automatic.Run.BeforeEnergy, corrected.Run.BeforeEnergy);
            Assert.True(corrected.Run.AfterEnergy >= automatic.Run.AfterEnergy);
            output.WriteLine($"Twilight energy auto {automatic.Run.AfterEnergy:R}, manual {corrected.Run.AfterEnergy:R} kWh/m2.");

            dialog = await Open();
            Assert.Equal(Rim.CenterX.ToString("G", CultureInfo.CurrentCulture), Find<TextBox>(dialog, "CoverageDiskCenterX").Text);
            Click(Find<Button>(dialog, "UseAutomaticCoverageDisk"));
            Click(Tree(dialog).OfType<Button>().Single(b => Equals(b.Content, "Cancel")));
            Assert.Equal(Rim, window.IrradianceController.Settings.ManualCoverageDisk);
        }
        finally { window.Close(); await window.InputsSettled; }

        // A new application/services instance restores the exact study, with no mask edits or lens changes.
        using var reopenedService = new AppServices(fixture.Debug);
        var reopened = new MainWindow(loadExampleOnFirstRun: false, applicationServices: reopenedService);
        try
        {
            reopened.Show(); await reopened.InputsSettled;
            Assert.Equal(Rim, reopened.IrradianceController.Settings.ManualCoverageDisk);
            reopened.Calculate(); await Until(() => !reopened.UpdatingForTest);
            Assert.Equal(Rim, reopened.Completed!.Cardinals!.Projection.ImageDisk);
            Assert.Equal(corrected.Run.AfterEnergy, reopened.Completed.Run.AfterEnergy);
            Click(Find<Button>(reopened.Irradiance, "RefineMaskEdge"));
            var dialog = reopened.OwnedWindows.OfType<MaskEdgeWindow>().Single();
            await Until(() => dialog.IsLoaded); await dialog.Analysis;
            Click(Find<Button>(dialog, "UseAutomaticCoverageDisk"));
            Click(Find<Button>(dialog, "SaveRefinedEdge")); await reopened.InputsSettled;
            Assert.Null(AppData.ReadSettings()!.ManualCoverageDisk);
            reopened.Calculate(); await Until(() => !reopened.UpdatingForTest);
            Assert.Equal(automatic.Cardinals!.Projection.ImageDisk, reopened.Completed!.Cardinals!.Projection.ImageDisk);
            Assert.Equal(automatic.Run.AfterEnergy, reopened.Completed.Run.AfterEnergy);
        }
        finally { reopened.Close(); await reopened.InputsSettled; }

        async Task<MaskEdgeWindow> Open()
        {
            Click(Find<Button>(window.Irradiance, "RefineMaskEdge"));
            var dialog = window.OwnedWindows.OfType<MaskEdgeWindow>().Single();
            await Until(() => dialog.IsLoaded); await dialog.Analysis;
            return dialog;
        }
    });

    private (int East, int West) AnnualLoss(Evaluation study)
    {
        var projection = Projection(study);
        var start = new DateTimeOffset(2022, 12, 31, 23, 0, 0, TimeSpan.Zero);
        var data = IrradianceDatasets.FromSamples(Enumerable.Range(0, 365 * 24)
            .Select(i => new IrradianceSample(start.AddHours(i), 0, 0)).ToArray(),
            TimeSpan.FromHours(1), TimestampLabel.Start, "Geometry only", "UTC", "Hour starting");
        var timeline = new SolarPositionModule(new(43.56211301102519, 1.477605970001264, 0)).PrepareIntervals(data, 60);
        int daylight = 0;
        (int East, int West) loss = default;
        foreach (var interval in timeline.Intervals)
        foreach (var sample in interval.Samples)
        {
            if (sample.ApparentZenithDegrees >= 90) continue;
            daylight++;
            if (projection.TryProject(Direction.FromAngles(sample.AzimuthDegrees, sample.ApparentZenithDegrees), out _, out _)) continue;
            if (sample.AzimuthDegrees < 180) loss.East++; else loss.West++;
        }
        Assert.Equal(266481, daylight);
        output.WriteLine($"Production disk {study.Cardinals!.Projection.ImageDisk}: excluded east {loss.East}, west {loss.West} of {daylight}.");
        return loss;
    }

    private static CalibratedSkyProjection Projection(Evaluation study)
    {
        var meta = study.Cardinals!.Projection;
        var measured = CameraProfileFiles.Load(study.Settings.ProfilePath).Calibration;
        return new(CalibrationRadialMap.WithApparentFullFov(measured, 2 * meta.MaximumIncidentAngleDegrees),
            study.Cardinals.Pose, meta.ImageDisk);
    }

    private static void AssertJuneMeridian(Evaluation study)
    {
        var projection = Projection(study);
        var transit = new DateTimeOffset(2023, 6, 21, 11, 55, 50, TimeSpan.Zero).AddTicks(8053765);
        var data = IrradianceDatasets.FromSamples(new[] { -4, 0, 4 }
            .Select(h => new IrradianceSample(transit.AddHours(h), 0, 0)).ToArray(),
            TimeSpan.FromMinutes(1), TimestampLabel.Center, "Geometry only", "UTC", "Centered minute");
        var solar = new SolarPositionModule(new(43.56211301102519, 1.477605970001264, 0));
        var track = SunPathOverlayGenerator.Generate(solar.PrepareIntervals(data, 1), projection, TimeZoneInfo.Utc);
        Assert.Equal(3, track.Vertices.Count);
        Assert.InRange(double.Hypot(track.Vertices[0].PixelX - 902.08, track.Vertices[0].PixelY - 2005.93), 0, .02);
        Assert.InRange(Math.Abs(track.Vertices[1].PixelX - 1537.10), 0, .01);
        Assert.InRange(double.Hypot(track.Vertices[2].PixelX - 2172.11, track.Vertices[2].PixelY - 2005.93), 0, .02);
    }

    [Theory]
    [InlineData("photo", false)]
    [InlineData("profile", true)]
    [InlineData("moved", true)]
    [InlineData("missing", true)]
    public void SavedDiskIsBoundToThePhotoContentAndIndependentOfTheOpticalProfile(string change, bool keep)
    {
        using var fixture = new Fixture();
        var settings = fixture.Settings with { };
        var disk = new ImageDisk(101, 149, 94);
        settings.SetCoverageDisk(disk, InputDependencies.Capture(settings));
        AppData.SaveSettings(settings);
        var saved = AppData.ReadSettings()!;
        Assert.Equal(disk, saved.ManualCoverageDisk);
        if (change == "photo")
        {
            using var replacement = new Mat(303, 201, MatType.CV_8UC3, Scalar.Green);
            Cv2.ImWrite(settings.SkyImage, replacement);
        }
        else if (change == "profile")
        {
            var fit = CameraProfileFiles.Load(settings.ProfilePath);
            CameraProfileFiles.Export(fit with { Calibration = fit.Calibration with { MaximumIncidentAngleDegrees = 60 } }, fixture.Root);
        }
        else if (change == "moved")
        {
            string moved = Path.Combine(fixture.Root, "moved.png");
            File.Copy(settings.SkyImage, moved); saved.SkyImage = moved;
        }
        else File.Move(settings.SkyImage, settings.SkyImage + ".offline");
        saved.VerifyCoverageDisk(InputDependencies.Capture(saved));
        Assert.Equal(keep ? disk : null, saved.ManualCoverageDisk);
        Assert.Null(new UserSettings().ManualCoverageDisk);
    }

    [Fact]
    public void DiskChangesInvalidateOnlyDependentResultsAndRejectUnboundOrInvalidOverrides()
    {
        using var fixture = new Fixture();
        var before = fixture.Settings;
        var after = before with { };
        var disk = new ImageDisk(101, 149, 94);
        after.SetCoverageDisk(disk);
        var baseline = InputDependencies.Capture(before);
        var changed = InputDependencies.Capture(after);
        Assert.Equal(InputDependencies.PoseChain, baseline.Difference(changed));
        Assert.NotEqual(AcceptedResultVault.Key(before), AcceptedResultVault.Key(after));
        var original = new ImageDisk(100, 151, 95);
        Assert.Equal(original, PhotoCoverageDisk.Resolve(before, original, 201, 303));
        Assert.Equal(disk, PhotoCoverageDisk.Resolve(after, original, 201, 303));
        Assert.Throws<InvalidOperationException>(() => PhotoCoverageDisk.Resolve(after with { CoverageDiskPhotoSha256 = null }, original, 201, 303));
        foreach (var invalid in new[] { new ImageDisk(double.NaN, 0, 1), new(-1, 0, 1), new(201, 0, 1), new(0, 0, 0), new(0, 0, 400) })
            Assert.Throws<ArgumentException>(() => PhotoCoverageDisk.Resolve(after with { ManualCoverageDisk = invalid }, original, 201, 303));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchingOrReplacingThePhotoClearsTheDiskInTheApplication(bool samePath) => Sta(async () =>
    {
        using var fixture = new Fixture();
        var settings = fixture.Settings with { };
        settings.SetCoverageDisk(new(101, 149, 94));
        AppData.SaveSettings(settings);
        using var service = new AppServices(fixture.Debug);
        var window = new MainWindow(loadExampleOnFirstRun: false, applicationServices: service);
        try
        {
            await window.InputsSettled;
            Assert.NotNull(window.IrradianceController.Settings.ManualCoverageDisk);
            string path = samePath ? settings.SkyImage : Path.Combine(fixture.Root, "another-site.png");
            using (var photo = new Mat(303, 201, MatType.CV_8UC3, Scalar.Green)) Cv2.ImWrite(path, photo);
            if (samePath) await window.RecheckSourcesAsync();
            else window.Irradiance.SelectSkyPhotoForTest(path);
            await window.InputsSettled;
            Assert.Null(window.IrradianceController.Settings.ManualCoverageDisk);
            Assert.Null(AppData.ReadSettings()!.ManualCoverageDisk);
            Assert.Null(AppData.ReadSettings()!.CoverageDiskPhotoSha256);
            Assert.Equal(0, fixture.Runs);
        }
        finally { window.Close(); await window.InputsSettled; }
    });
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static T Find<T>(DependencyObject root, string id) where T : DependencyObject =>
        Tree(root).OfType<T>().Single(e => AutomationProperties.GetAutomationId(e) == id);
    private static IEnumerable<DependencyObject> Tree(DependencyObject root)
    {
        yield return root;
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach (var nested in Tree(child)) yield return nested;
    }
}
