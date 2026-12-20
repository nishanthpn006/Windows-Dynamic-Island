using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Island.Core.Layout;
using Island.Platform.Windows.Windowing;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage.Streams;

namespace Island.Platform.Windows.Capture;

/// <summary>
/// Records one monitor to an MP4, picture only, with Windows.Graphics.Capture and the Windows encoder.
/// Windows draws its own border around what is being captured. One recording per instance.
/// </summary>
public sealed class ScreenRecorder : IDisposable
{
    private const int FramesPerSecond = 30;
    private static readonly TimeSpan FrameTime = TimeSpan.FromSeconds(1.0 / FramesPerSecond);

    private readonly Stopwatch _clock = new();
    private readonly object _gate = new();
    private IDirect3DDevice? _device;
    private Direct3D11CaptureFramePool? _frames;
    private GraphicsCaptureSession? _session;
    private IRandomAccessStream? _stream;
    private Task? _writing;
    private IBuffer? _latest;
    private TimeSpan _next;
    private volatile bool _stopping;
    private int _copying, _width, _height;

    /// <summary>The file being written.</summary>
    public string? Path { get; private set; }

    public TimeSpan Elapsed => _clock.Elapsed;

    /// <summary>Recording ended without being asked to: the monitor went away or the encoder failed.</summary>
    public event Action? Ended;

    public static bool IsSupported => GraphicsCaptureSession.IsSupported();

    /// <param name="area">The bounds of the monitor to record.</param>
    public async Task StartAsync(PixelRect area, IReadOnlyList<string> folders)
    {
        var item = ItemFor(Monitor(area));
        item.Closed += (_, _) => Ended?.Invoke();
        _device = CreateDevice();
        _frames = Direct3D11CaptureFramePool.CreateFreeThreaded(
            _device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size);
        _frames.FrameArrived += OnFrame;
        _session = _frames.CreateCaptureSession(item);
        // H.264 wants even sizes.
        (_width, _height) = (item.Size.Width & ~1, item.Size.Height & ~1);
        _session.StartCapture();

        // The encoder needs a first picture before it can begin.
        for (int n = 0; n < 100 && _latest is null; n++)
            await Task.Delay(20);
        if (_latest is null)
            throw new IOException("No picture arrived from the screen.");

        var file = CaptureFile.Create(folders, "Recording", ".mp4");
        Path = file.Name;
        _stream = file.AsRandomAccessStream();

        var input = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)_width, (uint)_height);
        var source = new MediaStreamSource(new VideoStreamDescriptor(input)) { BufferTime = TimeSpan.Zero };
        source.Starting += (_, e) => e.Request.SetActualStartPosition(TimeSpan.Zero);
        source.SampleRequested += OnSampleRequested;

        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
        profile.Audio = null;
        profile.Video.Width = (uint)_width;
        profile.Video.Height = (uint)_height;
        profile.Video.FrameRate.Numerator = FramesPerSecond;
        profile.Video.FrameRate.Denominator = 1;
        profile.Video.Bitrate = 8_000_000;
        var transcoder = new MediaTranscoder { HardwareAccelerationEnabled = true };
        var prepared = await transcoder.PrepareMediaStreamSourceTranscodeAsync(source, _stream, profile);
        if (!prepared.CanTranscode)
            throw new IOException($"Windows cannot encode this screen: {prepared.FailureReason}.");

        _clock.Start();
        _writing = WriteAsync(prepared);
    }

    /// <summary>Finishes the file. Safe to call once recording has already ended.</summary>
    public async Task StopAsync()
    {
        _stopping = true;
        _clock.Stop();
        try
        {
            if (_writing is not null)
                await _writing;
        }
        finally
        {
            Dispose();
        }
    }

    private async Task WriteAsync(PrepareTranscodeResult prepared)
    {
        try
        {
            await prepared.TranscodeAsync();
        }
        finally
        {
            if (!_stopping)
                Ended?.Invoke();
        }
    }

    private async void OnSampleRequested(MediaStreamSource sender, MediaStreamSourceSampleRequestedEventArgs args)
    {
        var deferral = args.Request.GetDeferral();
        try
        {
            while (!_stopping && _clock.Elapsed < _next)
                await Task.Delay(5);
            if (_stopping)
                return; // no sample ends the stream
            IBuffer? picture;
            lock (_gate)
                picture = _latest;
            // Stamped with the real time, so a slow machine drops frames instead of slowing the video.
            var now = _clock.Elapsed > _next ? _clock.Elapsed : _next;
            var sample = MediaStreamSample.CreateFromBuffer(picture, now);
            sample.Duration = FrameTime;
            args.Request.Sample = sample;
            _next = now + FrameTime;
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>Windows sends a frame only when the screen changes; the last one is repeated meanwhile.</summary>
    private async void OnFrame(Direct3D11CaptureFramePool sender, object args)
    {
        try
        {
            using var frame = sender.TryGetNextFrame();
            if (frame is null || _stopping || Interlocked.Exchange(ref _copying, 1) == 1)
                return;
            try
            {
                using var bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
                var picture = Fit(bitmap);
                lock (_gate)
                    _latest = picture;
            }
            finally
            {
                _copying = 0;
            }
        }
        catch (Exception e) when (e is COMException or ObjectDisposedException)
        {
            // A frame that arrives as capture closes is of no use.
        }
    }

    /// <summary>
    /// The picture at the size being encoded, bottom row first, which is how Windows' encoder reads
    /// uncompressed colour. A changed resolution is cropped or padded.
    /// </summary>
    private IBuffer Fit(SoftwareBitmap bitmap)
    {
        var whole = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyToBuffer(whole.AsBuffer());
        var fitted = new byte[_width * _height * 4];
        int row = Math.Min(_width, bitmap.PixelWidth) * 4;
        for (int y = 0; y < Math.Min(_height, bitmap.PixelHeight); y++)
            Array.Copy(whole, y * bitmap.PixelWidth * 4, fitted, (_height - 1 - y) * _width * 4, row);
        return fitted.AsBuffer();
    }

    // The desktop route: asking by display id is refused to an app that has package identity
    // without the capture capability.
    private static GraphicsCaptureItem ItemFor(nint monitor)
    {
        var interop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
        nint item = interop.CreateForMonitor(monitor, new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"));
        try
        {
            return GraphicsCaptureItem.FromAbi(item);
        }
        finally
        {
            Marshal.Release(item);
        }
    }

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGraphicsCaptureItemInterop
    {
        nint CreateForWindow(nint window, in Guid id);
        nint CreateForMonitor(nint monitor, in Guid id);
    }

    private static nint Monitor(PixelRect area) => Native.MonitorFromPoint(
        new Native.POINT { X = area.X + area.Width / 2, Y = area.Y + area.Height / 2 }, 2 /* nearest */);

    private static IDirect3DDevice CreateDevice()
    {
        // Hardware first, then the software renderer (remote desktop and some virtual machines).
        nint d3d = 0;
        foreach (int driver in new[] { 1, 5 })
        {
            if (D3D11CreateDevice(0, driver, 0, 0x20 /* BGRA */, 0, 0, 7, out d3d, 0, 0) >= 0)
                break;
        }
        if (d3d == 0)
            throw new IOException("No graphics device is available for capture.");
        nint dxgi = 0, inspectable = 0;
        try
        {
            var id = new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c"); // IDXGIDevice
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d3d, in id, out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out inspectable));
            return WinRT.MarshalInterface<IDirect3DDevice>.FromAbi(inspectable);
        }
        finally
        {
            if (inspectable != 0)
                Marshal.Release(inspectable);
            if (dxgi != 0)
                Marshal.Release(dxgi);
            Marshal.Release(d3d);
        }
    }

    public void Dispose()
    {
        _stopping = true;
        _clock.Stop();
        _session?.Dispose();
        _frames?.Dispose();
        _stream?.Dispose();
        _device?.Dispose();
        (_session, _frames, _stream, _device, _latest) = (null, null, null, null, null);
    }

    [DllImport("d3d11.dll")]
    private static extern int D3D11CreateDevice(nint adapter, int driverType, nint software, uint flags,
        nint levels, uint levelCount, uint sdkVersion, out nint device, nint level, nint context);

    [DllImport("d3d11.dll")]
    private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint device);
}
