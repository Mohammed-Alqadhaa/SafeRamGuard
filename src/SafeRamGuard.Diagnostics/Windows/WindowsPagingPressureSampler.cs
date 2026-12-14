using System.Runtime.InteropServices;

namespace SafeRamGuard.Diagnostics.Windows;

internal sealed class WindowsPagingPressureSampler : IDisposable
{
    private const uint PdhFmtDouble = 0x00000200;
    private const uint PdhCStatusValidData = 0x00000000;
    private const uint PdhCStatusNewData = 0x00000001;

    private readonly object _sync = new();
    private IntPtr _query;
    private IntPtr _pagesInputCounter;
    private IntPtr _pageReadsCounter;
    private IntPtr _pageFaultsCounter;
    private bool _available;
    private bool _disposed;

    public WindowsPagingPressureSampler()
    {
        try
        {
            if (PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0 || _query == IntPtr.Zero)
                return;

            if (PdhAddEnglishCounterW(_query, @"\Memory\Pages Input/sec", IntPtr.Zero, out _pagesInputCounter) != 0 ||
                PdhAddEnglishCounterW(_query, @"\Memory\Page Reads/sec", IntPtr.Zero, out _pageReadsCounter) != 0 ||
                PdhAddEnglishCounterW(_query, @"\Memory\Page Faults/sec", IntPtr.Zero, out _pageFaultsCounter) != 0)
            {
                Dispose();
                return;
            }

            // Rate counters require a baseline collection before meaningful values are available.
            if (PdhCollectQueryData(_query) == 0)
                _available = true;
        }
        catch
        {
            Dispose();
        }
    }

    public PagingPressureSample Capture()
    {
        lock (_sync)
        {
            if (!_available || _disposed || _query == IntPtr.Zero)
                return PagingPressureSample.Unavailable;

            try
            {
                if (PdhCollectQueryData(_query) != 0)
                    return PagingPressureSample.Unavailable;

                return new PagingPressureSample(
                    ReadCounter(_pagesInputCounter),
                    ReadCounter(_pageReadsCounter),
                    ReadCounter(_pageFaultsCounter),
                    true);
            }
            catch
            {
                return PagingPressureSample.Unavailable;
            }
        }
    }

    private static double ReadCounter(IntPtr counter)
    {
        if (counter == IntPtr.Zero)
            return 0;

        uint status = PdhGetFormattedCounterValue(counter, PdhFmtDouble, out _, out PdhFmtCounterValue value);
        if (status != 0 || (value.CStatus != PdhCStatusValidData && value.CStatus != PdhCStatusNewData))
            return 0;

        if (double.IsNaN(value.DoubleValue) || double.IsInfinity(value.DoubleValue) || value.DoubleValue < 0)
            return 0;

        return value.DoubleValue;
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _available = false;
            if (_query != IntPtr.Zero)
            {
                PdhCloseQuery(_query);
                _query = IntPtr.Zero;
            }
        }
        GC.SuppressFinalize(this);
    }

    ~WindowsPagingPressureSampler() => Dispose();

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQueryW(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out PdhFmtCounterValue value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);

    [StructLayout(LayoutKind.Explicit)]
    private struct PdhFmtCounterValue
    {
        [FieldOffset(0)] public uint CStatus;
        [FieldOffset(8)] public double DoubleValue;
    }
}

internal readonly record struct PagingPressureSample(
    double PagesInputPerSecond,
    double PageReadsPerSecond,
    double PageFaultsPerSecond,
    bool Available)
{
    public static PagingPressureSample Unavailable => new(0, 0, 0, false);
}
