using System.Diagnostics;
using PcCleaner.Core.Abstractions;

namespace PcCleaner.Core.Scanning;

/// <summary>Opens the platform's file manager. Failure to open is never an error worth stopping for.</summary>
public sealed class SystemShell : ISystemShell
{
    public void RevealFile(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            // "explorer /select," wants the path in one argument, quoted, with no space after the comma.
            Start("explorer.exe", $"/select,\"{path}\"");
        }
        else if (OperatingSystem.IsMacOS())
        {
            Start("open", $"-R \"{path}\"");
        }
        else
        {
            OpenFolder(Path.GetDirectoryName(path) ?? path);
        }
    }

    public void OpenFolder(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Start("explorer.exe", $"\"{path}\"");
        }
        else if (OperatingSystem.IsMacOS())
        {
            Start("open", $"\"{path}\"");
        }
        else
        {
            Start("xdg-open", $"\"{path}\"");
        }
    }

    public bool OpenDiskCleanup()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        return Start("cleanmgr.exe", string.Empty);
    }

    private static bool Start(string file, string args)
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
            return process is not null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            return false;
        }
    }
}
