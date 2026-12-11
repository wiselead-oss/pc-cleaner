namespace PcCleaner.Presentation.ViewModels;

/// <summary>
/// One bar in the dashboard's "Where the space is" chart: a tool, what is ticked in it, and how long its bar is
/// relative to the largest tool.
/// </summary>
/// <param name="Title">The tool's name.</param>
/// <param name="SizeText">What is ticked in the tool, formatted.</param>
/// <param name="Share">The bar length from 0 to 1, relative to the largest tool in the chart.</param>
/// <param name="RestShare">What is left of the track, so the bar and the rest can be star-width columns.</param>
public sealed record BreakdownRowViewModel(string Title, string SizeText, double Share)
{
    public double RestShare => 1 - Share;
}
