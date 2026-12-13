using System.IO;
using System.Security.Cryptography;
using OpenCvSharp;
using SolarShade.Desktop;
using SolarShade.MaskEditor;
using SolarShade.Camera;
using SolarShade.Shading;
using SolarShade.SkyPhotoMasking;
using SolarShade.ShadingCorrection;
using SolarShade.PvBattery.Integration;
using Xunit;
using static ManualUpdateTests;

[Collection("Manual update UI")]
public sealed class MaskEditingTests
{
    [Fact]
    public void NativeBrushPaintsAcrossDiskAndImageEdgesAndSupportsUndo() => Sta(() =>
    {
        var canvas = new MaskCanvas(41, 41, new byte[41 * 41]);
        canvas.BeginStroke(); canvas.PaintLine(-7, 20, 47, 20, 7, 255); canvas.EndStroke();
        Assert.Equal((byte)255, canvas.Pixel(0, 20)); Assert.Equal((byte)255, canvas.Pixel(20, 20));
        Assert.Equal((byte)255, canvas.Pixel(40, 20));
        Assert.True(canvas.IsDirty); canvas.Undo(); Assert.False(canvas.IsDirty); canvas.Redo(); Assert.True(canvas.IsDirty);
        canvas.BeginStroke(); canvas.PaintLine(0, 20, 1, 20, 1, 0); canvas.EndStroke();
        Assert.Equal((byte)0, canvas.Pixel(0, 20)); Assert.Equal((byte)255, canvas.Pixel(40, 20));
        canvas.Reset(); Assert.False(canvas.IsDirty);
        // Position at the last pixel center in a view magnified 8x, transformed back to image DIPs by WPF.
        var point = MaskCanvas.PixelCenterCoordinates(new(324.0 / 8, 324.0 / 8));
        canvas.BeginStroke(); canvas.PaintLine(point.X, point.Y, point.X, point.Y, 1, 255); canvas.EndStroke();
        Assert.Equal((byte)255, canvas.Pixel(40, 40)); Assert.Equal((byte)0, canvas.Pixel(39, 40));
        point = MaskCanvas.PixelCenterCoordinates(new(0.01, 0.01));
        canvas.BeginStroke(); canvas.PaintLine(point.X, point.Y, point.X, point.Y, 1, 255); canvas.EndStroke();
        Assert.Equal((byte)255, canvas.Pixel(0, 0)); Assert.Equal((byte)0, canvas.Pixel(1, 0));
        using var decoded = Cv2.ImDecode(canvas.EncodePng(), ImreadModes.Grayscale);
        Assert.Equal(41, decoded.Width); Assert.Equal(41, decoded.Height);
        Assert.Equal((byte)255, decoded.At<byte>(40, 40));
        return Task.CompletedTask;
    });

    [Fact]
    public void BundledExampleMaskOpensAtNativeResolution() => Sta(() =>
    {
        string example = Path.Combine(AppContext.BaseDirectory, "Example", "Debug Data", "reference-run", "02-sky-mask");
        var result = SkyMaskExporter.Load(example);
        using var decoded = Cv2.ImDecode(result.Png, ImreadModes.Grayscale);
        var pixels = new byte[checked(result.Width * result.Height)];
        for (int y = 0; y < result.Height; y++)
            System.Runtime.InteropServices.Marshal.Copy(decoded.Ptr(y), pixels, y * result.Width, result.Width);
        var canvas = new MaskCanvas(result.Width, result.Height, pixels);
        Assert.Equal(result.Width, canvas.Width); Assert.Equal(result.Height, canvas.Height);
        Assert.Equal(pixels, canvas.CopyPixels());
        return Task.CompletedTask;
    });

    [Fact]
    public void SavedVariantIsImmutableAndDetectsChangedPixels() => Sta(() =>
    {
        using var fixture = new Fixture();
        var original = SkyMaskExporter.Load(AppData.PathFor(Path.Combine("mask-stages", AppData.Key(new
        {
            Image = AppData.FileKey(fixture.Settings.SkyImage), fixture.Settings.Model, fixture.Settings.Resolution,
            fixture.Settings.CenteredDisk, Library = AppData.LibraryVersion(typeof(SkyPhotoMasker)), Package = AppServices.MaskCacheSchema
        }))));
        using var image = new Mat(original.Height, original.Width, MatType.CV_8UC1, new Scalar(0));
        Cv2.ImEncode(".png", image, out byte[] png);
        string ancestor = Convert.ToHexString(SHA256.HashData(original.Png));
        var variant = ManualMaskStore.Save(fixture.Settings.SkyImage, original, ancestor, null, "Edited test", png, original.Png);
        var (loaded, pixels) = ManualMaskStore.Load(fixture.Settings.SkyImage, variant.Id);
        Assert.Equal("Edited test", loaded.Label); Assert.Equal(png, pixels);
        Assert.Single(ManualMaskStore.List(variant.PhotoSha256));
        File.WriteAllBytes(ManualMaskStore.VariantPngPath(variant.PhotoSha256, variant.Id), [0, 1, 2]);
        Assert.Throws<InvalidDataException>(() => ManualMaskStore.Load(fixture.Settings.SkyImage, variant.Id));
        return Task.CompletedTask;
    });

    [Fact]
    public void FullFrameEditsRoundTripAndUseTheExportedPixelsAtTheFovEdge() => Sta(async () =>
    {
        using var fixture = new Fixture();
        var s = fixture.Settings;
        const int width = 201, height = 303;
        string openingFile = Path.Combine(fixture.Root, "black.png");
        var canvas = new MaskCanvas(width, height, new byte[width * height]);
        File.WriteAllBytes(openingFile, canvas.EncodePng());
        var original = ManualMaskStore.Import(s.SkyImage, openingFile, "Blocked", centeredDisk: true);
        var normal = new Direction(0, 0, 1);
        // The fixture maps an incident angle in radians to 70 pixels/radian. Its 70° cap is at radius 85.52.
        var nearRim = Direction.FromAngles(270, 85.3 / 70 * 180 / Math.PI);
        var beyondRim = Direction.FromAngles(270, 75);
        PanelSkyScene? applicationScene = null;
        using var service = new AppServices(fixture.Debug, (input, scene, ct) =>
        { applicationScene = scene; return ShadingCorrectionModule.ApplyToPanel(input, scene, ct); });

        async Task<Evaluation> Evaluate(MaskVariant variant, double fullEdge = 140)
        {
            var inputs = s with { SelectedMaskId = variant.Id, ApparentFullFovDegrees = fullEdge };
            service.ObserveInputs(inputs, refreshSources: true);
            return await service.Evaluate(inputs, false, _ => { }, null, CancellationToken.None);
        }

        var black = await Evaluate(original);
        Assert.Equal(0, black.Run.AfterEnergy);
        canvas.BeginStroke(); canvas.PaintLine(0, 0, 4, 0, 3, 255); canvas.EndStroke();
        var corner = ManualMaskStore.Save(s.SkyImage, original.BaseMask, "", original.Id, "White corner", canvas.EncodePng());
        var exterior = await Evaluate(corner);
        Assert.Equal(black.Run.Rows.ToArray(), exterior.Run.Rows.ToArray());
        Assert.Equal(black.Run.Visibility.ToArray(), exterior.Run.Visibility.ToArray());
        var reopened = SkyShadingModule.DecodeMask(ManualMaskStore.Load(s.SkyImage, corner.Id).Png);
        Assert.Equal((byte)255, reopened.Pixels[0]);
        canvas = new MaskCanvas(width, height, reopened.Pixels);
        canvas.BeginStroke(); canvas.PaintLine(0, 0, 0, 0, 1, 0); canvas.EndStroke();
        canvas.BeginStroke(); canvas.PaintLine(186, 148, 186, 154, 1, 255); canvas.EndStroke();
        var edge = ManualMaskStore.Save(s.SkyImage, corner.BaseMask, "", corner.Id, "Edit near angular limit", canvas.EncodePng());
        var selected = await Evaluate(edge);
        string folder = AppServices.Export(selected, Path.Combine(fixture.Root, "exports"));
        string stage = Path.Combine(folder, "02-sky-mask");
        byte[] exportedPng = File.ReadAllBytes(Path.Combine(stage, "sky-mask.png"));
        Assert.Equal(ManualMaskStore.Load(s.SkyImage, edge.Id).Png, exportedPng);
        Assert.Contains("full oriented image", File.ReadAllText(Path.Combine(stage, "mask-details.json")));
        var exported = SkyShadingModule.DecodeMask(exportedPng);
        Assert.Equal((byte)0, exported.Pixels[0]); Assert.Equal((byte)255, exported.Pixels[1]);
        var measured = CameraProfileFiles.Load(s.ProfilePath).Calibration;
        var direct = new PanelSkyScene(exported, measured,
            EquipmentOrientation.ToCameraPose(s), ImageDisk.FromFieldOfView(measured));
        var visibility = applicationScene!.Disk(nearRim, normal);
        Assert.InRange(visibility.Visible, 0.01, 0.99);
        Assert.Equal(direct.Disk(nearRim, normal), visibility);
        Assert.Equal(new FluxVisibility(0, 0), applicationScene.Disk(beyondRim, normal));
        await Evaluate(edge, 160);
        Assert.Equal(1, applicationScene.Disk(beyondRim, normal).Known, 10);
    });

    [Fact]
    public void OpticalExtensionDistinguishesClassifierPaddingFromAnImportedPixel() => Sta(async () =>
    {
        using var fixture = new Fixture();
        var inputs = fixture.Settings with { ApparentFullFovDegrees = 180, CameraTilt = 0, CameraRoll = 0, BottomAzimuth = 180 };
        PanelSkyScene? current = null;
        using var service = new AppServices(fixture.Debug, (input, scene, ct) =>
        { current = scene; return ShadingCorrectionModule.ApplyToPanel(input, scene, ct); });
        // At 87 degrees the ray lands 106 px from the center, inside the image but beyond the 95 px AI crop.
        var ray = Direction.FromAngles(180, 87);
        var normal = new Direction(0, 0, 1);
        service.ObserveInputs(inputs, refreshSources: true);
        var ai = await service.Evaluate(inputs, false, _ => { }, null, CancellationToken.None);
        Assert.Equal(new FluxVisibility(0, 0), current!.Disk(ray, normal));
        string path = Path.Combine(fixture.Root, "all-white.png");
        File.WriteAllBytes(path, ai.Mask!.Png);
        var imported = ManualMaskStore.Import(inputs.SkyImage, path, "Same white pixels", centeredDisk: true);
        var selected = inputs with { SelectedMaskId = imported.Id };
        service.ObserveInputs(selected, refreshSources: true);
        await service.Evaluate(selected, false, _ => { }, null, CancellationToken.None);
        Assert.Equal(1, current!.Disk(ray, normal).Visible, 10);
        Assert.Equal(1, current.Disk(ray, normal).Known, 10);
        var narrower = selected with { ApparentFullFovDegrees = 160 };
        service.ObserveInputs(narrower, refreshSources: true);
        await service.Evaluate(narrower, false, _ => { }, null, CancellationToken.None);
        Assert.Equal(new FluxVisibility(0, 0), current.Disk(ray, normal));
    });

    [Fact]
    public void ExactAcceptedResultReturnsWithoutRecalculationAndExports() => Sta(async () =>
    {
        using var fixture = new Fixture(); int calculations = 0;
        using var service = new AppServices(fixture.Debug, (input, scene, ct) =>
        { calculations++; return ShadingCorrectionModule.ApplyToPanel(input, scene, ct); });
        var first = await service.Evaluate(fixture.Settings, false, _ => { }, null, CancellationToken.None);
        Assert.True(AcceptedResultVault.Exists(fixture.Settings));
        var changed = fixture.Settings with { PanelTilt = 42 };
        service.ObserveInputs(changed, refreshSources: true);
        var second = await service.Evaluate(changed, false, _ => { }, null, CancellationToken.None);
        Assert.True(service.IsCurrent(second));
        service.ObserveInputs(fixture.Settings, refreshSources: true);
        var restored = service.TryRestoreAccepted(fixture.Settings);
        Assert.NotNull(restored); Assert.True(service.IsCurrent(restored));
        Assert.Equal(first.Run.AfterEnergy, restored.Run.AfterEnergy);
        Assert.Equal(2, calculations);
        Assert.Equal(3, AppData.Read<DebugDataRun.Manifest>(Path.Combine(fixture.Debug, "run.json"))?.UpdateNumber);
        string exported = AppServices.Export(restored, Path.Combine(fixture.Root, "exports"));
        Assert.True(File.Exists(Path.Combine(exported, "02-sky-mask", "mask-provenance.json")));
    });

    [Fact]
    public void SelectedEditFeedsShadingAndExportAndAiCanBeRestored() => Sta(async () =>
    {
        using var fixture = new Fixture(); int calculations = 0;
        using var service = new AppServices(fixture.Debug, (input, scene, ct) =>
        { calculations++; return ShadingCorrectionModule.ApplyToPanel(input, scene, ct); });
        var ai = await service.Evaluate(fixture.Settings, false, _ => { }, null, CancellationToken.None);
        Assert.Equal(ai.Mask!.Png, AppServices.LoadCachedAiMask(fixture.Settings)?.Png);
        using var black = new Mat(ai.Mask!.Result.Height, ai.Mask.Result.Width, MatType.CV_8UC1, new Scalar(0));
        Cv2.ImEncode(".png", black, out byte[] changedPixels);
        var variant = ManualMaskStore.Save(fixture.Settings.SkyImage, ai.Mask.Result with { DiskMethod = "Auto" }, ai.Mask.AiAncestorSha256,
            null, "Blocked sky", changedPixels, ai.Mask.Png);
        var selected = fixture.Settings with { SelectedMaskId = variant.Id };
        service.ObserveInputs(selected, refreshSources: true);
        var edited = await service.Evaluate(selected, false, _ => { }, null, CancellationToken.None);
        Assert.Equal(changedPixels, edited.Mask!.Png); Assert.Equal(2, calculations);
        string exported = AppServices.Export(edited, Path.Combine(fixture.Root, "exports"));
        Assert.Equal(changedPixels, File.ReadAllBytes(Path.Combine(exported, "02-sky-mask", "sky-mask.png")));
        Assert.Contains(variant.Id, File.ReadAllText(Path.Combine(exported, "02-sky-mask", "mask-provenance.json")));
        service.ObserveInputs(fixture.Settings, refreshSources: true);
        var restored = service.TryRestoreAccepted(fixture.Settings);
        Assert.NotNull(restored); Assert.Equal(ai.Mask.Png, restored.Mask!.Png); Assert.Equal(2, calculations);
        Assert.True(service.IsCurrent(restored));
    });

    [Fact]
    public void ReturningToAnExactStudyRestoresMatchingPvWithoutRunningBatteryAgain() => Sta(async () =>
    {
        using var fixture = new Fixture(); using var service = new AppServices(fixture.Debug);
        var first = await service.Evaluate(fixture.Settings, false, _ => { }, null, CancellationToken.None);
        using var source = new IrradianceWorkspaceController(service) { Completed = first, State = UpdateState.UpToDate };
        source.RefreshSource(); int batteryRuns = 0;
        var backend = new PvEvaluationService(source, (snapshot, settings, ct) =>
        { batteryRuns++; return PanelBatterySimulation.Compute(snapshot.Run, settings, snapshot.TimeZoneId, ct); });
        using var pv = new PvWorkspaceController(source, backend);
        pv.SetDraft(PvSettingsDraft.Example()); await pv.EvaluateAsync();
        Assert.True(pv.IsCurrent, pv.Status); Assert.Equal(1, batteryRuns);
        var other = fixture.Settings with { PanelTilt = 42 };
        service.ObserveInputs(other, refreshSources: true);
        source.State = UpdateState.UpdateRequired; source.RefreshSource();
        var second = await service.Evaluate(other, false, _ => { }, null, CancellationToken.None);
        source.Completed = second; source.State = UpdateState.UpToDate; source.RefreshSource();
        Assert.False(pv.IsCurrent);
        service.ObserveInputs(fixture.Settings, refreshSources: true);
        source.State = UpdateState.UpdateRequired; source.RefreshSource();
        var restored = service.TryRestoreAccepted(fixture.Settings);
        Assert.NotNull(restored);
        source.Completed = restored; source.State = UpdateState.UpToDate; source.RefreshSource();
        await Until(() => pv.IsCurrent);
        Assert.Equal(1, batteryRuns); Assert.True(pv.CanExport);
    });

    [Fact]
    public void ClearingSavedStudiesKeepsCurrentResultAndUnrecognizedData() => Sta(async () =>
    {
        using var fixture = new Fixture(); using var service = new AppServices(fixture.Debug);
        Assert.Equal((0, 0L), AcceptedResultVault.StorageUsage());
        Assert.Equal(0, AcceptedResultVault.ClearKnown());
        var result = await service.Evaluate(fixture.Settings, false, _ => { }, null, CancellationToken.None);
        Assert.True(AcceptedResultVault.Exists(fixture.Settings));
        string unknown = AppData.PathFor(Path.Combine("AcceptedResults", "personal-note.txt"));
        File.WriteAllText(unknown, "keep");
        Assert.True(AcceptedResultVault.StorageUsage().Studies > 0);
        Assert.Equal(1, AcceptedResultVault.ClearKnown());
        Assert.False(AcceptedResultVault.Exists(fixture.Settings));
        Assert.True(service.IsCurrent(result)); Assert.Equal("keep", File.ReadAllText(unknown));
    });

    [Fact]
    public void CorruptSavedStudyCannotBecomeCurrent() => Sta(async () =>
    {
        using var fixture = new Fixture(); using var service = new AppServices(fixture.Debug);
        var first = await service.Evaluate(fixture.Settings, false, _ => { }, null, CancellationToken.None);
        var other = fixture.Settings with { PanelTilt = 42 };
        var second = await service.Evaluate(other, false, _ => { }, null, CancellationToken.None);
        string archive = AppData.PathFor(Path.Combine("AcceptedResults", AcceptedResultVault.Key(fixture.Settings), "evaluation.json"));
        File.AppendAllText(archive, "corrupt");
        service.ObserveInputs(fixture.Settings, refreshSources: true);
        Assert.Throws<InvalidDataException>(() => service.TryRestoreAccepted(fixture.Settings));
        Assert.False(service.IsCurrent(first));
        Assert.False(service.IsCurrent(second));
    });

    [Fact]
    public void PreviousAiCacheIsIgnoredWhileSavedEditsRemainAvailable() => Sta(() =>
    {
        using var fixture = new Fixture();
        var settings = fixture.Settings;
        var ai = Assert.IsType<MaskAsset>(AppServices.LoadCachedAiMask(settings));
        var edit = ManualMaskStore.Save(settings.SkyImage, ai.Result, ai.AiAncestorSha256,
            null, "Saved edit", ai.Png, ai.Png, expectedPhotoSha256: ai.PhotoSha256);

        // Recreate an installed v0.3.13 cache that has no photo-to-mask provenance.
        string cache = AppData.PathFor("mask-stages");
        Directory.Move(cache, Path.Combine(fixture.Root, "fixture-cache"));
        string previousKey = AppData.Key(new { Image = ai.PhotoSha256, settings.Model, settings.Resolution,
            settings.CenteredDisk, Library = AppData.LibraryVersion(typeof(SkyPhotoMasker)), Package = "mask-orchestration-v1" });
        SkyMaskExporter.Export(ai.Result, Path.Combine(cache, previousKey), "Previous version");

        Assert.Null(AppServices.LoadCachedAiMask(settings));
        Assert.Equal(ai.Png, ManualMaskStore.Load(settings.SkyImage, edit.Id).Png);
        return Task.CompletedTask;
    });

    [Fact]
    public void PhotoSwitchBackRestoresOnlyTheExactVerifiedPhoto() => Sta(async () =>
    {
        using var fixture = new Fixture(); int calculations = 0;
        using var service = new AppServices(fixture.Debug, (input, scene, ct) =>
        { calculations++; return ShadingCorrectionModule.ApplyToPanel(input, scene, ct); });
        var first = await service.Evaluate(fixture.Settings, false, _ => { }, null, CancellationToken.None);
        string secondSite = Directory.CreateDirectory(Path.Combine(fixture.Root, "second-site")).FullName;
        string secondPhoto = Path.Combine(secondSite, Path.GetFileName(fixture.Settings.SkyImage));
        using (var photo = new Mat(first.Mask!.Result.Height, first.Mask.Result.Width, MatType.CV_8UC3, Scalar.Green))
            Cv2.ImWrite(secondPhoto, photo);
        var secondSettings = fixture.Settings with { SkyImage = secondPhoto };
        string secondSha256 = AppData.FileKey(secondPhoto);
        string secondKey = AppData.Key(new { Image = secondSha256, secondSettings.Model,
            secondSettings.Resolution, secondSettings.CenteredDisk,
            Library = AppData.LibraryVersion(typeof(SkyPhotoMasker)), Package = AppServices.MaskCacheSchema });
        using var blocked = new Mat(first.Mask.Result.Height, first.Mask.Result.Width, MatType.CV_8UC1, Scalar.Black);
        Cv2.ImEncode(".png", blocked, out byte[] blockedPng);
        SkyMaskExporter.Export(first.Mask.Result with { Png = blockedPng }, AppData.PathFor(Path.Combine("mask-stages", secondKey)), "Synthetic second photo");
        Assert.Throws<IOException>(() => ManualMaskStore.Save(secondPhoto, first.Mask.Result, first.Mask.AiAncestorSha256,
            null, "Stale edit", first.Mask.Png, first.Mask.Png, expectedPhotoSha256: first.Mask.PhotoSha256));
        Assert.Empty(ManualMaskStore.List(secondSha256));
        service.ObserveInputs(secondSettings, refreshSources: true);
        var second = await service.Evaluate(secondSettings, false, _ => { }, null, CancellationToken.None);
        Assert.True(service.IsCurrent(second)); Assert.Equal(2, calculations);
        Assert.Equal(secondSha256, second.Mask!.PhotoSha256);
        Assert.Equal(secondSha256, AppServices.LoadCachedAiMask(secondSettings)!.PhotoSha256);
        Assert.Equal(blockedPng, second.Mask.Png);
        string stage = Path.Combine(fixture.Debug, "02-sky-mask");
        Assert.Equal(blockedPng, File.ReadAllBytes(Path.Combine(stage, "sky-mask.png")));
        using var provenance = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(stage, "mask-provenance.json")));
        Assert.Equal(secondSha256, provenance.RootElement.GetProperty("PhotoSha256").GetString());
        Assert.Equal(AppData.FileKey(Path.Combine(stage, "sky-mask.png")), provenance.RootElement.GetProperty("ActiveMaskSha256").GetString());
        var manifest = AppData.Read<DebugDataRun.Manifest>(Path.Combine(fixture.Debug, "run.json"))!;
        Assert.Equal("Complete", manifest.Status);
        Assert.Equal(secondSha256, manifest.Inputs["sky-mask"].GetProperty("PhotoSha256").GetString());
        service.ObserveInputs(fixture.Settings, refreshSources: true);
        var restored = service.TryRestoreAccepted(fixture.Settings);
        Assert.NotNull(restored); Assert.True(service.IsCurrent(restored)); Assert.Equal(2, calculations);
        Assert.Equal(first.Mask.Png, restored.Mask!.Png);
        Assert.Equal(AppData.FileKey(fixture.Settings.SkyImage), restored.Mask.PhotoSha256);
        Assert.NotEqual(AppData.FileKey(secondPhoto), AppData.FileKey(fixture.Settings.SkyImage));
    });
}
