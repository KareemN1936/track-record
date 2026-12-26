using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.Win32.Foundation;

namespace TrackRecord.Platform;

/// <summary>Opens the share window of Windows, which knows the phone, WhatsApp, mail and everything else that takes pictures.</summary>
internal static class ShareSheet
{
    /// <returns>Whether Windows could open it.</returns>
    public static async Task<bool> OpenAsync(HWND window, string path, string title)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var manager = DataTransferManagerInterop.GetForWindow(window);
            TypedEventHandler<DataTransferManager, DataRequestedEventArgs>? answer = null;
            answer = (_, request) =>
            {
                manager.DataRequested -= answer;
                var data = request.Request.Data;
                data.Properties.Title = title;
                data.SetStorageItems([file]);
                data.SetBitmap(RandomAccessStreamReference.CreateFromFile(file));
                data.RequestedOperation = DataPackageOperation.Copy;
            };
            manager.DataRequested += answer;
            DataTransferManagerInterop.ShowShareUIForWindow(window);
            return true;
        }
        catch (Exception exception)
            when (exception
                    is System.Runtime.InteropServices.COMException
                        or IOException
                        or UnauthorizedAccessException
                        or InvalidOperationException
                        or NotSupportedException
            )
        {
            return false;
        }
    }
}
