namespace PcCleaner.Presentation.ViewModels;

/// <summary>
/// One arc of a donut. The view model says how big it is and which shade it takes; the chart control owns the
/// actual colours, so the theme stays in one place.
/// </summary>
/// <param name="Fraction">Share of the full circle, 0 to 1.</param>
/// <param name="Tone">
/// For the drive donut: 0 in use, 1 reclaimable, 2 free. For the breakdown donut: the rank of the tool, 0 for
/// the largest, each one a lighter step of the accent.
/// </param>
public sealed record ChartSlice(double Fraction, int Tone);
