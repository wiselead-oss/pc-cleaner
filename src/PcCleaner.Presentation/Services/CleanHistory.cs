using System.Globalization;

namespace PcCleaner.Presentation.Services;

/// <summary>One finished clean: when it happened and how many bytes it removed.</summary>
public sealed record CleanRecord(DateTimeOffset At, long Bytes);

/// <summary>
/// The last few cleans, kept between launches so the dashboard can chart what PC Cleaner has done over time.
/// </summary>
/// <remarks>
/// Stored as one line per clean, "unix-seconds:bytes", under a single settings key. A line that does not parse
/// is dropped rather than failing the whole history, so a bad write can never stop the app from starting.
/// </remarks>
public sealed class CleanHistory
{
    public const int MaxRecords = 12;
    private const string Key = "CleanHistory";

    private readonly ISettingsStore _store;

    public CleanHistory(ISettingsStore store) => _store = store;

    /// <summary>The recorded cleans, oldest first.</summary>
    public IReadOnlyList<CleanRecord> Read()
    {
        string? raw = _store.Get(Key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var records = new List<CleanRecord>();
        foreach (string line in raw.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = line.Split(':');
            if (parts.Length == 2
                && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long seconds)
                && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long bytes)
                && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
            {
                records.Add(new CleanRecord(DateTimeOffset.FromUnixTimeSeconds(seconds), bytes));
            }
        }

        return records;
    }

    /// <summary>Forgets every recorded clean.</summary>
    public void Clear() => _store.Set(Key, string.Empty);

    /// <summary>Adds a clean, keeping only the newest <see cref="MaxRecords"/>. A clean that removed nothing is not recorded.</summary>
    public IReadOnlyList<CleanRecord> Add(DateTimeOffset at, long bytes)
    {
        List<CleanRecord> records = [.. Read()];
        if (bytes > 0)
        {
            records.Add(new CleanRecord(at, bytes));
        }

        if (records.Count > MaxRecords)
        {
            records.RemoveRange(0, records.Count - MaxRecords);
        }

        _store.Set(Key, string.Join('\n', records.Select(r => $"{r.At.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}:{r.Bytes.ToString(CultureInfo.InvariantCulture)}")));
        return records;
    }
}
