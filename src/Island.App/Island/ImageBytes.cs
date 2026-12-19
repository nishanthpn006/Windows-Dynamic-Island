using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Island.App.Island;

/// <summary>
/// Puts encoded picture bytes into an Image. The old picture stays until the new one is decoded, so
/// nothing flickers, and a slow decode cannot overwrite a newer one.
/// </summary>
internal sealed class ImageBytes(Image image, int decodeWidth)
{
    private byte[]? _shown;

    public async void Show(byte[]? bytes)
    {
        if (ReferenceEquals(bytes, _shown))
            return;
        _shown = bytes;
        if (bytes is null)
        {
            image.Source = null;
            return;
        }

        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);
            var bitmap = new BitmapImage { DecodePixelWidth = decodeWidth };
            await bitmap.SetSourceAsync(stream);
            if (ReferenceEquals(bytes, _shown))
                image.Source = bitmap;
        }
        catch (Exception) // not a picture: the fallback behind the Image shows instead
        {
            if (ReferenceEquals(bytes, _shown))
                image.Source = null;
        }
    }
}
