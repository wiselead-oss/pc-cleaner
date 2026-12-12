using System.ComponentModel;
using System.Diagnostics;
using PcCleaner.Core.Abstractions;

namespace PcCleaner.Core.Scanning;

/// <summary>
/// Shrinks a WSL or Docker virtual disk with diskpart's "compact vdisk", after stopping WSL so the file is not
/// in use. Needs administrator rights, so Windows asks the person first. The result is measured by reading the
/// file's size again, not by trusting diskpart's exit code.
/// </summary>
public sealed class VirtualDiskShrinker : IVirtualDiskShrinker
{
    private const int UserDeclinedUac = 1223;

    public async Task<ShrinkResult> ShrinkAsync(string diskPath, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new ShrinkResult(ShrinkStatus.NotSupported, 0, 0, "Shrinking virtual disks is only available on Windows.");
        }

        if (!IsVirtualDiskPath(diskPath) || !File.Exists(diskPath))
        {
            return new ShrinkResult(ShrinkStatus.NotAVirtualDisk, 0, 0, "That is not a virtual disk file that exists.");
        }

        string script;
        try
        {
            script = DiskpartScript(diskPath);
        }
        catch (ArgumentException)
        {
            return new ShrinkResult(ShrinkStatus.NotAVirtualDisk, 0, 0, "That path has characters that are not allowed.");
        }

        long before = new FileInfo(diskPath).Length;

        // Stop every WSL distro so the disk is released. The caller has already told the person this will happen.
        await RunAsync("wsl.exe", "--shutdown", elevated: false, cancellationToken);

        string scriptFile = Path.Combine(Path.GetTempPath(), $"pcc-compact-{Guid.NewGuid():N}.txt");
        try
        {
            await File.WriteAllTextAsync(scriptFile, script, cancellationToken);

            int exit;
            try
            {
                exit = await RunAsync("diskpart.exe", $"/s \"{scriptFile}\"", elevated: true, cancellationToken);
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == UserDeclinedUac)
            {
                return new ShrinkResult(ShrinkStatus.Declined, before, before, "Administrator permission was declined, so nothing changed.");
            }

            long after = new FileInfo(diskPath).Length;
            if (after < before)
            {
                return new ShrinkResult(ShrinkStatus.Shrunk, before, after, "Shrunk.");
            }

            return exit == 0
                ? new ShrinkResult(ShrinkStatus.NothingToReclaim, before, after, "The disk file is already as small as it can get.")
                : new ShrinkResult(ShrinkStatus.Failed, before, after, $"diskpart stopped with code {exit}. Nothing was deleted.");
        }
        finally
        {
            try
            {
                File.Delete(scriptFile);
            }
            catch (IOException)
            {
                // A leftover temp script is harmless.
            }
        }
    }

    /// <summary>Only .vhd and .vhdx files are ever passed to diskpart.</summary>
    public static bool IsVirtualDiskPath(string path)
    {
        string ext = Path.GetExtension(path);
        return ext.Equals(".vhdx", StringComparison.OrdinalIgnoreCase) || ext.Equals(".vhd", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The diskpart commands, attached read-only so the guest's data cannot be altered.</summary>
    public static string DiskpartScript(string diskPath)
    {
        // The path goes into a script that runs elevated. A quote or a line break could end the command early and
        // start another, so such a path is refused rather than cleaned up.
        if (diskPath.Any(c => c == '"' || char.IsControl(c)))
        {
            throw new ArgumentException("The disk path contains characters that are not allowed.", nameof(diskPath));
        }

        return $"select vdisk file=\"{diskPath}\"\r\nattach vdisk readonly\r\ncompact vdisk\r\ndetach vdisk\r\nexit\r\n";
    }

    private static async Task<int> RunAsync(string file, string args, bool elevated, CancellationToken token)
    {
        var info = new ProcessStartInfo(file, args)
        {
            UseShellExecute = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        if (elevated)
        {
            info.Verb = "runas";
        }

        using Process process = Process.Start(info) ?? throw new InvalidOperationException($"Could not start {file}.");
        await process.WaitForExitAsync(token);
        return process.ExitCode;
    }
}
