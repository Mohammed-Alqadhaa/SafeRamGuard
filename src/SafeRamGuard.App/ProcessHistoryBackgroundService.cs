using SafeRamGuard.Diagnostics.Windows;

namespace SafeRamGuard.App;

public sealed class ProcessHistoryBackgroundService : IDisposable
{
    private readonly WindowsProcessMemorySnapshotProvider _provider = new();
    private readonly LocalProcessHistoryStore _store = new();
    private readonly System.Threading.Timer _timer;
    private int _running;

    public ProcessHistoryBackgroundService()
    {
        _timer = new System.Threading.Timer(_ => Capture(), null, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(1));
    }

    private void Capture()
    {
        if (Interlocked.Exchange(ref _running, 1) == 1) return;
        try
        {
            var samples = _provider.Capture();
            _store.AppendTopGroups(samples, DateTimeOffset.Now, 25);
        }
        catch { }
        finally { Volatile.Write(ref _running, 0); }
    }

    public void Dispose() => _timer.Dispose();
}
