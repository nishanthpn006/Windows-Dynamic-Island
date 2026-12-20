using Island.Core;
using Island.Core.State;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Island.App.Island;

/// <summary>Getting files onto the shelf: the picker, and dragging onto the island.</summary>
public sealed partial class IslandWindow
{
    private async void PickFiles()
    {
        if (_picking)
            return;
        _picking = true;
        _window.TakeFocus();
        Hold(HoldReason.Picking); // the island stays while the picker is up
        try
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id);
            var chosen = await picker.PickMultipleFilesAsync();
            _shelf.Shelf.Add(chosen.Select(f => f.Path));
        }
        catch (Exception e)
        {
            _logger.LogError("The file picker failed: {Error}", e.GetType().Name);
        }
        finally
        {
            _picking = false;
            Release(HoldReason.Picking);
        }
    }

    /// <summary>A program for a launch slot.</summary>
    private async void PickApp()
    {
        if (_picking)
            return;
        _picking = true;
        _window.TakeFocus();
        Hold(HoldReason.Picking);
        try
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id);
            picker.FileTypeFilter.Add(".exe");
            picker.FileTypeFilter.Add(".lnk");
            if (await picker.PickSingleFileAsync() is { } chosen)
                Body.Launcher.Add(chosen.Path);
        }
        catch (Exception e)
        {
            _logger.LogError("The file picker failed: {Error}", e.GetType().Name);
        }
        finally
        {
            _picking = false;
            Release(HoldReason.Picking);
        }
    }

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        if (!Offers(e))
            return;
        Hold(HoldReason.Dragging); // opens a closed island
        Body.ShowTab(IslandTab.Files);
    }

    private void OnDragOver(object sender, DragEventArgs e) => Offers(e);

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        // Also raised between elements inside the island, where DragEnter follows and holds again. Asking
        // where the pointer is would miss a drag cancelled over the pill and leave the island held.
        EndDrag();
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (!Offers(e))
            return;
        var deferral = e.GetDeferral();
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            _shelf.Shelf.Add(items.OfType<StorageFile>().Select(f => f.Path));
        }
        catch (Exception x)
        {
            _logger.LogWarning("Dropped items could not be read: {Error}", x.GetType().Name);
        }
        finally
        {
            deferral.Complete();
            EndDrag();
        }
    }

    private void EndDrag()
    {
        Release(HoldReason.Dragging);
        _controller.ReportPointer(PointerInside());
    }

    /// <summary>Accepts files as a link, so the program they come from never moves them.</summary>
    private static bool Offers(DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
            return false;
        e.AcceptedOperation = e.AllowedOperations.HasFlag(DataPackageOperation.Link)
            ? DataPackageOperation.Link
            : DataPackageOperation.Copy;
        return true;
    }
}
