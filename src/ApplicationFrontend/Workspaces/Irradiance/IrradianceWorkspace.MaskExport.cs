using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace SolarShade.Desktop;

public sealed partial class IrradianceWorkspace
{
    private readonly Button exportMaskPng = new() { Content = "Export mask PNG…", IsEnabled = false, Margin = new(0, 4, 6, 4) };
    internal Func<string, string?>? MaskExportPathSelector { get; set; }
    private bool maskPngExporting;
    private bool HasExportableSavedMask => !closing && !updating && !calibrating && !exporting && !removingMask &&
        !photoChanging && !photoCleanupFailed && !photoUnavailable && maskPreparation == null && !controller.Verifying &&
        !settings.NoMaskSelected && displayedAsset != null && displayedAsset.Variant?.Id == settings.SelectedMaskId;
    private bool CanExportMaskPng => !maskPngExporting && HasExportableSavedMask;

    private async Task ExportSelectedMaskPng()
    {
        if (maskPngExporting) return;
        maskPngExporting = true;
        RefreshButtons();
        try
        {
            await RecheckSourcesAsync();
            await InputsSettled;
            if (!HasExportableSavedMask || displayedAsset is not { } source) return;
            var selection = settings with { };
            string filename = Path.GetFileNameWithoutExtension(selection.SkyImage) + "-mask.png";
            string? destination;
            if (MaskExportPathSelector != null) destination = MaskExportPathSelector(filename);
            else
            {
                var dialog = new SaveFileDialog
                {
                    Title = "Export selected saved mask", Filter = "PNG mask (*.png)|*.png", DefaultExt = ".png",
                    AddExtension = true, OverwritePrompt = true, FileName = filename
                };
                destination = dialog.ShowDialog(owner) == true ? dialog.FileName : null;
            }
            if (destination == null) return;
            // Closing a native file chooser activates its owner and starts source verification.
            await RecheckSourcesAsync();
            await InputsSettled;
            if (!HasExportableSavedMask || settings.SelectedMaskId != selection.SelectedMaskId ||
                settings.SkyImage != selection.SkyImage || settings.Model != selection.Model ||
                settings.Resolution != selection.Resolution || settings.CenteredDisk != selection.CenteredDisk)
                throw new IOException("The selected photo or mask changed. Export the current selection again.");
            MaskPngExport.Write(selection, source, destination);
            detail.Text = "Saved mask PNG exported: " + destination;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            detail.Text = "Could not export saved mask: " + ex.Message;
            // An output failure does not invalidate a calculation. Source changes still do.
            RecheckSources();
        }
        finally
        {
            maskPngExporting = false;
            if (!closing) RefreshButtons();
        }
    }
}
