namespace PcCleaner.Core.Models;

/// <summary>What the Storage page offers to do with a big file. Decided by where the file lives and what it is.</summary>
public enum StorageAdvice
{
    /// <summary>An ordinary file: it can be moved to the Recycle Bin.</summary>
    CanTrash,

    /// <summary>A virtual disk (WSL, Docker). It holds a whole system, so it is never deleted, only shrunk.</summary>
    VirtualDisk,

    /// <summary>Windows Update leftovers. Windows' own Disk Cleanup removes these safely.</summary>
    WindowsUpdate,

    /// <summary>Part of Windows or an installed app. Left alone; uninstall or clean through Windows.</summary>
    SystemManaged,
}

public static class StorageFileAdvisor
{
    private static readonly string[] UpdateMarkers = [@"\$Windows.~", @"\$WinREAgent", @"\Windows\SoftwareDistribution"];

    private static readonly string[] VirtualDiskMarkers = [@"\wsl\", @"\Docker\", @"\LocalState\ext4.vhdx"];

    private static readonly string[] SystemFiles = ["pagefile.sys", "hiberfil.sys", "swapfile.sys"];

    public static StorageAdvice Advise(string path)
    {
        string p = path.Replace('/', '\\');

        if (UpdateMarkers.Any(m => p.Contains(m, StringComparison.OrdinalIgnoreCase)))
        {
            return StorageAdvice.WindowsUpdate;
        }

        string name = Path.GetFileName(p);
        string ext = Path.GetExtension(p);

        if (SystemFiles.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return StorageAdvice.SystemManaged;
        }

        bool isDisk = ext.Equals(".vhdx", StringComparison.OrdinalIgnoreCase) || ext.Equals(".vhd", StringComparison.OrdinalIgnoreCase);
        bool inSystemArea = IsSystemArea(p);

        if (isDisk && !inSystemArea
            && (name.Equals("ext4.vhdx", StringComparison.OrdinalIgnoreCase)
                || VirtualDiskMarkers.Any(m => p.Contains(m, StringComparison.OrdinalIgnoreCase))))
        {
            return StorageAdvice.VirtualDisk;
        }

        return inSystemArea ? StorageAdvice.SystemManaged : StorageAdvice.CanTrash;
    }

    /// <summary>Windows itself, installed apps, shared app data and the Recycle Bin.</summary>
    private static bool IsSystemArea(string p)
    {
        string rest = p.Length > 3 && p[1] == ':' ? p[3..] : p.TrimStart('\\');
        return rest.StartsWith(@"Windows\", StringComparison.OrdinalIgnoreCase)
            || rest.StartsWith(@"Program Files\", StringComparison.OrdinalIgnoreCase)
            || rest.StartsWith(@"Program Files (x86)\", StringComparison.OrdinalIgnoreCase)
            || rest.StartsWith(@"ProgramData\", StringComparison.OrdinalIgnoreCase)
            || rest.StartsWith(@"$Recycle.Bin\", StringComparison.OrdinalIgnoreCase)
            || rest.StartsWith(@"System Volume Information\", StringComparison.OrdinalIgnoreCase);
    }
}
