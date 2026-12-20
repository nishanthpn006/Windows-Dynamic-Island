using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Island.Core.Clipboard;
using Island.Platform.Windows.Windowing;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Island.Platform.Windows.Clipboard;

/// <summary>
/// Hears about copies through a clipboard format listener, with no polling. Create and use on a UI
/// thread. Content is never logged.
/// </summary>
public sealed class WindowsClipboard : IClipboardSource
{
    private const uint WM_CLIPBOARDUPDATE = 0x31D, CF_DIB = 8, CF_UNICODETEXT = 13, GMEM_MOVEABLE = 0x2;
    private const int MaxImageSide = 8192, Attempts = 5;

    private readonly ILogger _logger;
    private readonly nint _hwnd;
    private readonly Native.SubclassProc _subclassProc; // held so the GC keeps the callback alive
    private readonly uint _png = RegisterClipboardFormat("PNG");
    private readonly uint _canInclude = RegisterClipboardFormat("CanIncludeInClipboardHistory");
    private readonly DispatcherQueueTimer _settle;
    private bool _listening, _disposed;

    public event Action<ClipboardCapture>? Copied;

    public WindowsClipboard(ILogger logger)
    {
        _logger = logger;
        _hwnd = Native.CreateWindowEx(0x80 /* toolwindow */, "STATIC", "IslandClipboard", 0, 0, 0, 0, 0, 0, 0, 0, 0);
        _subclassProc = WindowProc;
        Native.SetWindowSubclass(_hwnd, _subclassProc, 4, 0);

        // The writer may still be writing when the change is announced, and opening the clipboard then
        // makes its copy fail. So read once things have been quiet for a moment.
        _settle = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _settle.Interval = TimeSpan.FromMilliseconds(200);
        _settle.IsRepeating = false;
        _settle.Tick += (_, _) => Read();
    }

    public void SetEnabled(bool enabled)
    {
        if (_disposed || enabled == _listening)
            return;
        _listening = enabled
            ? AddClipboardFormatListener(_hwnd)
            : !RemoveClipboardFormatListener(_hwnd);
        _logger.LogInformation("clipboard listening={Listening}", _listening);
    }

    public async Task<bool> SetAsync(ClipboardEntry entry)
    {
        List<(uint Format, byte[] Data)> formats = [];
        if (entry.Text is not null)
        {
            formats.Add((CF_UNICODETEXT, System.Text.Encoding.Unicode.GetBytes(entry.Text + '\0')));
        }
        else if (entry.Png is not null)
        {
            formats.Add((_png, entry.Png));
            try
            {
                formats.Add((CF_DIB, await ToDibAsync(entry.Png)));
            }
            catch (Exception e)
            {
                _logger.LogWarning("clipboard image could not be converted: {Error}", e.GetType().Name);
            }
        }

        if (_disposed || formats.Count == 0 || !Open())
            return false;
        try
        {
            EmptyClipboard();
            bool all = true;
            foreach (var (format, data) in formats)
                all &= Put(format, data);
            return all;
        }
        finally
        {
            CloseClipboard();
        }
    }

    private nint WindowProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nuint data)
    {
        if (msg == WM_CLIPBOARDUPDATE)
        {
            _settle.Stop();
            _settle.Start();
            return 0;
        }
        return Native.DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    /// <summary>The program that put this on the clipboard, or else the one in front. Never logged.</summary>
    private static string? SourceApp()
    {
        nint window = GetClipboardOwner();
        if (window == 0)
            window = GetForegroundWindow();
        if (window == 0 || GetWindowThreadProcessId(window, out uint id) == 0)
            return null;
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)id);
            return process.ProcessName;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private async void Read()
    {
        try
        {
            if (!Open())
            {
                _logger.LogInformation("clipboard busy; copy not recorded");
                return;
            }

            List<string> formats = [];
            int? canInclude = null;
            string? text = null;
            byte[]? png = null, dib = null;
            string? source = SourceApp(); // asked at once, before the copier moves on
            try
            {
                for (uint format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format))
                {
                    var name = new char[128];
                    int length = GetClipboardFormatName(format, name, name.Length);
                    if (length > 0)
                        formats.Add(new string(name, 0, length));
                }
                if (IsClipboardFormatAvailable(_canInclude) && Get(_canInclude, 4) is { Length: 4 } flag)
                    canInclude = BitConverter.ToInt32(flag);

                // A copy marked private is not even read.
                if (canInclude != 0 && !formats.Contains("ExcludeClipboardContentFromMonitorProcessing")
                    && !formats.Contains("Clipboard Viewer Ignore"))
                {
                    if (IsClipboardFormatAvailable(CF_UNICODETEXT))
                        text = Text();
                    if (IsClipboardFormatAvailable(_png))
                        png = Get(_png, ClipboardRules.MaxImageBytes);
                    else if (IsClipboardFormatAvailable(CF_DIB))
                        dib = Get(CF_DIB, ClipboardRules.MaxImageBytes);
                }
            }
            finally
            {
                CloseClipboard();
            }

            if (dib is not null)
                png = await ToPngAsync(Bitmap(dib));
            else if (png is not null)
                png = await CheckedAsync(png);

            if (!_disposed && _listening)
                Copied?.Invoke(new ClipboardCapture(text, png, formats, canInclude, source));
        }
        catch (Exception e) // an unreadable format is skipped; only the kind of error is logged
        {
            _logger.LogWarning("clipboard content not supported: {Error}", e.GetType().Name);
        }
    }

    /// <summary>Another program may be holding the clipboard; try briefly, then give up.</summary>
    private bool Open()
    {
        for (int i = 0; i < Attempts; i++)
        {
            if (OpenClipboard(_hwnd))
                return true;
            Thread.Sleep(40);
        }
        return false;
    }

    /// <summary>Null when the data is missing or larger than allowed.</summary>
    private static byte[]? Get(uint format, int max)
    {
        nint handle = GetClipboardData(format);
        if (handle == 0 || (long)GlobalSize(handle) is var size && (size <= 0 || size > max))
            return null;
        nint pointer = GlobalLock(handle);
        if (pointer == 0)
            return null;
        try
        {
            var data = new byte[(int)GlobalSize(handle)];
            Marshal.Copy(pointer, data, 0, data.Length);
            return data;
        }
        finally
        {
            GlobalUnlock(handle);
        }
    }

    /// <summary>Reads no more than one character over the limit, which is enough for it to be refused.</summary>
    private static string? Text()
    {
        nint handle = GetClipboardData(CF_UNICODETEXT);
        nint pointer = handle == 0 ? 0 : GlobalLock(handle);
        if (pointer == 0)
            return null;
        try
        {
            int most = (int)Math.Min((long)GlobalSize(handle) / 2, ClipboardRules.MaxTextLength + 1);
            string text = Marshal.PtrToStringUni(pointer, most);
            int end = text.IndexOf('\0');
            return end < 0 ? text : text[..end];
        }
        finally
        {
            GlobalUnlock(handle);
        }
    }

    private static bool Put(uint format, byte[] data)
    {
        nint handle = GlobalAlloc(GMEM_MOVEABLE, (nuint)data.Length);
        nint pointer = handle == 0 ? 0 : GlobalLock(handle);
        if (pointer == 0)
            return false;
        Marshal.Copy(data, 0, pointer, data.Length);
        GlobalUnlock(handle);
        if (SetClipboardData(format, handle) != 0)
            return true; // the system owns it now
        GlobalFree(handle);
        return false;
    }

    /// <summary>A clipboard DIB is a BMP file without its first 14 bytes.</summary>
    private static byte[] Bitmap(byte[] dib)
    {
        int header = BitConverter.ToInt32(dib, 0);
        short bits = BitConverter.ToInt16(dib, 14);
        int compression = BitConverter.ToInt32(dib, 16);
        int colours = BitConverter.ToInt32(dib, 32);
        if (colours == 0 && bits <= 8)
            colours = 1 << bits;
        int masks = header == 40 && compression == 3 ? 12 : 0;

        var file = new byte[14 + dib.Length];
        "BM"u8.CopyTo(file);
        BitConverter.TryWriteBytes(file.AsSpan(2), file.Length);
        BitConverter.TryWriteBytes(file.AsSpan(10), 14 + header + masks + colours * 4);
        dib.CopyTo(file, 14);
        return file;
    }

    private static async Task<SoftwareBitmap?> DecodeAsync(byte[] picture, BitmapAlphaMode alpha = BitmapAlphaMode.Premultiplied)
    {
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(picture.AsBuffer());
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        return decoder.PixelWidth > MaxImageSide || decoder.PixelHeight > MaxImageSide
            ? null
            : await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, alpha);
    }

    /// <summary>Reads only the header: decoding a large picture just to measure it costs hundreds of megabytes.</summary>
    private static async Task<byte[]?> CheckedAsync(byte[] png)
    {
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(png.AsBuffer());
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        return decoder.PixelWidth > MaxImageSide || decoder.PixelHeight > MaxImageSide ? null : png;
    }

    private static async Task<byte[]?> ToPngAsync(byte[] picture)
    {
        using var bitmap = await DecodeAsync(picture);
        if (bitmap is null)
            return null;
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetSoftwareBitmap(bitmap);
        await encoder.FlushAsync();
        var png = new byte[stream.Size];
        stream.Seek(0);
        await stream.ReadAsync(png.AsBuffer(), (uint)png.Length, InputStreamOptions.None);
        return png;
    }

    /// <summary>Most programs paste pictures as a 32-bit bottom-up DIB.</summary>
    private static async Task<byte[]> ToDibAsync(byte[] png)
    {
        // Programs that read a DIB's alpha expect it unmultiplied, or edges paste dark.
        using var bitmap = await DecodeAsync(png, BitmapAlphaMode.Straight) ?? throw new InvalidDataException();
        int width = bitmap.PixelWidth, height = bitmap.PixelHeight, row = width * 4;
        var pixels = new byte[row * height];
        bitmap.CopyToBuffer(pixels.AsBuffer());

        var dib = new byte[40 + pixels.Length];
        BitConverter.TryWriteBytes(dib.AsSpan(0), 40);
        BitConverter.TryWriteBytes(dib.AsSpan(4), width);
        BitConverter.TryWriteBytes(dib.AsSpan(8), height);
        BitConverter.TryWriteBytes(dib.AsSpan(12), (short)1);
        BitConverter.TryWriteBytes(dib.AsSpan(14), (short)32);
        BitConverter.TryWriteBytes(dib.AsSpan(20), pixels.Length);
        for (int y = 0; y < height; y++)
            Array.Copy(pixels, y * row, dib, 40 + (height - 1 - y) * row, row);
        return dib;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        SetEnabled(false);
        _settle.Stop();
        _disposed = true;
        Native.RemoveWindowSubclass(_hwnd, _subclassProc, 4);
        Native.DestroyWindow(_hwnd);
    }

    [DllImport("user32.dll")] private static extern nint GetClipboardOwner();
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")] private static extern bool AddClipboardFormatListener(nint hwnd);
    [DllImport("user32.dll")] private static extern bool RemoveClipboardFormatListener(nint hwnd);
    [DllImport("user32.dll")] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] private static extern uint EnumClipboardFormats(uint format);
    [DllImport("user32.dll")] private static extern nint GetClipboardData(uint format);
    [DllImport("user32.dll")] private static extern nint SetClipboardData(uint format, nint data);
    [DllImport("user32.dll", EntryPoint = "RegisterClipboardFormatW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll", EntryPoint = "GetClipboardFormatNameW", CharSet = CharSet.Unicode)]
    private static extern int GetClipboardFormatName(uint format, [Out] char[] name, int max);
    [DllImport("kernel32.dll")] private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll")] private static extern nint GlobalFree(nint memory);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint memory);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint memory);
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(nint memory);
}
