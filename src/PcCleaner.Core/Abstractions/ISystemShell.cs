namespace PcCleaner.Core.Abstractions;

/// <summary>Things the Storage page asks the operating system to show or open. Nothing here changes a file.</summary>
public interface ISystemShell
{
    /// <summary>Opens the file manager with the file selected.</summary>
    void RevealFile(string path);

    /// <summary>Opens a folder in the file manager.</summary>
    void OpenFolder(string path);

    /// <summary>Opens Windows Disk Cleanup, which removes Windows Update leftovers safely. False where there is none.</summary>
    bool OpenDiskCleanup();
}
