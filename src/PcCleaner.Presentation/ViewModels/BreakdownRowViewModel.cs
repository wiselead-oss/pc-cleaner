namespace PcCleaner.Presentation.ViewModels;

/// <summary>
/// One bar in the dashboard's "Where the space is" chart: a tool, what is ticked in it, and how long its bar is
/// relative to the largest tool.
/// </summary>
/// <param name="Title">The tool's name.</param>
/// <param name="SizeText">What is ticked in the tool, formatted.</param>
/// <param name="Share">The bar length from 0 to 1, relative to the largest tool in the chart.</param>
/// <param name="RestShare">What is left of the track, so the bar and the rest can be star-width columns.</param>
/// <param name="Tone">The tool's rank, matching its arc in the breakdown donut.</param>
public sealed record BreakdownRowViewModel(string Title, string SizeText, double Share, int Tone = 0, string PercentText = "")
{
    public double RestShare => 1 - Share;

    /// <summary>The legend swatch's opacity: the same step of the accent as the arc, so the two match.</summary>
    public double SwatchOpacity => ChartTones.AccentOpacity(Tone);
}

/// <summary>The accent's steps, darkest first. One hue, so length and tone carry the data and no second colour is needed.</summary>
public static class ChartTones
{
    private static readonly double[] Steps = [1.0, 0.78, 0.6, 0.45, 0.33, 0.24];

    public static double AccentOpacity(int tone) => Steps[Math.Clamp(tone, 0, Steps.Length - 1)];
}
