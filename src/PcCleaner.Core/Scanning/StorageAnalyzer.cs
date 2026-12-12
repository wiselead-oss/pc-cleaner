using System.Diagnostics;
using System.IO.Enumeration;
using PcCleaner.Core.Abstractions;
using PcCleaner.Core.Models;

namespace PcCleaner.Core.Scanning;

/// <summary>
/// Walks the given roots once and totals every file by category, folder, age and size. It reads sizes and dates
/// from the directory listing alone, so it never opens a file and cannot make a cloud placeholder download.
/// Files that are online-only are counted apart, because they take no space on this computer.
/// </summary>
public sealed class StorageAnalyzer : IStorageAnalyzer
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes OnlineOnly = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess;
    private const int ProgressIntervalMs = 150;

    /// <summary>Files smaller than this are never listed by name, so most files cost no path string at all.</summary>
    private const long NameableBytes = 50L * 1024 * 1024;

    /// <summary>Folders under these names are split one level deeper, so "Users" shows each person rather than one lump.</summary>
    private static readonly string[] SplitFurther = ["Users"];

    public Task<StorageReport> AnalyzeAsync(
        IReadOnlyList<string> rootPaths,
        CancellationToken cancellationToken = default,
        IProgress<int>? filesRead = null) =>
        Task.Run(() => Analyze(rootPaths, cancellationToken, filesRead), CancellationToken.None);

    private static StorageReport Analyze(IReadOnlyList<string> roots, CancellationToken token, IProgress<int>? progress)
    {
        var report = new StorageReport();
        DateTime now = DateTime.UtcNow;
        int visited = 0;
        Stopwatch clock = Stopwatch.StartNew();

        foreach (string root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            string trimmed = Path.TrimEndingDirectorySeparator(root);
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
                ReturnSpecialDirectories = false,
            };

            var files = new FileSystemEnumerable<Row?>(root, (ref FileSystemEntry e) => Describe(ref e, trimmed, root), options)
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory,
            };

            foreach (Row? row in files)
            {
                token.ThrowIfCancellationRequested();
                visited++;

                if (row is { } r)
                {
                    if (r.OnlineOnly)
                    {
                        report.CloudOnlyBytes += r.Bytes;
                        report.CloudOnlyFiles++;
                    }
                    else
                    {
                        report.For(FileCategories.Classify(r.Extension)).Add(r.Extension, r.Folder, r.Bytes, r.LastWriteUtc, now, r.Path);
                    }
                }

                if (progress is not null && clock.ElapsedMilliseconds >= ProgressIntervalMs)
                {
                    progress.Report(visited);
                    clock.Restart();
                }
            }
        }

        progress?.Report(visited);
        return report;
    }

    private static Row? Describe(ref FileSystemEntry entry, string trimmedRoot, string root)
    {
        try
        {
            string extension = Path.GetExtension(entry.FileName).ToString().ToLowerInvariant();
            string folder = FolderKey(entry.Directory, trimmedRoot.Length, root);
            return new Row(
                extension.Length == 0 ? "(no extension)" : extension,
                folder,
                entry.Length,
                entry.LastWriteTimeUtc.UtcDateTime,
                (entry.Attributes & OnlineOnly) != 0,
                entry.Length >= NameableBytes ? entry.ToFullPath() : null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>The folder a file counts toward: the first folder under the root, or two levels for "Users".</summary>
    private static string FolderKey(ReadOnlySpan<char> directory, int rootLength, string root)
    {
        ReadOnlySpan<char> relative = directory.Length > rootLength ? directory[rootLength..] : [];
        relative = relative.TrimStart(['\\', '/']);

        if (relative.IsEmpty)
        {
            return $"{RootPrefix(root)} (top level)";
        }

        int firstEnd = relative.IndexOfAny('\\', '/');
        ReadOnlySpan<char> first = firstEnd < 0 ? relative : relative[..firstEnd];
        string key = first.ToString();

        if (firstEnd >= 0 && SplitFurther.Contains(key, StringComparer.OrdinalIgnoreCase))
        {
            ReadOnlySpan<char> rest = relative[(firstEnd + 1)..];
            int secondEnd = rest.IndexOfAny('\\', '/');
            key = $"{key}{Path.DirectorySeparatorChar}{(secondEnd < 0 ? rest : rest[..secondEnd]).ToString()}";
        }

        return RootPrefix(root) + key;
    }

    /// <summary>The root with exactly one trailing separator: "D:\\" and "D:\data" both become a clean prefix.</summary>
    private static string RootPrefix(string root) =>
        root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

    private readonly record struct Row(string Extension, string Folder, long Bytes, DateTime LastWriteUtc, bool OnlineOnly, string? Path);
}
