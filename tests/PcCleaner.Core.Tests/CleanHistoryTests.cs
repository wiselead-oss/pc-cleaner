using PcCleaner.Presentation.Services;

namespace PcCleaner.Core.Tests;

public sealed class CleanHistoryTests
{
    private sealed class MemoryStore : ISettingsStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? Get(string key) => Values.GetValueOrDefault(key);

        public void Set(string key, string value) => Values[key] = value;
    }

    [Fact]
    public void Read_WithNothingStored_IsEmpty() =>
        Assert.Empty(new CleanHistory(new MemoryStore()).Read());

    [Fact]
    public void Add_KeepsRecordsOldestFirstAndRoundTrips()
    {
        var store = new MemoryStore();
        var history = new CleanHistory(store);
        history.Add(DateTimeOffset.FromUnixTimeSeconds(1000), 500);
        history.Add(DateTimeOffset.FromUnixTimeSeconds(2000), 900);

        IReadOnlyList<CleanRecord> read = new CleanHistory(store).Read();

        Assert.Equal([500L, 900L], read.Select(r => r.Bytes));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(2000), read[1].At);
    }

    [Fact]
    public void Add_DropsTheOldestBeyondTheLimit()
    {
        var history = new CleanHistory(new MemoryStore());
        for (int i = 1; i <= CleanHistory.MaxRecords + 3; i++)
        {
            history.Add(DateTimeOffset.FromUnixTimeSeconds(i), i);
        }

        IReadOnlyList<CleanRecord> read = history.Read();

        Assert.Equal(CleanHistory.MaxRecords, read.Count);
        Assert.Equal(4, read[0].Bytes);
    }

    [Fact]
    public void Add_IgnoresACleanThatRemovedNothing()
    {
        var history = new CleanHistory(new MemoryStore());
        history.Add(DateTimeOffset.UnixEpoch, 0);

        Assert.Empty(history.Read());
    }

    [Fact]
    public void Read_SkipsLinesThatDoNotParse()
    {
        var store = new MemoryStore();
        store.Values["CleanHistory"] = "garbage\n100:200\n-5:10\n300:abc";

        IReadOnlyList<CleanRecord> read = new CleanHistory(store).Read();

        Assert.Single(read);
        Assert.Equal(200, read[0].Bytes);
    }
}
