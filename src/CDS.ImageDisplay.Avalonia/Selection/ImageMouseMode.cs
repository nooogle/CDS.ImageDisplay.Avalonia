using CDS.ImageDisplay.Display;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// What the left mouse button does on a <see cref="BitmapDisplayPanel"/>. Set it with
/// <see cref="BitmapDisplayPanel.MouseMode"/>.
/// </summary>
/// <remarks>
/// In every mode, holding the spacebar when the button goes down makes the drag pan the view, and the
/// mouse wheel and trackpad gestures zoom.
/// </remarks>
public enum ImageMouseMode
{
    /// <summary>
    /// No selection tool: dragging pans the view. This is the default.
    /// </summary>
    None,


    /// <summary>
    /// Draws, moves and resizes one rectangular region of interest.
    /// </summary>
    Region,


    /// <summary>
    /// Draws and moves one line, or moves one of its ends.
    /// </summary>
    Line,


    /// <summary>
    /// Adds and moves numbered points. The right button removes them.
    /// </summary>
    Points,


    /// <summary>
    /// The app decides. The panel does not pan, and the app handles
    /// <see cref="BitmapDisplayPanel.ImagePointerPressed"/>,
    /// <see cref="BitmapDisplayPanel.ImagePointerMoved"/> and
    /// <see cref="BitmapDisplayPanel.ImagePointerReleased"/>.
    /// </summary>
    Custom,
}
