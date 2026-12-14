using System.ComponentModel;
using System.Runtime.InteropServices;
using SafeRamGuard.Core.Abstractions;
using SafeRamGuard.Core.Memory;

namespace SafeRamGuard.Diagnostics.Windows;

public sealed class WindowsMemorySnapshotProvider : IMemorySnapshotProvider, IDisposable
{
    private readonly WindowsPagingPressureSampler _paging = new();
    private bool _disposed;

    public MemorySnapshot Capture()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var info = new PerformanceInformation { Size = (uint)Marshal.SizeOf<PerformanceInformation>() };
        if (!GetPerformanceInfo(ref info, info.Size))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        ulong pageSize = info.PageSize.ToUInt64();
        ulong physicalTotal = info.PhysicalTotal.ToUInt64() * pageSize;
        ulong physicalAvailable = info.PhysicalAvailable.ToUInt64() * pageSize;
        ulong physicalUsed = physicalTotal >= physicalAvailable ? physicalTotal - physicalAvailable : 0;
        ulong commitUsed = info.CommitTotal.ToUInt64() * pageSize;
        ulong commitLimit = info.CommitLimit.ToUInt64() * pageSize;
        ulong commitPeak = info.CommitPeak.ToUInt64() * pageSize;
        PagingPressureSample paging = _paging.Capture();

        return new MemorySnapshot(
            DateTimeOffset.Now,
            physicalTotal,
            physicalAvailable,
            physicalUsed,
            Percent(physicalUsed, physicalTotal),
            commitUsed,
            commitLimit,
            commitPeak,
            Percent(commitUsed, commitLimit),
            info.SystemCache.ToUInt64() * pageSize,
            info.KernelTotal.ToUInt64() * pageSize,
            info.KernelPaged.ToUInt64() * pageSize,
            info.KernelNonPaged.ToUInt64() * pageSize,
            info.ProcessCount,
            info.ThreadCount,
            info.HandleCount,
            paging.PagesInputPerSecond,
            paging.PageReadsPerSecond,
            paging.PageFaultsPerSecond,
            paging.Available);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _paging.Dispose();
        GC.SuppressFinalize(this);
    }

    private static double Percent(ulong used, ulong total) => total == 0 ? 0 : Math.Round((double)used / total * 100.0, 2);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPerformanceInfo(ref PerformanceInformation performanceInformation, uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct PerformanceInformation
    {
        public uint Size;
        public UIntPtr CommitTotal;
        public UIntPtr CommitLimit;
        public UIntPtr CommitPeak;
        public UIntPtr PhysicalTotal;
        public UIntPtr PhysicalAvailable;
        public UIntPtr SystemCache;
        public UIntPtr KernelTotal;
        public UIntPtr KernelPaged;
        public UIntPtr KernelNonPaged;
        public UIntPtr PageSize;
        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }
}
