using PcCleaner.Core.Abstractions;
using PcCleaner.Core.Models;

namespace PcCleaner.Core.Trash;

/// <summary>
/// Permanently deletes individual files. It refuses anything that is not an ordinary existing file (folders, links,
/// reparse points) and anything the Storage rules mark as part of Windows or a virtual disk, so a mistake upstream
/// cannot remove a system file or follow a link out of the folder the person chose.
/// </summary>
public sealed class FilePurger : IFilePurger
{
    public Task<TrashResult> DeleteAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken = default) =>
        Task.Run(() => Delete(paths, cancellationToken), CancellationToken.None);

    private static TrashResult Delete(IReadOnlyList<string> paths, CancellationToken token)
    {
        var succeeded = new List<string>();
        var failed = new List<(string Path, string Error)>();
        long freed = 0;

        foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();

            try
            {
                // The rule check comes first, before the disk is even looked at.
                if (StorageFileAdvisor.Advise(path) != StorageAdvice.CanTrash)
                {
                    failed.Add((path, "This file belongs to Windows or a virtual disk, so it was left alone."));
                    continue;
                }

                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    failed.Add((path, "The file is already gone."));
                    continue;
                }

                if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    failed.Add((path, "This is a link, not a file, so it was left alone."));
                    continue;
                }

                long size = info.Length;
                info.Delete();
                succeeded.Add(path);
                freed += size;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed.Add((path, ex.Message));
            }
        }

        return new TrashResult(succeeded, failed, freed);
    }
}
