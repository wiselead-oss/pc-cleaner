namespace PcCleaner.Presentation.Services;

/// <summary>
/// What the app does on its own when it opens, over <see cref="ISettingsStore"/>. Both options act only on what
/// this computer already does for the person: looking for a scan result, or a newer version.
/// </summary>
public sealed class GeneralSettings(ISettingsStore store)
{
    private const string ScanOnLaunchKey = "scan_on_launch";
    private const string CheckUpdatesKey = "check_updates_on_launch";

    /// <summary>
    /// Run a scan of every ticked tool when the app opens. A scan deletes nothing. Off by default, because it
    /// reads the disk every time the app opens.
    /// </summary>
    public bool ScanOnLaunch
    {
        get => store.Get(ScanOnLaunchKey) == bool.TrueString;
        set => store.Set(ScanOnLaunchKey, value ? bool.TrueString : bool.FalseString);
    }

    /// <summary>Look for a newer version when the app opens. On unless the person turned it off.</summary>
    public bool CheckUpdatesOnLaunch
    {
        get => store.Get(CheckUpdatesKey) != bool.FalseString;
        set => store.Set(CheckUpdatesKey, value ? bool.TrueString : bool.FalseString);
    }
}
