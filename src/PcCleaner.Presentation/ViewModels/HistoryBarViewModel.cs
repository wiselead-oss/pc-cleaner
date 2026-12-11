namespace PcCleaner.Presentation.ViewModels;

/// <summary>One column in the "Cleaned over time" chart.</summary>
/// <param name="Height">Column height in device units, scaled so the largest clean fills <see cref="MaxHeight"/>.</param>
/// <param name="Label">The short date under the column.</param>
/// <param name="SizeText">What that clean removed, formatted. Also the column's accessible description.</param>
public sealed record HistoryBarViewModel(double Height, string Label, string SizeText)
{
    public const double MaxHeight = 96;

    public string Description => $"{Label}: {SizeText} cleaned";
}
