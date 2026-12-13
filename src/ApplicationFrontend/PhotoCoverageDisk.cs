using System.Text.Json.Serialization;
using SolarShade.Shading;
using SolarShade.SkyPhotoMasking;

namespace SolarShade.Desktop;

public sealed partial record UserSettings
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImageDisk? ManualCoverageDisk { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CoverageDiskPhotoSha256 { get; set; }

    internal void SetCoverageDisk(ImageDisk? disk, InputDependencies? sources = null)
    {
        var image = disk == null ? null : sources?.Image ?? SourceIdentity.Read(SkyImage, null, true);
        if (disk != null && image is not { HasDigest: true })
            throw new IOException("Choose a readable photo before saving its coverage disk.");
        ManualCoverageDisk = disk;
        CoverageDiskPhotoSha256 = image?.Content;
    }

    internal bool VerifyCoverageDisk(InputDependencies sources)
    {
        if (ManualCoverageDisk == null)
        {
            if (CoverageDiskPhotoSha256 == null) return false;
            CoverageDiskPhotoSha256 = null;
            return true;
        }
        if (CoverageDiskPhotoSha256 == null)
        {
            SetCoverageDisk(null);
            return true;
        }
        if (!sources.Image.HasDigest || CoverageDiskPhotoSha256 == sources.Image.Content) return false;
        SetCoverageDisk(null);
        return true;
    }
}

/// <summary>Photo-pixel coverage only. It never changes the optical principal point or radial map.</summary>
internal static class PhotoCoverageDisk
{
    internal static ImageDisk Resolve(UserSettings settings, LensDisk defaultDisk, int width, int height,
        string? photoSha256 = null) => Resolve(settings,
            new ImageDisk(defaultDisk.CenterX, defaultDisk.CenterY, defaultDisk.Radius), width, height, photoSha256);

    internal static ImageDisk Resolve(UserSettings settings, ImageDisk defaultDisk, int width, int height,
        string? photoSha256 = null)
    {
        ImageDisk selected = settings.ManualCoverageDisk ?? defaultDisk;
        if (settings.ManualCoverageDisk != null)
        {
            photoSha256 ??= SourceIdentity.Read(settings.SkyImage, null, true).Content;
            if (settings.CoverageDiskPhotoSha256 == null || settings.CoverageDiskPhotoSha256 != photoSha256)
                throw new InvalidOperationException("The saved coverage disk does not belong to this photo. Refine its edge again.");
        }
        Validate(selected, width, height);
        return selected;
    }

    internal static bool IsValid(ImageDisk? disk, int width, int height) => disk != null && width >= 2 && height >= 2 &&
        double.IsFinite(disk.CenterX) && disk.CenterX >= 0 && disk.CenterX <= width - 1 &&
        double.IsFinite(disk.CenterY) && disk.CenterY >= 0 && disk.CenterY <= height - 1 &&
        double.IsFinite(disk.RadiusPixels) && disk.RadiusPixels > 0 &&
        disk.RadiusPixels <= double.Hypot(width, height);

    internal static void Validate(ImageDisk disk, int width, int height)
    {
        if (!IsValid(disk, width, height))
            throw new ArgumentException("Coverage needs a finite center inside the oriented photo and a positive radius no larger than its diagonal.", nameof(disk));
    }
}