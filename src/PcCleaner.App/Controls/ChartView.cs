using Microsoft.Maui.Graphics;
using PcCleaner.Presentation.ViewModels;

namespace PcCleaner.App.Controls;

public enum ChartKind
{
    /// <summary>A full circle split into <see cref="ChartView.Slices"/>.</summary>
    Donut,

    /// <summary>A 270 degree gauge filled to <see cref="ChartView.Fraction"/>.</summary>
    Dial,

    /// <summary>A small full circle filled clockwise from the top to <see cref="ChartView.Fraction"/>.</summary>
    Ring,
}

/// <summary>
/// Donuts, dials and rings, drawn with MAUI Graphics so no chart package is needed. The view model supplies
/// fractions and tones; this control owns the colours so light and dark stay in one place.
/// </summary>
public sealed class ChartView : GraphicsView, IDrawable
{
    public static readonly BindableProperty KindProperty =
        BindableProperty.Create(nameof(Kind), typeof(ChartKind), typeof(ChartView), ChartKind.Donut, propertyChanged: Redraw);

    public static readonly BindableProperty SlicesProperty =
        BindableProperty.Create(nameof(Slices), typeof(IReadOnlyList<ChartSlice>), typeof(ChartView), null, propertyChanged: Redraw);

    public static readonly BindableProperty FractionProperty =
        BindableProperty.Create(nameof(Fraction), typeof(double), typeof(ChartView), 0d, propertyChanged: Redraw);

    public static readonly BindableProperty CenterTextProperty =
        BindableProperty.Create(nameof(CenterText), typeof(string), typeof(ChartView), string.Empty, propertyChanged: Redraw);

    public static readonly BindableProperty CenterCaptionProperty =
        BindableProperty.Create(nameof(CenterCaption), typeof(string), typeof(ChartView), string.Empty, propertyChanged: Redraw);

    public static readonly BindableProperty ThicknessProperty =
        BindableProperty.Create(nameof(Thickness), typeof(double), typeof(ChartView), 16d, propertyChanged: Redraw);

    public ChartView()
    {
        Drawable = this;
        RequestedThemeChanged();
        if (Application.Current is { } app)
        {
            app.RequestedThemeChanged += (_, _) => Invalidate();
        }
    }

    public ChartKind Kind { get => (ChartKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }

    public IReadOnlyList<ChartSlice>? Slices { get => (IReadOnlyList<ChartSlice>?)GetValue(SlicesProperty); set => SetValue(SlicesProperty, value); }

    public double Fraction { get => (double)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    public string CenterText { get => (string)GetValue(CenterTextProperty); set => SetValue(CenterTextProperty, value); }

    public string CenterCaption { get => (string)GetValue(CenterCaptionProperty); set => SetValue(CenterCaptionProperty, value); }

    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    private static void Redraw(BindableObject bindable, object oldValue, object newValue) => ((ChartView)bindable).Invalidate();

    private void RequestedThemeChanged() { }

    private static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;

    private static Color Signal => IsDark ? Color.FromArgb("#2699D3") : Color.FromArgb("#1C65AF");

    private static Color Occupied => IsDark ? Color.FromArgb("#5A5478") : Color.FromArgb("#A9A2B8");

    private static Color Free => IsDark ? Color.FromArgb("#34316A") : Color.FromArgb("#E4DCCE");

    private static Color InkStrong => IsDark ? Color.FromArgb("#F4F1EA") : Color.FromArgb("#1F1C4E");

    private static Color InkMuted => IsDark ? Color.FromArgb("#A9A2B8") : Color.FromArgb("#5A5478");

    /// <summary>True when each slice's tone is a file category, drawn in that category's fixed colour.</summary>
    public bool CategoryColors { get; set; }

    private Color ColorFor(ChartSlice slice)
    {
        if (CategoryColors)
        {
            return Color.FromArgb(ChartPalette.Category(slice.Tone));
        }

        // The drive donut has three fixed roles. The breakdown donut steps the accent down by rank.
        if (Kind == ChartKind.Donut && Slices is { Count: 3 } && slice.Tone <= 2 && _driveRoles)
        {
            return slice.Tone switch { 0 => Occupied, 1 => Signal, _ => Free };
        }

        return Signal.WithAlpha((float)ChartTones.AccentOpacity(slice.Tone));
    }

    /// <summary>True when the slices are the drive's in use / reclaimable / free rather than a ranked breakdown.</summary>
    public bool DriveRoles { get => _driveRoles; set { _driveRoles = value; Invalidate(); } }

    private bool _driveRoles;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float size = Math.Min(dirtyRect.Width, dirtyRect.Height);
        if (size <= 0)
        {
            return;
        }

        float t = (float)Thickness;
        float d = size - t;
        float x = dirtyRect.Center.X - d / 2;
        float y = dirtyRect.Center.Y - d / 2;

        canvas.StrokeSize = t;
        canvas.StrokeLineCap = LineCap.Butt;

        switch (Kind)
        {
            case ChartKind.Donut:
                DrawDonut(canvas, x, y, d);
                break;
            case ChartKind.Dial:
                canvas.StrokeLineCap = LineCap.Round;
                DrawArc(canvas, x, y, d, Free, 225, 315);
                if (Fraction > 0.001)
                {
                    DrawArc(canvas, x, y, d, Signal, 225, 225 - (float)Math.Clamp(Fraction, 0, 1) * 270);
                }

                break;
            default:
                canvas.StrokeSize = t;
                canvas.StrokeColor = Free;
                canvas.DrawEllipse(x, y, d, d);
                if (Fraction > 0.001)
                {
                    canvas.StrokeLineCap = LineCap.Round;
                    DrawArc(canvas, x, y, d, Signal, 90, 90 - (float)Math.Clamp(Fraction, 0, 0.999) * 360);
                }

                break;
        }

        DrawCenter(canvas, dirtyRect, size);
    }

    private void DrawDonut(ICanvas canvas, float x, float y, float d)
    {
        IReadOnlyList<ChartSlice>? slices = Slices;
        if (slices is null || slices.Sum(s => s.Fraction) <= 0)
        {
            canvas.StrokeColor = Free;
            canvas.DrawEllipse(x, y, d, d);
            return;
        }

        int drawn = slices.Count(s => s.Fraction > 0.0005);
        double gap = drawn > 1 ? 1.2 : 0;
        double cumulative = 0;

        foreach (ChartSlice slice in slices)
        {
            double start = cumulative;
            cumulative += slice.Fraction;
            if (slice.Fraction <= 0.0005)
            {
                continue;
            }

            if (slice.Fraction >= 0.999)
            {
                canvas.StrokeColor = ColorFor(slice);
                canvas.DrawEllipse(x, y, d, d);
                continue;
            }

            // A thin slice still gets a visible sweep, and the gap never turns a short arc inside out.
            double sweep = Math.Max(slice.Fraction * 360 - gap, 2.5);
            float a0 = (float)(90 - start * 360);
            float a1 = (float)(90 - start * 360 - sweep);
            DrawArc(canvas, x, y, d, ColorFor(slice), a0, a1);
        }
    }

    private static void DrawArc(ICanvas canvas, float x, float y, float d, Color color, float startAngle, float endAngle)
    {
        canvas.StrokeColor = color;
        canvas.DrawArc(x, y, d, d, Normalise(startAngle), Normalise(endAngle), true, false);
    }

    private static float Normalise(float angle) => ((angle % 360) + 360) % 360;

    private void DrawCenter(ICanvas canvas, RectF rect, float size)
    {
        if (string.IsNullOrEmpty(CenterText))
        {
            return;
        }

        bool hasCaption = !string.IsNullOrEmpty(CenterCaption);
        float main = size * Kind switch
        {
            ChartKind.Ring => 0.28f,
            ChartKind.Dial => CenterText.Length > 5 ? 0.145f : 0.2f,
            _ => CenterText.Length > 5 ? 0.15f : 0.2f,
        };
        float caption = Math.Max(10, size * 0.075f);
        float inner = size * 0.7f;
        float cx = rect.Center.X - inner / 2;

        canvas.FontColor = InkStrong;
        canvas.FontSize = main;
        float mainTop = rect.Center.Y - (hasCaption ? main * 0.95f : main / 2);
        canvas.DrawString(CenterText, cx, mainTop, inner, main * 1.1f, HorizontalAlignment.Center, VerticalAlignment.Center);

        if (hasCaption)
        {
            canvas.FontColor = InkMuted;
            canvas.FontSize = caption;
            canvas.DrawString(CenterCaption, cx, rect.Center.Y + main * 0.2f, inner, caption * 1.6f, HorizontalAlignment.Center, VerticalAlignment.Center);
        }
    }
}
