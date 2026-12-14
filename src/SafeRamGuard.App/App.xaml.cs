namespace SafeRamGuard.App;

public partial class App : System.Windows.Application
{
    private ProcessHistoryBackgroundService? _processHistoryService;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        _processHistoryService = new ProcessHistoryBackgroundService();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        _processHistoryService?.Dispose();
        base.OnExit(e);
    }
}
