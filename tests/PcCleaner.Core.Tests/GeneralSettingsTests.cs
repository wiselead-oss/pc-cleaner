using PcCleaner.Presentation.Services;

namespace PcCleaner.Core.Tests;

public sealed class GeneralSettingsTests
{
    private sealed class MemoryStore : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = [];

        public string? Get(string key) => _values.GetValueOrDefault(key);

        public void Set(string key, string value) => _values[key] = value;
    }

    [Fact]
    public void Defaults_ScanIsOffAndUpdateCheckIsOn()
    {
        var settings = new GeneralSettings(new MemoryStore());

        Assert.False(settings.ScanOnLaunch);
        Assert.True(settings.CheckUpdatesOnLaunch);
    }

    [Fact]
    public void Values_PersistAcrossInstances()
    {
        var store = new MemoryStore();
        new GeneralSettings(store) { ScanOnLaunch = true, CheckUpdatesOnLaunch = false };

        var reread = new GeneralSettings(store);

        Assert.True(reread.ScanOnLaunch);
        Assert.False(reread.CheckUpdatesOnLaunch);
    }
}
