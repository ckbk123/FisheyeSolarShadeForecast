using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OpenCvSharp;
using SolarShade.Camera;
using SolarShade.Desktop;
using SolarShade.MaskEditor;
using SolarShade.Shading;
using SolarShade.ShadingCorrection;
using Xunit;
using static ManualUpdateTests;

[Collection("Manual update UI")]
public sealed class MaskRecoveryExportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandEditedPngExportsBeforeUpdateAndRecoversAcrossSameNamedPhotos(bool restartAtSecondSite) => Sta(async () =>
    {
        using var fixture = new Fixture();
        var settings = fixture.Settings with { PanelTilt = 0, CameraTilt = 0, CameraRoll = 0, BottomAzimuth = 180 };
        // Keep every calibrated ray inside both the AI fixture's disk and the imported disk.
        // Equal pixels should then yield equal calculations, independently of their provenance.
        var profile = CameraProfileFiles.Load(settings.ProfilePath);
        CameraProfileFiles.Export(profile with { Calibration = profile.Calibration with
            { MaximumIncidentAngleDegrees = 90, IncidentAngleToRadiusPolynomial = [0, 50] } }, fixture.Root);
        var original = AppServices.LoadCachedAiMask(settings)!;
        var editedPixels = HandEditedPixels(original);
        var edited = ManualMaskStore.Save(settings.SkyImage, original.Result with { DiskMethod = "Auto" }, original.AiAncestorSha256,
            null, "Hand edited site A", editedPixels, original.Png, expectedPhotoSha256: original.PhotoSha256);
        AppData.SaveSettings(settings);
        int calculations = 0;
        AppServices MakeService() => new(fixture.Debug, (input, scene, ct) =>
        {
            calculations++;
            return ShadingCorrectionModule.ApplyToPanel(input, scene, ct);
        });
        var service = MakeService();
        var window = new MainWindow(applicationServices: service, loadExampleOnFirstRun: false) { ShowActivated = false };
        try
        {
            await ShowImages(window);
            window.Irradiance.SelectMaskForTest(edited.Id); await window.InputsSettled;
            Assert.Equal(edited.Id, window.IrradianceController.Settings.SelectedMaskId);
            Assert.True(window.IrradianceController.Settings.MaskUpdatePending);
            Assert.False(window.ExportEnabledForTest);
            Assert.Null(window.Completed);
            string exported = Path.Combine(fixture.Root, "edited-A.png");
            window.Irradiance.MaskExportPathSelector = _ => exported;
            var export = Find<Button>(window, "ExportMaskPng");
            await Until(() => export.IsEnabled);
            Click(export);
            await Until(() => File.Exists(exported)); await window.InputsSettled;
            Assert.Equal(editedPixels, File.ReadAllBytes(exported));
            Assert.Equal(0, calculations);
            Assert.Equal(0, fixture.Runs);
            Assert.Null(window.Completed);
            AssertRaster(exported, editedPixels, 201, 303);
            AssertPreview(window, editedPixels);

            // Cancellation keeps the saved edit and the pending calculation intact.
            bool cancelled = false;
            window.Irradiance.MaskExportPathSelector = _ => { cancelled = true; return null; };
            Click(export); await Until(() => cancelled); await window.InputsSettled;
            Assert.Equal(0, calculations);
            Assert.True(window.IrradianceController.Settings.MaskUpdatePending);
            Assert.False(window.ExportEnabledForTest);

            window.Calculate(); await Until(() => window.Completed != null && !window.UpdatingForTest);
            var first = window.Completed!;
            Assert.Equal(edited.Id, first.Mask!.Variant!.Id);
            Assert.True(first.Run.AfterEnergy > 0);
            Assert.True(first.Run.AfterEnergy < first.Run.BeforeEnergy);
            Assert.Equal(1, calculations);

            string siteB = Directory.CreateDirectory(Path.Combine(fixture.Root, "site-b")).FullName;
            string photoB = Path.Combine(siteB, Path.GetFileName(settings.SkyImage));
            using (var photo = new Mat(303, 201, MatType.CV_8UC3, Scalar.Green)) Cv2.ImWrite(photoB, photo);
            Assert.NotEqual(AppData.FileKey(settings.SkyImage), AppData.FileKey(photoB));
            window.Irradiance.SelectSkyPhotoForTest(photoB); await window.InputsSettled;
            Assert.Null(window.Completed);
            Assert.Null(window.IrradianceController.Settings.SelectedMaskId);
            Assert.False(window.ExportEnabledForTest);
            Assert.False(Find<Button>(window, "ExportMaskPng").IsEnabled);
            Assert.Equal(editedPixels, ManualMaskStore.Load(settings.SkyImage, edited.Id).Png);

            string secondMask = Path.Combine(fixture.Root, "site-b-black.png");
            using (var black = new Mat(303, 201, MatType.CV_8UC1, Scalar.Black)) Cv2.ImWrite(secondMask, black);
            var b = window.Irradiance.ImportMaskForTest(secondMask, "Site B black", centeredDisk: true);
            await window.InputsSettled;
            Assert.Equal(b.Id, window.IrradianceController.Settings.SelectedMaskId);
            Assert.NotEqual(edited.Id, b.Id);
            File.Delete(secondMask); // Recovery must use the stored mask and immutable ancestor.
            if (restartAtSecondSite)
            {
                window.Close(); await window.InputsSettled; service.Dispose();
                service = MakeService();
                window = new MainWindow(applicationServices: service, loadExampleOnFirstRun: false) { ShowActivated = false };
                await ShowImages(window);
                Assert.Equal(b.Id, window.IrradianceController.Settings.SelectedMaskId);
                Assert.Null(window.Completed);
            }

            int beforeReturn = calculations;
            window.Irradiance.SelectSkyPhotoForTest(settings.SkyImage); await window.InputsSettled;
            Assert.Equal(edited.Id, window.IrradianceController.Settings.SelectedMaskId);
            Assert.True(window.IrradianceController.Settings.MaskUpdatePending);
            Assert.Null(window.Completed);
            Assert.False(window.ExportEnabledForTest);
            Assert.Equal(beforeReturn, calculations);
            AssertPreview(window, editedPixels);
            string recoveredExport = Path.Combine(fixture.Root, "recovered-A.png");
            window.Irradiance.MaskExportPathSelector = _ => recoveredExport;
            export = Find<Button>(window, "ExportMaskPng"); await Until(() => export.IsEnabled); Click(export);
            await Until(() => File.Exists(recoveredExport)); await window.InputsSettled;
            Assert.Equal(editedPixels, File.ReadAllBytes(recoveredExport));
            Assert.Equal(beforeReturn, calculations);
            window.Calculate(); await Until(() => window.Completed != null && !window.UpdatingForTest);
            var recovered = window.Completed!;
            Assert.Equal(first.Run.Rows.ToArray(), recovered.Run.Rows.ToArray());
            Assert.Equal(first.Run.Visibility.ToArray(), recovered.Run.Visibility.ToArray());
            Assert.Equal(first.Run.AfterEnergy, recovered.Run.AfterEnergy);
            Assert.Equal(edited.Id, recovered.Mask!.Variant!.Id);
            Assert.Equal(editedPixels, recovered.Mask.Png);

            var reimported = window.Irradiance.ImportMaskForTest(recoveredExport, "Exported PNG reimported", centeredDisk: true);
            await window.InputsSettled;
            Assert.True(reimported.IsImported);
            Assert.True(window.IrradianceController.Settings.MaskUpdatePending);
            Assert.False(window.ExportEnabledForTest);
            AssertRaster(recoveredExport, ManualMaskStore.Load(settings.SkyImage, reimported.Id).Png, 201, 303);
            int beforeReimportUpdate = calculations;
            await window.InputsSettled;
            Assert.Equal(beforeReimportUpdate, calculations);
            window.Calculate(); await Until(() => !window.UpdatingForTest);
            Assert.Equal(reimported.Id, window.Completed!.Mask!.Variant!.Id);
            Assert.Equal(first.Run.Rows.ToArray(), window.Completed.Run.Rows.ToArray());
            Assert.Equal(first.Run.Visibility.ToArray(), window.Completed.Run.Visibility.ToArray());
            Assert.Equal(first.Run.AfterEnergy, window.Completed.Run.AfterEnergy);
            Assert.Equal(editedPixels, ManualMaskStore.Load(settings.SkyImage, edited.Id).Png);
            Assert.True(ManualMaskStore.Load(photoB, b.Id).Variant.IsImported);
        }
        finally { window.Close(); await window.InputsSettled; service.Dispose(); }
    });

    [Theory]
    [InlineData("photo")]
    [InlineData("variant")]
    [InlineData("ancestor")]
    [InlineData("selection")]
    public async Task ExportRejectsAChangedSourceAndPreservesAnExistingDestination(string change)
    {
        using var fixture = new Fixture();
        var source = AppServices.LoadCachedAiMask(fixture.Settings)!;
        var variant = ManualMaskStore.Save(fixture.Settings.SkyImage, source.Result with { DiskMethod = "Auto" }, source.AiAncestorSha256,
            null, "Saved edit", HandEditedPixels(source), source.Png);
        var selection = fixture.Settings with { SelectedMaskId = variant.Id };
        using var service = new AppServices(fixture.Debug);
        var expected = await service.PrepareEdgeMask(selection, CancellationToken.None);
        string destination = Path.Combine(fixture.Root, "keep-existing-export.png");
        byte[] sentinel = [10, 20, 30, 40];
        File.WriteAllBytes(destination, sentinel);
        if (change == "photo")
        {
            using var replaced = new Mat(303, 201, MatType.CV_8UC3, Scalar.Green);
            Cv2.ImWrite(selection.SkyImage, replaced);
        }
        else if (change == "variant")
            File.WriteAllBytes(ManualMaskStore.VariantPngPath(variant.PhotoSha256, variant.Id), [1, 2, 3]);
        else if (change == "ancestor")
            File.WriteAllBytes(ManualMaskStore.SourcePngPath(variant.PhotoSha256, variant), [1, 2, 3]);
        else
        {
            var another = ManualMaskStore.Save(selection.SkyImage, source.Result with { DiskMethod = "Auto" }, source.AiAncestorSha256,
                null, "Another saved edit", source.Png, source.Png);
            selection.SelectedMaskId = another.Id;
        }
        Assert.ThrowsAny<Exception>(() => MaskPngExport.Write(selection, expected, destination));
        Assert.Equal(sentinel, File.ReadAllBytes(destination));
        Assert.Equal(0, fixture.Runs);
    }

    [Theory]
    [InlineData("photo")]
    [InlineData("variant")]
    [InlineData("ancestor")]
    [InlineData("profile")]
    [InlineData("weather")]
    [InlineData("other-AI-cache")]
    [InlineData("other-AI-cache-trailing-root")]
    public async Task ExportProtectsInputAndManagedMaskFiles(string target)
    {
        using var fixture = new Fixture();
        if (target == "other-AI-cache-trailing-root")
            AppData.Root = Path.TrimEndingDirectorySeparator(AppData.Root) + Path.DirectorySeparatorChar;
        var source = AppServices.LoadCachedAiMask(fixture.Settings)!;
        var variant = ManualMaskStore.Save(fixture.Settings.SkyImage, source.Result with { DiskMethod = "Auto" }, source.AiAncestorSha256,
            null, "Saved edit", HandEditedPixels(source), source.Png);
        var selection = fixture.Settings with { SelectedMaskId = variant.Id };
        using var service = new AppServices(fixture.Debug);
        var expected = await service.PrepareEdgeMask(selection, CancellationToken.None);
        string destination = target switch
        {
            "photo" => selection.SkyImage,
            "variant" => ManualMaskStore.VariantPngPath(variant.PhotoSha256, variant.Id),
            "ancestor" => ManualMaskStore.SourcePngPath(variant.PhotoSha256, variant),
            "profile" => selection.ProfilePath,
            "other-AI-cache" or "other-AI-cache-trailing-root" => AppData.PathFor(Path.Combine("mask-stages", "other", "sky-mask.png")),
            _ => selection.ImportPath
        };
        if (target is "other-AI-cache" or "other-AI-cache-trailing-root")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.WriteAllBytes(destination, [10, 20, 30, 40]);
        }
        string before = AppData.FileKey(destination);
        Assert.ThrowsAny<Exception>(() => MaskPngExport.Write(selection, expected, destination));
        Assert.Equal(before, AppData.FileKey(destination));
        Assert.Equal(expected.Png, ManualMaskStore.Load(selection.SkyImage, variant.Id).Png);
        Assert.Equal(0, fixture.Runs);
    }

    [Fact]
    public async Task ExportCanReplaceAnOrdinaryPngWithoutChangingTheSelectedSavedMask()
    {
        using var fixture = new Fixture();
        var source = AppServices.LoadCachedAiMask(fixture.Settings)!;
        var variant = ManualMaskStore.Save(fixture.Settings.SkyImage, source.Result with { DiskMethod = "Auto" }, source.AiAncestorSha256,
            null, "Saved edit", HandEditedPixels(source), source.Png);
        var selection = fixture.Settings with { SelectedMaskId = variant.Id };
        using var service = new AppServices(fixture.Debug);
        var expected = await service.PrepareEdgeMask(selection, CancellationToken.None);
        string destination = Path.Combine(fixture.Root, "ordinary-export.png");
        File.WriteAllText(destination, "old external export");
        MaskPngExport.Write(selection, expected, destination);
        Assert.Equal(expected.Png, File.ReadAllBytes(destination));
        Assert.Equal(variant.Id, selection.SelectedMaskId);
        Assert.Equal(expected.Png, ManualMaskStore.Load(selection.SkyImage, variant.Id).Png);
        Assert.Equal(0, fixture.Runs);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARejectedOrLockedPngDestinationKeepsTheAcceptedCalculationCurrent(bool lockedExternal) => Sta(async () =>
    {
        using var fixture = new Fixture();
        var original = AppServices.LoadCachedAiMask(fixture.Settings)!;
        var edited = ManualMaskStore.Save(fixture.Settings.SkyImage, original.Result with { DiskMethod = "Auto" },
            original.AiAncestorSha256, null, "Saved edit", HandEditedPixels(original), original.Png);
        var selection = fixture.Settings with { SelectedMaskId = edited.Id,
            LastMaskByPhoto = new() { [edited.PhotoSha256] = edited.Id } };
        AppData.SaveSettings(selection);
        int calculations = 0;
        using var service = new AppServices(fixture.Debug, (input, scene, ct) =>
        {
            calculations++;
            return ShadingCorrectionModule.ApplyToPanel(input, scene, ct);
        });
        var window = new MainWindow(applicationServices: service, loadExampleOnFirstRun: false) { ShowActivated = false };
        try
        {
            await ShowImages(window);
            window.Calculate(); await Until(() => window.Completed != null && !window.UpdatingForTest);
            await window.InputsSettled;
            var accepted = window.Completed!;
            Assert.Equal(UpdateState.UpToDate, window.UpdateStateForTest);
            Assert.True(window.ExportEnabledForTest);
            Assert.Equal(1, calculations);
            string destination = lockedExternal ? Path.Combine(fixture.Root, "locked-export.png")
                : AppData.PathFor(Path.Combine("mask-stages", "another-stage", "sky-mask.png"));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            byte[] sentinel = [10, 20, 30, 40];
            File.WriteAllBytes(destination, sentinel);
            using var locked = lockedExternal
                ? File.Open(destination, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
            bool chosen = false;
            window.Irradiance.MaskExportPathSelector = _ => { chosen = true; return destination; };
            var export = Find<Button>(window, "ExportMaskPng");
            await Until(() => export.IsEnabled); Click(export); await Until(() => chosen);
            await SettleExport(window);
            Assert.Equal(sentinel, File.ReadAllBytes(destination));
            Assert.Same(accepted, window.Completed);
            Assert.Equal(UpdateState.UpToDate, window.UpdateStateForTest);
            Assert.True(window.ExportEnabledForTest);
            Assert.Equal(edited.Id, window.IrradianceController.Settings.SelectedMaskId);
            Assert.Equal(1, calculations);
            Assert.Equal(accepted.Mask!.Png, ManualMaskStore.Load(selection.SkyImage, edited.Id).Png);
        }
        finally { window.Close(); await window.InputsSettled; }
    });

    [Fact]
    public void ASourceCheckOnReturningFromThePngPickerDoesNotRejectAnUnchangedSavedSelection() => Sta(async () =>
    {
        using var fixture = new Fixture();
        var original = AppServices.LoadCachedAiMask(fixture.Settings)!;
        var edited = ManualMaskStore.Save(fixture.Settings.SkyImage, original.Result with { DiskMethod = "Auto" },
            original.AiAncestorSha256, null, "Saved edit", HandEditedPixels(original), original.Png);
        var selection = fixture.Settings with { SelectedMaskId = edited.Id,
            LastMaskByPhoto = new() { [edited.PhotoSha256] = edited.Id } };
        AppData.SaveSettings(selection);
        int calculations = 0;
        using var service = new AppServices(fixture.Debug, (input, scene, ct) =>
        {
            calculations++;
            return ShadingCorrectionModule.ApplyToPanel(input, scene, ct);
        });
        var window = new MainWindow(applicationServices: service, loadExampleOnFirstRun: false) { ShowActivated = false };
        try
        {
            await ShowImages(window);
            window.Calculate(); await Until(() => window.Completed != null && !window.UpdatingForTest);
            await window.InputsSettled;
            var accepted = window.Completed!;
            string destination = Path.Combine(fixture.Root, "after-picker-reactivation.png");
            bool checkedAfterPicker = false;
            window.Irradiance.MaskExportPathSelector = _ =>
            {
                // A native picker can reactivate the owner and queue source verification on closing.
                // Represent the same verified mask with a fresh preview object, without changing its identity.
                window.ShowMask(accepted.Mask! with { });
                window.RecheckSources();
                checkedAfterPicker = true;
                return destination;
            };
            var export = Find<Button>(window, "ExportMaskPng");
            await Until(() => export.IsEnabled); Click(export);
            await Until(() => checkedAfterPicker && File.Exists(destination));
            await SettleExport(window);
            Assert.Equal(accepted.Mask!.Png, File.ReadAllBytes(destination));
            Assert.Same(accepted, window.Completed);
            Assert.Equal(UpdateState.UpToDate, window.UpdateStateForTest);
            Assert.True(window.ExportEnabledForTest);
            Assert.Equal(edited.Id, window.IrradianceController.Settings.SelectedMaskId);
            Assert.Equal(1, calculations);
        }
        finally { window.Close(); await window.InputsSettled; }
    });

    private static async Task SettleExport(MainWindow window)
    {
        await window.InputsSettled;
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await window.InputsSettled;
    }
    private static byte[] HandEditedPixels(MaskAsset source)
    {
        var decoded = SkyShadingModule.DecodeMask(source.Png);
        var canvas = new MaskCanvas(decoded.Width, decoded.Height, decoded.Pixels);
        canvas.BeginStroke();
        canvas.PaintLine(25, 80, 25, 220, 70, 0);
        canvas.PaintLine(0, 0, 3, 0, 3, 0);
        canvas.PaintLine(decoded.Width - 1, decoded.Height - 1, decoded.Width - 1, decoded.Height - 1, 1, 0);
        canvas.EndStroke();
        Assert.Equal((byte)0, canvas.Pixel(0, 0));
        Assert.Equal((byte)255, canvas.Pixel(decoded.Width - 1, 0));
        return canvas.EncodePng();
    }

    private static void AssertRaster(string path, byte[] expectedPng, int width, int height)
    {
        using var exported = Cv2.ImRead(path, ImreadModes.Grayscale);
        var expected = SkyShadingModule.DecodeMask(expectedPng);
        Assert.Equal(width, exported.Width); Assert.Equal(height, exported.Height);
        var pixels = new byte[checked(width * height)];
        for (int y = 0; y < height; y++)
            System.Runtime.InteropServices.Marshal.Copy(exported.Ptr(y), pixels, y * width, width);
        Assert.Equal(expected.Pixels, pixels);
        Assert.Equal(new byte[] { 0, 255 }, pixels.Distinct().Order().ToArray());
        Assert.Equal((byte)0, pixels[0]);
        Assert.Equal((byte)0, pixels[^1]);
    }

    private static void AssertPreview(MainWindow window, byte[] expectedPng)
    {
        window.UpdateLayout();
        var viewport = Descendants<MaskViewport>(window).Single();
        var picture = ((Grid)viewport.Layers.Child).Children.OfType<Image>().First();
        var bitmap = new FormatConvertedBitmap((BitmapSource)picture.Source, PixelFormats.Gray8, null, 0);
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth, 0);
        Assert.Equal(SkyShadingModule.DecodeMask(expectedPng).Pixels, pixels);
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static async Task ShowImages(MainWindow window)
    {
        window.Show();
        Assert.True(window.Workspaces.Select("images"));
        window.UpdateLayout();
        // Tab selection reparents the shared preview; wait for its template and visual children.
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await window.InputsSettled;
        window.UpdateLayout();
    }

    private static T Find<T>(DependencyObject root, string id) where T : DependencyObject
    {
        if (root is FrameworkElement view) view.UpdateLayout();
        return Descendants<T>(root).Single(value => AutomationProperties.GetAutomationId(value) == id);
    }
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T value) yield return value;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }
}
