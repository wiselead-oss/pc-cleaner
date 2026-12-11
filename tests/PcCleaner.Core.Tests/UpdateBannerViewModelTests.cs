using PcCleaner.Presentation.Services;
using PcCleaner.Presentation.ViewModels;

namespace PcCleaner.Core.Tests;

public sealed class UpdateBannerViewModelTests
{
    private sealed class FakeUpdates : IUpdateService
    {
        public bool IsInstalled { get; set; } = true;

        public string CurrentVersionText => "0.3.0";

        public string? PendingVersionText => "0.4.0";

        public UpdateCheckStatus Status { get; set; } = UpdateCheckStatus.UpdateAvailable;

        public int Checks { get; private set; }

        public Exception? DownloadFailure { get; set; }

        public Task<UpdateCheckStatus> CheckForUpdatesAsync()
        {
            Checks++;
            return Task.FromResult(Status);
        }

        public Task DownloadAndRestartAsync(Action<int>? onProgress = null)
        {
            onProgress?.Invoke(50);
            return DownloadFailure is null ? Task.CompletedTask : Task.FromException(DownloadFailure);
        }
    }

    [Fact]
    public async Task CheckOnce_WhenAnUpdateExists_ShowsTheBanner()
    {
        var banner = new UpdateBannerViewModel(new FakeUpdates());

        await banner.CheckOnceAsync();

        Assert.True(banner.IsVisible);
        Assert.Contains("0.4.0", banner.TitleText);
    }

    [Theory]
    [InlineData(UpdateCheckStatus.UpToDate)]
    [InlineData(UpdateCheckStatus.CheckFailed)]
    public async Task CheckOnce_WithNothingToInstall_StaysHidden(UpdateCheckStatus status)
    {
        var banner = new UpdateBannerViewModel(new FakeUpdates { Status = status });

        await banner.CheckOnceAsync();

        Assert.False(banner.IsVisible);
    }

    [Fact]
    public async Task CheckOnce_OnADevBuild_NeverChecks()
    {
        var updates = new FakeUpdates { IsInstalled = false };

        await new UpdateBannerViewModel(updates).CheckOnceAsync();

        Assert.Equal(0, updates.Checks);
    }

    [Fact]
    public async Task CheckOnce_OnlyChecksTheFirstTime()
    {
        var updates = new FakeUpdates();
        var banner = new UpdateBannerViewModel(updates);

        await banner.CheckOnceAsync();
        await banner.CheckOnceAsync();

        Assert.Equal(1, updates.Checks);
    }

    [Fact]
    public async Task Update_WhenTheDownloadFails_ExplainsAndAllowsARetry()
    {
        var updates = new FakeUpdates { DownloadFailure = new IOException("disk full") };
        var banner = new UpdateBannerViewModel(updates);
        await banner.CheckOnceAsync();

        await banner.UpdateCommand.ExecuteAsync(null);

        Assert.False(banner.IsDownloading);
        Assert.Contains("disk full", banner.DetailText);
        Assert.True(banner.UpdateCommand.CanExecute(null));
    }

    [Fact]
    public async Task Dismiss_HidesTheBanner()
    {
        var banner = new UpdateBannerViewModel(new FakeUpdates());
        await banner.CheckOnceAsync();

        banner.DismissCommand.Execute(null);

        Assert.False(banner.IsVisible);
    }
}
