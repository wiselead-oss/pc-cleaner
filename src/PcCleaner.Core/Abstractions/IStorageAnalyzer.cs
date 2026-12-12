using PcCleaner.Core.Models;

namespace PcCleaner.Core.Abstractions;

/// <summary>Reads a drive and totals what is on it by type, folder, age and size. Never opens a file's contents.</summary>
public interface IStorageAnalyzer
{
    Task<StorageReport> AnalyzeAsync(
        IReadOnlyList<string> rootPaths,
        CancellationToken cancellationToken = default,
        IProgress<int>? filesRead = null);
}
