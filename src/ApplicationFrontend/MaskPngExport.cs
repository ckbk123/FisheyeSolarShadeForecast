using System.Security.Cryptography;
using OpenCvSharp;

namespace SolarShade.Desktop;

/// <summary>Exports the verified saved selection, never the preview or a previous calculation.</summary>
internal static class MaskPngExport
{
    private static string FolderPrefix(string path)
    {
        string full = Path.GetFullPath(path);
        return Path.EndsInDirectorySeparator(full) ? full : full + Path.DirectorySeparatorChar;
    }

    internal static void Write(UserSettings selection, MaskAsset expected, string destination)
    {
        if (selection.NoMaskSelected || selection.SelectedMaskId != expected.Variant?.Id)
            throw new InvalidOperationException("Select a saved mask before exporting it.");
        string photo = PortablePaths.Resolve(selection.SkyImage);
        destination = Path.GetFullPath(destination);
        string dataRoot = FolderPrefix(AppData.Root);
        string debugRoot = FolderPrefix(DebugDataRun.DefaultRoot);
        if (destination.StartsWith(dataRoot, StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(debugRoot, StringComparison.OrdinalIgnoreCase) ||
            InputDependencies.Capture(selection).SourcePaths.Any(p =>
                string.Equals(Path.GetFullPath(p), destination, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("Choose a separate export folder outside managed Data and Debug Data. The photo and saved mask sources must stay unchanged.");
        if (!string.Equals(Path.GetExtension(destination), ".png", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a PNG destination.", nameof(destination));

        using var photoLock = File.OpenRead(photo);
        string photoHash = Convert.ToHexString(SHA256.HashData(photoLock));
        if (photoHash != expected.PhotoSha256)
            throw new IOException("The photo changed. Reopen its saved mask before exporting.");
        byte[] png;
        if (selection.SelectedMaskId is { } id)
        {
            var loaded = ManualMaskStore.Load(photo, id);
            if (!ManualMaskStore.IsCompatible(loaded.Variant, selection))
                throw new IOException("Use this saved mask's original AI settings before exporting.");
            png = loaded.Png;
        }
        else
        {
            var cached = AppServices.LoadCachedAiMask(selection)
                ?? throw new IOException("Generate or select a saved mask before exporting.");
            png = cached.Png;
        }
        if (!SHA256.HashData(png).AsSpan().SequenceEqual(SHA256.HashData(expected.Png)))
            throw new IOException("The saved mask changed. Reselect it before exporting.");
        using var pixels = Cv2.ImDecode(png, ImreadModes.Grayscale);
        if (pixels.Empty() || pixels.Width != expected.Result.Width || pixels.Height != expected.Result.Height)
            throw new InvalidDataException("The saved mask dimensions do not match the photo.");
        int height = pixels.Height;
        var row = new byte[pixels.Width];
        for (int y = 0; y < height; y++)
        {
            System.Runtime.InteropServices.Marshal.Copy(pixels.Ptr(y), row, 0, row.Length);
            if (row.AsSpan().IndexOfAnyExcept((byte)0, (byte)255) >= 0)
                throw new InvalidDataException("The saved mask must contain only black and white pixels.");
        }

        string parent = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(parent);
        string temporary = Path.Combine(parent, "." + Path.GetFileName(destination) + "." + Guid.NewGuid().ToString("N") + ".partial");
        try
        {
            File.WriteAllBytes(temporary, png);
            File.Move(temporary, destination, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
