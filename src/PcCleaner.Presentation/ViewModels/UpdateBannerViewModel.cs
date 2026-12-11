using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PcCleaner.Presentation.Services;

namespace PcCleaner.Presentation.ViewModels;

/// <summary>
/// The dashboard's "a new version is ready" banner. Checks once, quietly, when the app opens, and shows itself
/// only when there is something to install. A failed check says nothing: the About page is where a person goes
/// to ask for a check and hear why it failed.
/// </summary>
public sealed partial class UpdateBannerViewModel : ObservableObject
{
    private readonly IUpdateService _updates;
    private bool _checked;

    public UpdateBannerViewModel(IUpdateService updates) => _updates = updates;

    [ObservableProperty]
    public partial bool IsVisible { get; set; }

    [ObservableProperty]
    public partial string TitleText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailText { get; set; } = string.Empty;

    /// <summary>True from pressing "Update and restart" until the app restarts or the download fails.</summary>
    [ObservableProperty]
    public partial bool IsDownloading { get; set; }

    [ObservableProperty]
    public partial double ProgressFraction { get; set; }

    [ObservableProperty]
    public partial double ProgressRemaining { get; set; } = 1;

    public bool IsIdle => !IsDownloading;

    /// <summary>Looks for an update the first time it is called. Later calls do nothing.</summary>
    public async Task CheckOnceAsync()
    {
        if (_checked || !_updates.IsInstalled)
        {
            return;
        }

        _checked = true;

        UpdateCheckStatus status = await _updates.CheckForUpdatesAsync();
        if (status != UpdateCheckStatus.UpdateAvailable)
        {
            return;
        }

        TitleText = $"PC Cleaner {_updates.PendingVersionText} is ready";
        DetailText = $"You have {_updates.CurrentVersionText}. PC Cleaner restarts to finish the update.";
        IsVisible = true;
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task UpdateAsync()
    {
        IsDownloading = true;
        SetProgress(0);
        DetailText = "Downloading the update...";

        try
        {
            await _updates.DownloadAndRestartAsync(SetProgress);
        }
        catch (Exception ex)
        {
            IsDownloading = false;
            SetProgress(0);
            DetailText = $"The update did not finish: {ex.Message} Try again, or download it from the releases page.";
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Dismiss() => IsVisible = false;

    private void SetProgress(int percent)
    {
        double fraction = Math.Clamp(percent / 100.0, 0, 1);
        ProgressFraction = fraction;
        ProgressRemaining = 1 - fraction;

        if (IsDownloading && percent > 0)
        {
            DetailText = $"Downloading the update... {Math.Clamp(percent, 0, 100)}%";
        }
    }

    partial void OnIsDownloadingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsIdle));
        UpdateCommand.NotifyCanExecuteChanged();
        DismissCommand.NotifyCanExecuteChanged();
    }
}
