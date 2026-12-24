namespace CDS.ImageDisplay.Display;

/// <summary>
/// The limits of the zoom level. Zoom is in physical screen pixels: at a zoom of 1, one image
/// pixel covers one screen pixel.
/// </summary>
public static class ZoomLimits
{
    /// <summary>
    /// Minimum zoom level
    /// </summary>
    public const float MinZoom = 0.01f;


    /// <summary>
    /// Maximum zoom level
    /// </summary>
    public const float MaxZoom = 200.0f;


    /// <summary>
    /// When the target zoom is within this value of 1.0f it will snap
    /// to 1.0f
    /// </summary>
    public const float SnapToZoom1Tolerance = 0.01f;
}
