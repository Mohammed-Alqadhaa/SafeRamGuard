namespace SafeRamGuard.App;

public partial class MainWindow
{
    protected override void OnClosed(EventArgs e)
    {
        _memoryProvider.Dispose();
        base.OnClosed(e);
    }
}
