using PcCleaner.Core.Models;

namespace PcCleaner.Core.Abstractions;

/// <summary>Deletes files for good, so the space comes back at once. Unlike the Recycle Bin, there is no way back.</summary>
public interface IFilePurger
{
    Task<TrashResult> DeleteAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken = default);
}
