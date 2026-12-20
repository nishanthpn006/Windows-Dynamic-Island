using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Island.Core.Layout;
using Windows.Graphics.Imaging;

namespace Island.Platform.Windows.Capture;

/// <summary>A picture of one monitor, saved as a PNG. The clipboard is not touched.</summary>
public static class Screenshot
{
    /// <param name="folders">In order of preference.</param>
    /// <returns>The file written.</returns>
    public static async Task<string> SaveAsync(PixelRect area, IReadOnlyList<string> folders)
    {
        byte[] pixels = Grab(area);
        var file = CaptureFile.Create(folders, "Screenshot", ".png");
        using var stream = file.AsRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore,
            (uint)area.Width, (uint)area.Height, 96, 96, pixels);
        await encoder.FlushAsync();
        return file.Name;
    }

    /// <summary>Leaves one of the app's own windows out of captures, or lets it back in.</summary>
    public static void Exclude(nint window, bool excluded) =>
        SetWindowDisplayAffinity(window, excluded ? 0x11u /* WDA_EXCLUDEFROMCAPTURE */ : 0u);

    /// <summary>Top row first, four bytes a pixel.</summary>
    private static byte[] Grab(PixelRect area)
    {
        nint screen = GetDC(0), memory = 0, bitmap = 0;
        try
        {
            memory = CreateCompatibleDC(screen);
            var header = new BitmapHeader
            {
                Size = Marshal.SizeOf<BitmapHeader>(), Width = area.Width, Height = -area.Height, Planes = 1, Bits = 32,
            };
            bitmap = CreateDIBSection(screen, in header, 0, out nint bits, 0, 0);
            if (memory == 0 || bitmap == 0)
                throw new IOException("Windows could not make room for the picture.");
            nint previous = SelectObject(memory, bitmap);
            bool copied = BitBlt(memory, 0, 0, area.Width, area.Height, screen, area.X, area.Y,
                0x00CC0020 /* SRCCOPY */ | 0x40000000 /* CAPTUREBLT */);
            SelectObject(memory, previous);
            if (!copied) // the lock screen and permission prompts cannot be read
                throw new UnauthorizedAccessException("Windows did not allow the screen to be read.");
            var pixels = new byte[area.Width * area.Height * 4];
            Marshal.Copy(bits, pixels, 0, pixels.Length);
            return pixels;
        }
        finally
        {
            if (bitmap != 0)
                DeleteObject(bitmap);
            if (memory != 0)
                DeleteDC(memory);
            ReleaseDC(0, screen);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public int Size, Width, Height;
        public short Planes, Bits;
        public int Compression, ImageSize, XPixels, YPixels, ColoursUsed, ColoursImportant;
    }

    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint context);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(nint window, uint affinity);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint context);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint context);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint context, nint item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint item);
    [DllImport("gdi32.dll")]
    private static extern nint CreateDIBSection(nint context, in BitmapHeader header, uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(nint target, int x, int y, int width, int height, nint source, int sourceX, int sourceY, int operation);
}
