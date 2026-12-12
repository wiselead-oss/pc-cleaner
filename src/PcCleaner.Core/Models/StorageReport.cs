namespace PcCleaner.Core.Models;

/// <summary>One line of a breakdown: a label, the bytes it holds and how many files that is.</summary>
public sealed record StorageRow(string Label, long Bytes, long Files);

/// <summary>Everything one category holds, sliced the ways the Storage page shows it.</summary>
public sealed class CategoryStats
{
    public static readonly string[] AgeLabels = ["Last 30 days", "1 to 6 months", "6 to 12 months", "1 to 3 years", "Over 3 years"];

    public static readonly string[] SizeLabels = ["Under 1 MB", "1 to 10 MB", "10 to 100 MB", "100 MB to 1 GB", "Over 1 GB"];

    /// <summary>How many of the biggest files each category remembers by path.</summary>
    public const int TopFileCount = 25;

    public long Bytes { get; set; }

    public long Files { get; set; }

    /// <summary>The biggest files in the category, largest first. Only files that are worth acting on carry a path.</summary>
    public List<FileEntry> Top { get; } = [];

    public Dictionary<string, (long Bytes, long Files)> Extensions { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, (long Bytes, long Files)> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);

    public long[] AgeBytes { get; } = new long[AgeLabels.Length];

    public long[] AgeFiles { get; } = new long[AgeLabels.Length];

    public long[] SizeBytes { get; } = new long[SizeLabels.Length];

    public long[] SizeFiles { get; } = new long[SizeLabels.Length];

    public static int AgeBucket(TimeSpan age) => age.TotalDays switch
    {
        < 30 => 0,
        < 183 => 1,
        < 365 => 2,
        < 1096 => 3,
        _ => 4,
    };

    public static int SizeBucket(long bytes) => bytes switch
    {
        < 1L << 20 => 0,
        < 10L << 20 => 1,
        < 100L << 20 => 2,
        < 1L << 30 => 3,
        _ => 4,
    };

    public void Add(string extension, string folder, long bytes, DateTime lastWriteUtc, DateTime nowUtc, string? path = null)
    {
        Bytes += bytes;
        Files++;

        if (path is not null)
        {
            AddTop(new FileEntry(path, bytes, lastWriteUtc));
        }

        Bump(Extensions, extension, bytes);
        Bump(Folders, folder, bytes);

        int age = AgeBucket(nowUtc - lastWriteUtc);
        AgeBytes[age] += bytes;
        AgeFiles[age]++;

        int size = SizeBucket(bytes);
        SizeBytes[size] += bytes;
        SizeFiles[size]++;
    }

    private void AddTop(FileEntry entry)
    {
        if (Top.Count >= TopFileCount && entry.SizeBytes <= Top[^1].SizeBytes)
        {
            return;
        }

        int index = Top.FindIndex(t => t.SizeBytes < entry.SizeBytes);
        Top.Insert(index < 0 ? Top.Count : index, entry);
        if (Top.Count > TopFileCount)
        {
            Top.RemoveAt(Top.Count - 1);
        }
    }

    private static void Bump(Dictionary<string, (long Bytes, long Files)> map, string key, long bytes)
    {
        map.TryGetValue(key, out (long Bytes, long Files) current);
        map[key] = (current.Bytes + bytes, current.Files + 1);
    }
}

/// <summary>The same figures for a chosen set of categories, merged and ranked, ready to chart.</summary>
public sealed record StorageView(
    long Bytes,
    long Files,
    IReadOnlyList<StorageRow> Folders,
    IReadOnlyList<StorageRow> Extensions,
    IReadOnlyList<StorageRow> Ages,
    IReadOnlyList<StorageRow> Sizes,
    IReadOnlyList<FileEntry> TopFiles);

/// <summary>What a storage analysis found, by category. Filtering is a merge of the categories asked for.</summary>
public sealed class StorageReport
{
    public Dictionary<FileCategory, CategoryStats> ByCategory { get; } = [];

    public long TotalBytes => ByCategory.Values.Sum(c => c.Bytes);

    public long TotalFiles => ByCategory.Values.Sum(c => c.Files);

    /// <summary>Files that live only in the cloud. They are listed, never opened, and take no space here.</summary>
    public long CloudOnlyBytes { get; set; }

    public long CloudOnlyFiles { get; set; }

    public CategoryStats For(FileCategory category)
    {
        if (!ByCategory.TryGetValue(category, out CategoryStats? stats))
        {
            stats = new CategoryStats();
            ByCategory[category] = stats;
        }

        return stats;
    }

    /// <summary>Merges the chosen categories, or all of them when the filter is null or empty.</summary>
    public StorageView View(IReadOnlySet<FileCategory>? filter, int top = 8)
    {
        IEnumerable<KeyValuePair<FileCategory, CategoryStats>> chosen = ByCategory
            .Where(kv => filter is null || filter.Count == 0 || filter.Contains(kv.Key));

        long bytes = 0, files = 0;
        var folders = new Dictionary<string, (long Bytes, long Files)>(StringComparer.OrdinalIgnoreCase);
        var extensions = new Dictionary<string, (long Bytes, long Files)>(StringComparer.OrdinalIgnoreCase);
        var ageBytes = new long[CategoryStats.AgeLabels.Length];
        var ageFiles = new long[CategoryStats.AgeLabels.Length];
        var sizeBytes = new long[CategoryStats.SizeLabels.Length];
        var sizeFiles = new long[CategoryStats.SizeLabels.Length];

        var topFiles = new List<FileEntry>();

        foreach ((_, CategoryStats stats) in chosen)
        {
            topFiles.AddRange(stats.Top);
            bytes += stats.Bytes;
            files += stats.Files;
            Merge(folders, stats.Folders);
            Merge(extensions, stats.Extensions);
            for (int i = 0; i < ageBytes.Length; i++)
            {
                ageBytes[i] += stats.AgeBytes[i];
                ageFiles[i] += stats.AgeFiles[i];
            }

            for (int i = 0; i < sizeBytes.Length; i++)
            {
                sizeBytes[i] += stats.SizeBytes[i];
                sizeFiles[i] += stats.SizeFiles[i];
            }
        }

        return new StorageView(
            bytes,
            files,
            Rank(folders, top),
            Rank(extensions, top),
            CategoryStats.AgeLabels.Select((l, i) => new StorageRow(l, ageBytes[i], ageFiles[i])).ToList(),
            CategoryStats.SizeLabels.Select((l, i) => new StorageRow(l, sizeBytes[i], sizeFiles[i])).ToList(),
            topFiles.OrderByDescending(f => f.SizeBytes).Take(CategoryStats.TopFileCount).ToList());
    }

    private static void Merge(Dictionary<string, (long Bytes, long Files)> into, Dictionary<string, (long Bytes, long Files)> from)
    {
        foreach ((string key, (long b, long f)) in from)
        {
            into.TryGetValue(key, out (long Bytes, long Files) current);
            into[key] = (current.Bytes + b, current.Files + f);
        }
    }

    private static List<StorageRow> Rank(Dictionary<string, (long Bytes, long Files)> map, int top) =>
        map.OrderByDescending(kv => kv.Value.Bytes)
            .Take(top)
            .Select(kv => new StorageRow(kv.Key, kv.Value.Bytes, kv.Value.Files))
            .ToList();
}
