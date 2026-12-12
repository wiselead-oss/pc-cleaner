using CommunityToolkit.Mvvm.ComponentModel;
using PcCleaner.Core.Models;
using PcCleaner.Core.Utilities;

namespace PcCleaner.Presentation.ViewModels;

/// <summary>One of the biggest files in the current view, with what the app is willing to do about it.</summary>
public sealed partial class StorageFileViewModel : ObservableObject
{
    public StorageFileViewModel(FileEntry entry)
    {
        Path = entry.Path;
        Name = System.IO.Path.GetFileName(entry.Path);
        FolderText = System.IO.Path.GetDirectoryName(entry.Path) ?? string.Empty;
        SizeBytes = entry.SizeBytes;
        SizeText = ByteSizeFormatter.Format(entry.SizeBytes);
        ModifiedText = entry.LastModifiedUtc.ToLocalTime().ToString("d MMM yyyy", System.Globalization.CultureInfo.CurrentCulture);
        Advice = StorageFileAdvisor.Advise(entry.Path);
    }

    public string Path { get; }

    public string Name { get; }

    public string FolderText { get; }

    public long SizeBytes { get; }

    public string SizeText { get; }

    public string ModifiedText { get; }

    public StorageAdvice Advice { get; }

    /// <summary>Only ordinary files can be ticked. Windows files and virtual disks are never removable from here.</summary>
    public bool CanSelect => Advice == StorageAdvice.CanTrash;

    public bool IsVirtualDisk => Advice == StorageAdvice.VirtualDisk;

    public bool IsWindowsUpdate => Advice == StorageAdvice.WindowsUpdate;

    public bool HasNote => Advice != StorageAdvice.CanTrash;

    public string NoteText => Advice switch
    {
        StorageAdvice.VirtualDisk => "Holds a whole system. Never delete it; shrink it to return the empty space.",
        StorageAdvice.WindowsUpdate => "Left over from Windows Update. Windows Disk Cleanup removes it safely.",
        StorageAdvice.SystemManaged => "Part of Windows or an installed app. Uninstall or clean it through Windows.",
        _ => string.Empty,
    };

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
