namespace PcCleaner.Presentation.ViewModels;

/// <summary>One bar in a Storage breakdown: a folder, a file type, an age band or a size band.</summary>
/// <param name="Share">Bar length 0 to 1, relative to the largest row in the same chart.</param>
public sealed record StorageRowViewModel(string Label, string SizeText, string DetailText, double Share, string PercentText, string? OpenPath = null)
{
    /// <summary>True for a folder row, which can be opened in the file manager.</summary>
    public bool CanOpen => OpenPath is not null;

    public double RestShare => 1 - Share;
}

/// <summary>A category in the Storage page: its donut arc, its legend line and its filter chip in one.</summary>
public sealed partial class CategoryRowViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public CategoryRowViewModel(
        PcCleaner.Core.Models.FileCategory category, string title, string hint, string sizeText, string filesText, string percentText, string colorHex)
    {
        Category = category;
        Title = title;
        Hint = hint;
        SizeText = sizeText;
        FilesText = filesText;
        PercentText = percentText;
        ColorHex = colorHex;
    }

    public PcCleaner.Core.Models.FileCategory Category { get; }

    public string Title { get; }

    public string Hint { get; }

    public string SizeText { get; }

    public string FilesText { get; }

    public string PercentText { get; }

    /// <summary>The category's fixed colour, shared by its donut arc and its swatch.</summary>
    public string ColorHex { get; }

    /// <summary>True while this category is part of the filter.</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>Fixed colours per file category, so a category keeps its colour in every chart and when filtered.</summary>
public static class ChartPalette
{
    private static readonly string[] Colors =
    [
        "#E0715C", // videos
        "#E8A94E", // pictures
        "#9B7BD6", // music
        "#2699D3", // documents
        "#5DBB8A", // archives
        "#D96BA0", // disk images
        "#7C86A8", // apps and system
        "#45B7B0", // code and data
        "#A9A2B8", // other
    ];

    public static string Category(int index) => Colors[Math.Clamp(index, 0, Colors.Length - 1)];
}
