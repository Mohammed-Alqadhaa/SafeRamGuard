using System.Diagnostics;
using SafeRamGuard.Core.Abstractions;
using SafeRamGuard.Core.Processes;

namespace SafeRamGuard.Diagnostics.Windows;

public sealed class WindowsProcessMemorySnapshotProvider : IProcessMemorySnapshotProvider
{
    public IReadOnlyList<ProcessMemorySnapshot> Capture()
    {
        var now = DateTimeOffset.Now;
        var results = new List<ProcessMemorySnapshot>();

        foreach (Process process in Process.GetProcesses())
        {
            try
            {
                DateTimeOffset? startTime = null;
                try { startTime = new DateTimeOffset(process.StartTime).ToUniversalTime(); }
                catch { }

                results.Add(new ProcessMemorySnapshot(
                    now,
                    process.Id,
                    process.ProcessName,
                    startTime,
                    ToUInt64(process.PrivateMemorySize64),
                    ToUInt64(process.WorkingSet64),
                    ToUInt64(process.PeakWorkingSet64),
                    process.Threads.Count,
                    process.HandleCount));
            }
            catch
            {
                // A process can exit or deny access between enumeration and sampling.
            }
            finally
            {
                process.Dispose();
            }
        }

        return results.OrderByDescending(x => x.PrivateBytes).ToArray();
    }

    private static ulong ToUInt64(long value) => value <= 0 ? 0UL : (ulong)value;
}
