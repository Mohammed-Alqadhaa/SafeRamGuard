using Microsoft.VisualStudio.TestTools.UnitTesting;
using SafeRamGuard.Core.Events;
using SafeRamGuard.Diagnostics.Windows;

namespace SafeRamGuard.Tests;

[TestClass]
public sealed class LocalJsonIncidentStoreTests
{
    [TestMethod]
    public void Events_RoundTripAsJsonLines()
    {
        string root = Path.Combine(Path.GetTempPath(), "SafeRamGuardTests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new LocalJsonIncidentStore(root);
            store.Write(new SafeRamEvent(1001, DateTimeOffset.UtcNow, "Pressure", "High", "Test event"));
            var recent = store.ReadRecent(5);
            Assert.AreEqual(1, recent.Count);
            Assert.AreEqual(1001, recent[0].EventId);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }
}
