using System.Runtime.InteropServices;
using Island.Core.Widgets;

namespace Island.Platform.Windows.Widgets;

/// <summary>
/// Adapters come from DXGI, their load and memory from the same performance counters Task Manager uses,
/// whoever made the card. Counters stay open only between <see cref="Read"/> and <see cref="Close"/>.
/// One caller at a time.
/// </summary>
public sealed class GpuReader : IDisposable
{
    private const uint FormatDouble = 0x200, MoreData = 0x800007D2, SoftwareAdapter = 2;

    private readonly Lock _gate = new();
    private nint _query, _engines, _memory;
    private bool _disposed;
    private List<(long Luid, string Name, ulong Total)> _adapters = [];

    public IReadOnlyList<GpuReading> Read()
    {
        lock (_gate)
        {
            if (_disposed)
                return [];
            bool opened = _query == 0;
            if (opened)
                Open();
            bool collected = _query != 0 && PdhCollectQueryData(_query) == 0;

            var engines = new List<GpuEngineSample>();
            var memory = new Dictionary<long, ulong>();
            if (collected)
            {
                foreach (var (name, value) in Values(_engines))
                    if (Metrics.TryParseGpuInstance(name, out long luid, out string engine))
                        engines.Add(new(luid, engine, value));
                foreach (var (name, value) in Values(_memory))
                    if (Metrics.TryParseGpuInstance(name, out long luid, out _))
                        memory[luid] = memory.GetValueOrDefault(luid) + (ulong)value;
            }
            // Load is a rate: straight after opening there is no time to measure it over.
            return [.. _adapters.Select(a => new GpuReading(a.Luid, a.Name, opened ? null : Metrics.Gpu(a.Luid, engines),
                memory.TryGetValue(a.Luid, out ulong used) ? used : null, a.Total == 0 ? null : a.Total,
                Temperature(a.Luid)))];
        }
    }

    public void Close()
    {
        lock (_gate)
        {
            if (_query != 0)
                _ = PdhCloseQuery(_query);
            _query = 0;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            Close();
        }
    }

    private void Open()
    {
        _adapters = Adapters();
        if (PdhOpenQuery(null, 0, out _query) != 0)
        {
            _query = 0;
            return;
        }
        // A counter that is missing leaves its handle zero and simply yields nothing.
        if (PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", 0, out _engines) != 0)
            _engines = 0;
        if (PdhAddEnglishCounter(_query, @"\GPU Adapter Memory(*)\Dedicated Usage", 0, out _memory) != 0)
            _memory = 0;
        _ = PdhCollectQueryData(_query); // load is a rate, so it needs an earlier sample
    }

    private static List<(string Name, double Value)> Values(nint counter)
    {
        var values = new List<(string, double)>();
        if (counter == 0)
            return values;
        uint size = 0;
        if (PdhGetFormattedCounterArray(counter, FormatDouble, ref size, out _, 0) != MoreData)
            return values;
        nint buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, FormatDouble, ref size, out uint count, buffer) != 0)
                return values;
            int stride = Marshal.SizeOf<CounterItem>();
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + i * stride);
                if (item.Status is 0 or 1 && Marshal.PtrToStringUni(item.Name) is { } name) // valid or new data
                    values.Add((name, item.Value));
            }
            return values;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public static IReadOnlyList<string> AdapterNames() => [.. Adapters().Select(a => a.Item2)];

    // WDDM 2.4+, d3dkmthk.h. Use the same DXGI LUID as the load counters, never a vendor index.
    private static double? Temperature(long luid)
    {
        var adapter = new OpenAdapter { Luid = luid };
        if (D3DKMTOpenAdapterFromLuid(ref adapter) != 0)
            return null;
        try
        {
            const uint adapterPerfData = 62; // KMTQAITYPE_ADAPTERPERFDATA
            var data = new AdapterPerfData[1]; // zero-initialised, physical index 0
            var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try
            {
                var query = new QueryAdapterInfo
                {
                    Handle = adapter.Handle, Type = adapterPerfData,
                    Data = pin.AddrOfPinnedObject(), Size = (uint)Marshal.SizeOf<AdapterPerfData>(),
                };
                return D3DKMTQueryAdapterInfo(in query) == 0 ? Metrics.GpuCelsius(data[0].Temperature) : null;
            }
            finally { pin.Free(); }
        }
        finally { _ = D3DKMTCloseAdapter(in adapter.Handle); }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct OpenAdapter
    {
        public long Luid;
        public uint Handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryAdapterInfo
    {
        public uint Handle, Type;
        public nint Data;
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterPerfData
    {
        public uint PhysicalAdapterIndex;
        public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOC, MemoryBandwidth, PcieBandwidth;
        public uint FanRpm, Power, Temperature;
        public byte PowerStateOverride;
    }

    [DllImport("gdi32.dll")] private static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapter adapter);
    [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(in QueryAdapterInfo query);
    [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(in uint handle);

    private static List<(long, string, ulong)> Adapters()
    {
        var adapters = new List<(long, string, ulong)>();
        var id = typeof(IDxgiFactory1).GUID;
        if (CreateDXGIFactory1(in id, out var factory) != 0)
            return adapters;
        try
        {
            for (uint i = 0; factory.EnumAdapters1(i, out var adapter) == 0; i++)
            {
                if (adapter.GetDesc1(out var description) == 0 && (description.Flags & SoftwareAdapter) == 0)
                    adapters.Add((description.Luid, description.Description.Trim(), description.DedicatedVideoMemory));
                Marshal.ReleaseComObject(adapter);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
        return adapters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public nint Name;
        public uint Status;
        public double Value;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint VendorId, DeviceId, SubSysId, Revision;
        public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public long Luid;
        public uint Flags;
    }

    // The empty-named methods hold vtable places that are never called.
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDxgiFactory1
    {
        void _0(); void _1(); void _2(); void _3(); // IDXGIObject
        void _4(); void _5(); void _6(); void _7(); void _8(); // IDXGIFactory
        [PreserveSig] int EnumAdapters1(uint index, out IDxgiAdapter1 adapter);
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDxgiAdapter1
    {
        void _0(); void _1(); void _2(); void _3(); // IDXGIObject
        void _4(); void _5(); void _6(); // IDXGIAdapter
        [PreserveSig] int GetDesc1(out AdapterDescription description);
    }

    [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(in Guid id, out IDxgiFactory1 factory);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQuery(string? source, nint userData, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounter(nint query, string path, nint userData, out nint counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint bufferSize, out uint count, nint buffer);
    [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(nint query);
}
