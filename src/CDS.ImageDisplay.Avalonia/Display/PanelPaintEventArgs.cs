using Avalonia.Media;

namespace CDS.ImageDisplay.Display;

/// <summary>
/// Data for <see cref="BitmapDisplayPanel.PaintUnder"/> and <see cref="BitmapDisplayPanel.PaintOver"/>.
/// </summary>
public sealed class PanelPaintEventArgs : EventArgs
{
    internal PanelPaintEventArgs(DrawingContext context) => Context = context;

    /// <summary>
    /// What to draw on. Positions and sizes are in device-independent panel units, from the panel's
    /// top-left corner, and drawing is clipped to the panel. Valid only during the event: do not
    /// keep it.
    /// </summary>
    public DrawingContext Context { get; }
}
