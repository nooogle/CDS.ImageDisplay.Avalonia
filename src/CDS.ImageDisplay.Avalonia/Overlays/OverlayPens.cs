using Avalonia.Media;
using Avalonia.Media.Immutable;
using Color = System.Drawing.Color;

namespace CDS.ImageDisplay.Overlays;

/// <summary>
/// How an overlay's lines are drawn.
/// </summary>
/// <param name="Color">The line colour.</param>
/// <param name="Width">The line width in device-independent units.</param>
/// <param name="Dash">The dash pattern.</param>
internal sealed record LineStyle(Color Color, float Width, DashStyle Dash)
{
    /// <summary>The width that is drawn. A width of 0 gives a thin line, as in GDI+.</summary>
    public double Thickness => Width == 0 ? 1 : Width;
}

/// <summary>
/// Creates the immutable pens and brushes that overlays are drawn with.
/// </summary>
internal static class OverlayPens
{
    // Lengths of dashes and gaps in line widths, as in GDI+. Avalonia's own patterns are different.
    private static readonly ImmutableDashStyle s_dash = new([3, 1], 0);
    private static readonly ImmutableDashStyle s_dot = new([1, 1], 0);
    private static readonly ImmutableDashStyle s_dashDot = new([3, 1, 1, 1], 0);
    private static readonly ImmutableDashStyle s_dashDotDot = new([3, 1, 1, 1, 1, 1], 0);

    /// <summary>Creates a pen with flat caps.</summary>
    public static ImmutablePen CreatePen(LineStyle lines) =>
        new(CreateBrush(lines.Color), lines.Thickness, GetDashes(lines.Dash), PenLineCap.Flat);

    /// <summary>Creates a solid brush.</summary>
    public static ImmutableSolidColorBrush CreateBrush(Color color) =>
        new(Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B));

    /// <summary>Creates a solid brush, or returns null for no fill.</summary>
    public static ImmutableSolidColorBrush? CreateFill(Color? color) => color is { } fill ? CreateBrush(fill) : null;

    private static ImmutableDashStyle? GetDashes(DashStyle style) => style switch
    {
        DashStyle.Dash => s_dash,
        DashStyle.Dot => s_dot,
        DashStyle.DashDot => s_dashDot,
        DashStyle.DashDotDot => s_dashDotDot,
        _ => null,
    };
}
