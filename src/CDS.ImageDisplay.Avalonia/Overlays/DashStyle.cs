namespace CDS.ImageDisplay.Overlays;

/// <summary>
/// The pattern of an overlay's lines. Dashes and gaps are in proportion to the line width.
/// </summary>
public enum DashStyle
{
    /// <summary>An unbroken line.</summary>
    Solid,

    /// <summary>Dashes three line widths long.</summary>
    Dash,

    /// <summary>Square dots.</summary>
    Dot,

    /// <summary>A dash, then a dot.</summary>
    DashDot,

    /// <summary>A dash, then two dots.</summary>
    DashDotDot,
}
