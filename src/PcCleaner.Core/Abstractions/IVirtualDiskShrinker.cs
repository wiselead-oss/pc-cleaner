namespace PcCleaner.Core.Abstractions;

public enum ShrinkStatus
{
    Shrunk,
    NothingToReclaim,
    NotSupported,
    NotAVirtualDisk,
    Declined,
    Failed,
}

/// <param name="BytesBefore">The disk file's size before.</param>
/// <param name="BytesAfter">Its size after, read from disk rather than taken from the tool's word.</param>
public sealed record ShrinkResult(ShrinkStatus Status, long BytesBefore, long BytesAfter, string Message)
{
    public long BytesFreed => Math.Max(0, BytesBefore - BytesAfter);
}

/// <summary>Shrinks a virtual disk file so the space its guest no longer uses goes back to the drive.</summary>
public interface IVirtualDiskShrinker
{
    Task<ShrinkResult> ShrinkAsync(string diskPath, CancellationToken cancellationToken = default);
}
