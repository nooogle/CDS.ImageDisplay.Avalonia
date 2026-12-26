namespace CDS.ImageDisplay.Display;

/// <summary>
/// Bitmap display modes
/// </summary>
public enum BitmapDisplayMode
{
    /// <summary>
    /// Centre the image and make as large as possible within the bounds of the display
    /// </summary>
    FitToWindowCentred,


    /// <summary>
    /// Centre the image and set the zoom to 1
    /// </summary>
    ActualSizeCentred,


    /// <summary>
    /// Allow the image zoom and location to change, either programmatically or
    /// via the mouse. The target image centre is reset
    /// if the image size changes. Zooming or panning by hand in either of the other modes
    /// also selects this one.
    /// </summary>
    Free,
}
