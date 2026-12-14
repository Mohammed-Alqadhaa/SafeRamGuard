using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SafeRamGuard.Core.Abstractions;
using SafeRamGuard.Core.Remediation;

namespace SafeRamGuard.Diagnostics.Windows;

public sealed class WindowsWorkingSetTrimmer : IWorkingSetTrimmer
{
    private const uint ProcessSetQuota = 0x0100;
    private const uint ProcessQueryInformation = 0x0400;

    public WorkingSetTrimResult Trim(int processId, string processName, ulong beforeWorkingSetBytes)
    {
        IntPtr handle = OpenProcess(ProcessSetQuota | ProcessQueryInformation, false, checked((uint)processId));
        if (handle == IntPtr.Zero)
        {
            string error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
            return new WorkingSetTrimResult(processId, processName, false, beforeWorkingSetBytes, beforeWorkingSetBytes, error);
        }

        try
        {
            if (!EmptyWorkingSet(handle))
            {
                string error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                return new WorkingSetTrimResult(processId, processName, false, beforeWorkingSetBytes, beforeWorkingSetBytes, error);
            }
        }
        finally
        {
            _ = CloseHandle(handle);
        }

        ulong after = beforeWorkingSetBytes;
        try
        {
            using Process process = Process.GetProcessById(processId);
            process.Refresh();
            long current = process.WorkingSet64;
            after = current <= 0 ? 0UL : (ulong)current;
        }
        catch
        {
            // The target can exit immediately after a successful trim.
            after = 0;
        }

        return new WorkingSetTrimResult(processId, processName, true, beforeWorkingSetBytes, after, null);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint processAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
