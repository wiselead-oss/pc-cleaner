using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PcCleaner.Core.Abstractions;
using PcCleaner.Core.Models;
using PcCleaner.Core.Utilities;

namespace PcCleaner.Presentation.ViewModels;

public sealed partial class StorageViewModel
{
    /// <summary>The biggest files in the current filter, largest first.</summary>
    public ObservableCollection<StorageFileViewModel> Files { get; } = [];

    [ObservableProperty]
    public partial bool IsActing { get; set; }

    [ObservableProperty]
    public partial bool HasFiles { get; set; }

    [ObservableProperty]
    public partial bool HasSelection { get; set; }

    [ObservableProperty]
    public partial string SelectionText { get; set; } = "Nothing ticked";

    [ObservableProperty]
    public partial string ActionStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasActionStatus { get; set; }

    /// <summary>True when the list holds Windows Update leftovers, so the Disk Cleanup button is worth showing.</summary>
    [ObservableProperty]
    public partial bool HasWindowsUpdateFiles { get; set; }

    private void ShowFiles(IReadOnlyList<FileEntry> entries)
    {
        foreach (StorageFileViewModel old in Files)
        {
            old.PropertyChanged -= OnFileChanged;
        }

        Files.Clear();
        foreach (FileEntry entry in entries)
        {
            var file = new StorageFileViewModel(entry);
            file.PropertyChanged += OnFileChanged;
            Files.Add(file);
        }

        HasFiles = Files.Count > 0;
        HasWindowsUpdateFiles = Files.Any(f => f.IsWindowsUpdate);
        UpdateSelection();
    }

    private void OnFileChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StorageFileViewModel.IsSelected))
        {
            UpdateSelection();
        }
    }

    private void UpdateSelection()
    {
        List<StorageFileViewModel> picked = Files.Where(f => f.IsSelected && f.CanSelect).ToList();
        HasSelection = picked.Count > 0;
        SelectionText = picked.Count == 0
            ? "Nothing ticked"
            : $"{picked.Count:N0} {(picked.Count == 1 ? "file" : "files")}, {ByteSizeFormatter.Format(picked.Sum(f => f.SizeBytes))} ticked";
        TrashSelectedCommand.NotifyCanExecuteChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    private bool CanAct() => HasSelection && IsIdle;

    private List<StorageFileViewModel> Picked() => Files.Where(f => f.IsSelected && f.CanSelect).ToList();

    private static IReadOnlyList<string> Manifest(IReadOnlyList<StorageFileViewModel> files) =>
        files.OrderByDescending(f => f.SizeBytes).Take(6).Select(f => $"{f.Name}   {f.SizeText}").Concat(
            files.Count > 6 ? [$"+ {files.Count - 6:N0} more"] : []).ToList();

    [RelayCommand]
    private void RevealFile(StorageFileViewModel? file)
    {
        if (file is not null)
        {
            _shell.RevealFile(file.Path);
        }
    }

    [RelayCommand]
    private void OpenFolder(string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            _shell.OpenFolder(path);
        }
    }

    [RelayCommand]
    private void OpenDiskCleanup()
    {
        SetAction(_shell.OpenDiskCleanup()
            ? "Disk Cleanup is open. Choose Windows Update Cleanup in the list, then Clean up system files."
            : "Disk Cleanup could not be opened here.");
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task TrashSelectedAsync()
    {
        List<StorageFileViewModel> picked = Picked();
        if (picked.Count == 0)
        {
            return;
        }

        long bytes = picked.Sum(f => f.SizeBytes);
        bool yes = await _dialogs.ConfirmAsync(
            $"Move {picked.Count:N0} {(picked.Count == 1 ? "file" : "files")} to the Recycle Bin?",
            $"{ByteSizeFormatter.Format(bytes)} will move to the Recycle Bin. You can restore them from there, but the space only comes back when the Recycle Bin is emptied. "
            + "A file bigger than the Recycle Bin's limit is deleted for good by Windows, so for very large files use Delete permanently.",
            "Move to Recycle Bin",
            "Cancel",
            false,
            Manifest(picked));
        if (!yes)
        {
            return;
        }

        IsActing = true;
        SetAction("Moving to the Recycle Bin...");
        try
        {
            TrashResult result = await _trasher.MoveToTrashAsync(picked.Select(f => f.Path).ToList());
            RemoveRows(result.SucceededPaths);
            SetAction(result.AllSucceeded
                ? $"Moved {result.SucceededPaths.Count:N0} to the Recycle Bin. Empty it to get the space back. Analyze again to refresh the charts."
                : $"Moved {result.SucceededPaths.Count:N0}; {result.FailedPaths.Count:N0} could not be moved. {result.FailedPaths[0].Error}");
        }
        finally
        {
            IsActing = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task DeleteSelectedAsync()
    {
        List<StorageFileViewModel> picked = Picked();
        if (picked.Count == 0)
        {
            return;
        }

        long bytes = picked.Sum(f => f.SizeBytes);
        bool yes = await _dialogs.ConfirmAsync(
            $"Delete {picked.Count:N0} {(picked.Count == 1 ? "file" : "files")} permanently?",
            $"{ByteSizeFormatter.Format(bytes)} will be deleted for good and the space comes back now. These do not go to the Recycle Bin, so this cannot be undone.",
            "Delete permanently",
            "Cancel",
            true,
            Manifest(picked));
        if (!yes)
        {
            return;
        }

        IsActing = true;
        SetAction("Deleting...");
        try
        {
            TrashResult result = await _purger.DeleteAsync(picked.Select(f => f.Path).ToList());
            RemoveRows(result.SucceededPaths);
            SetAction(result.AllSucceeded
                ? $"Deleted {result.SucceededPaths.Count:N0}, freed {ByteSizeFormatter.Format(result.BytesFreed)}. Analyze again to refresh the charts."
                : $"Freed {ByteSizeFormatter.Format(result.BytesFreed)}; {result.FailedPaths.Count:N0} could not be deleted. {result.FailedPaths[0].Error}");
        }
        finally
        {
            IsActing = false;
        }
    }

    [RelayCommand]
    private async Task ShrinkDiskAsync(StorageFileViewModel? file)
    {
        if (file is null || !file.IsVirtualDisk || !IsIdle)
        {
            return;
        }

        bool yes = await _dialogs.ConfirmAsync(
            "Shrink this virtual disk?",
            "This stops WSL and every Linux terminal using it, then compacts the disk file so space its system no longer uses goes back to the drive. "
            + "Nothing inside is deleted. Windows will ask for administrator permission. Save your work in Linux first.",
            "Stop WSL and shrink",
            "Cancel",
            false,
            [file.Path, $"{file.SizeText} now"]);
        if (!yes)
        {
            return;
        }

        IsActing = true;
        SetAction("Stopping WSL and shrinking the disk. This can take several minutes...");
        try
        {
            ShrinkResult result = await _shrinker.ShrinkAsync(file.Path);
            SetAction(result.Status == ShrinkStatus.Shrunk
                ? $"Shrunk from {ByteSizeFormatter.Format(result.BytesBefore)} to {ByteSizeFormatter.Format(result.BytesAfter)}, freeing {ByteSizeFormatter.Format(result.BytesFreed)}. Analyze again to refresh the charts."
                : result.Message);
        }
        finally
        {
            IsActing = false;
        }
    }

    private void RemoveRows(IReadOnlyList<string> paths)
    {
        var gone = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        foreach (StorageFileViewModel file in Files.Where(f => gone.Contains(f.Path)).ToList())
        {
            file.PropertyChanged -= OnFileChanged;
            Files.Remove(file);
        }

        HasFiles = Files.Count > 0;
        UpdateSelection();
    }

    private void SetAction(string text)
    {
        ActionStatusText = text;
        HasActionStatus = text.Length > 0;
    }

    partial void OnIsActingChanged(bool value) => NotifyBusy();
}
