using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PcCleaner.Core.Abstractions;
using PcCleaner.Core.Models;
using PcCleaner.Core.Scanning;
using PcCleaner.Core.Utilities;
using PcCleaner.Presentation.Services;

namespace PcCleaner.Presentation.ViewModels;

/// <summary>
/// "What is using my space?": reads the drive once, then slices the result by file type, folder, age and size.
/// Picking one or more file types filters every other chart to them. The biggest files in the
/// filtered view can be shown in Explorer, moved to the Recycle Bin, deleted for good, or (for a WSL disk) shrunk.
/// </summary>
public sealed partial class StorageViewModel : ObservableObject
{
    private readonly IStorageAnalyzer _analyzer;
    private readonly IDriveSpaceReader _drive;
    private readonly ScanVolumeSettings _volumes;
    private readonly IFileTrasher _trasher;
    private readonly IFilePurger _purger;
    private readonly IDialogService _dialogs;
    private readonly ISystemShell _shell;
    private readonly IVirtualDiskShrinker _shrinker;
    private CancellationTokenSource? _cts;
    private StorageReport? _report;
    private bool _rebuilding;

    public StorageViewModel(
        IStorageAnalyzer analyzer,
        IDriveSpaceReader drive,
        ScanVolumeSettings volumes,
        IFileTrasher trasher,
        IFilePurger purger,
        IDialogService dialogs,
        ISystemShell shell,
        IVirtualDiskShrinker shrinker)
    {
        _analyzer = analyzer;
        _drive = drive;
        _volumes = volumes;
        _trasher = trasher;
        _purger = purger;
        _dialogs = dialogs;
        _shell = shell;
        _shrinker = shrinker;
    }

    public ObservableCollection<CategoryRowViewModel> Categories { get; } = [];

    public ObservableCollection<StorageRowViewModel> Folders { get; } = [];

    public ObservableCollection<StorageRowViewModel> Extensions { get; } = [];

    public ObservableCollection<StorageRowViewModel> Ages { get; } = [];

    public ObservableCollection<StorageRowViewModel> Sizes { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ChartSlice> CategorySlices { get; set; } = [];

    [ObservableProperty]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    public partial bool HasReport { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; } = "Read the drive once to see what is using the space.";

    [ObservableProperty]
    public partial string TotalText { get; set; } = "0 B";

    [ObservableProperty]
    public partial string CoverageText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CloudNoteText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasCloudNote { get; set; }

    [ObservableProperty]
    public partial string FilterTitleText { get; set; } = "Everything";

    [ObservableProperty]
    public partial string FilterTotalText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasFilter { get; set; }

    public bool IsIdle => !IsScanning && !IsActing;

    /// <summary>True before the first read and while nothing is running: the page says what Analyze will do.</summary>
    public bool ShowEmpty => !HasReport && !IsScanning;

    private IReadOnlySet<FileCategory> Filter =>
        Categories.Where(c => c.IsSelected).Select(c => c.Category).ToHashSet();

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task AnalyzeAsync()
    {
        string systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? Path.GetPathRoot(Environment.CurrentDirectory) ?? "/";
        List<string> roots = [systemRoot];
        foreach (string selected in _volumes.GetSelectedRoots(_volumes.ReadVolumes()))
        {
            if (!roots.Contains(selected, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(selected);
            }
        }

        IsScanning = true;
        _cts = new CancellationTokenSource();
        StatusText = "Reading the drive...";

        // A running file count, never a percentage: the walk can't know how many files there are.
        var progress = new Progress<int>(count => StatusText = $"Reading the drive... {count:N0} files so far.");

        try
        {
            _report = await _analyzer.AnalyzeAsync(roots, _cts.Token, progress);
            Show(_report, roots.Count);
            StatusText = $"{_report.TotalFiles:N0} files on {string.Join(", ", roots)}, read just now.";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Stopped. Nothing was changed.";
        }
        catch (Exception ex)
        {
            StatusText = $"The drive could not be read: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }

    [RelayCommand]
    private void Stop() => _cts?.Cancel();

    [RelayCommand]
    private void ToggleCategory(CategoryRowViewModel? category)
    {
        if (category is null || _report is null)
        {
            return;
        }

        category.IsSelected = !category.IsSelected;
        RebuildFiltered();
    }

    [RelayCommand]
    private void ClearFilter()
    {
        foreach (CategoryRowViewModel category in Categories)
        {
            category.IsSelected = false;
        }

        RebuildFiltered();
    }

    private void Show(StorageReport report, int rootCount)
    {
        long total = Math.Max(report.TotalBytes, 1);
        var rows = report.ByCategory
            .Where(kv => kv.Value.Bytes > 0)
            .OrderByDescending(kv => kv.Value.Bytes)
            .ToList();

        Categories.Clear();
        var slices = new List<ChartSlice>();
        foreach ((FileCategory category, CategoryStats stats) in rows)
        {
            double share = (double)stats.Bytes / total;
            Categories.Add(new CategoryRowViewModel(
                category,
                FileCategories.Title(category),
                FileCategories.Hint(category),
                ByteSizeFormatter.Format(stats.Bytes),
                $"{stats.Files:N0} files",
                FormatPercent(share),
                ChartPalette.Category((int)category)));
            slices.Add(new ChartSlice(share, (int)category));
        }

        CategorySlices = slices;
        TotalText = ByteSizeFormatter.Format(report.TotalBytes);

        DriveSpace? drive = _drive.Read();
        CoverageText = drive is null || rootCount > 1
            ? "Protected files such as the page file, hibernation and restore points are not counted, nor is anything this account cannot open."
            : $"Counted {ByteSizeFormatter.Format(report.TotalBytes)} of the {ByteSizeFormatter.Format(drive.UsedBytes)} in use on {drive.Name}. "
              + "The rest is protected: the page file, hibernation, restore points and files this account cannot open.";

        CloudNoteText = report.CloudOnlyFiles > 0
            ? $"{report.CloudOnlyFiles:N0} files ({ByteSizeFormatter.Format(report.CloudOnlyBytes)}) are online-only. They take no space here and are not counted."
            : string.Empty;

        HasCloudNote = CloudNoteText.Length > 0;
        HasReport = true;
        RebuildFiltered();
    }

    private void RebuildFiltered()
    {
        if (_report is null || _rebuilding)
        {
            return;
        }

        _rebuilding = true;
        try
        {
            IReadOnlySet<FileCategory> filter = Filter;
            StorageView view = _report.View(filter, top: 8);
            HasFilter = filter.Count > 0;

            FilterTitleText = filter.Count == 0
                ? "Everything"
                : string.Join(", ", Categories.Where(c => c.IsSelected).Select(c => c.Title));
            FilterTotalText = $"{ByteSizeFormatter.Format(view.Bytes)} in {view.Files:N0} files";

            Fill(Folders, view.Folders, view.Bytes, openable: true);
            ShowFiles(view.TopFiles);
            Fill(Extensions, view.Extensions, view.Bytes);
            Fill(Ages, view.Ages, view.Bytes);
            Fill(Sizes, view.Sizes, view.Bytes);
        }
        finally
        {
            _rebuilding = false;
        }
    }

    private static void Fill(ObservableCollection<StorageRowViewModel> target, IReadOnlyList<StorageRow> rows, long total, bool openable = false)
    {
        long largest = rows.Count > 0 ? Math.Max(rows.Max(r => r.Bytes), 1) : 1;
        long whole = Math.Max(total, 1);

        target.Clear();
        foreach (StorageRow row in rows)
        {
            target.Add(new StorageRowViewModel(
                row.Label,
                ByteSizeFormatter.Format(row.Bytes),
                $"{row.Files:N0} files",
                (double)row.Bytes / largest,
                FormatPercent((double)row.Bytes / whole),
                openable ? row.Label : null));
        }
    }

    partial void OnHasReportChanged(bool value) => OnPropertyChanged(nameof(ShowEmpty));

    private static string FormatPercent(double share) =>
        share <= 0 ? "0%" : share < 0.01 ? "<1%" : $"{Math.Round(share * 100):0}%";

    partial void OnIsScanningChanged(bool value)
    {
        NotifyBusy();
    }

    private void NotifyBusy()
    {
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(ShowEmpty));
        AnalyzeCommand.NotifyCanExecuteChanged();
        TrashSelectedCommand.NotifyCanExecuteChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }
}
