using System.Runtime.InteropServices;
using SafeRamGuard.Core.Abstractions;

namespace SafeRamGuard.Diagnostics.Windows;

public sealed class WindowsForegroundProcessProvider : IForegroundProcessProvider
{
    public int? GetForegroundProcessId()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero)
            return null;

        _ = GetWindowThreadProcessId(window, out uint processId);
        return processId == 0 ? null : checked((int)processId);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
}
