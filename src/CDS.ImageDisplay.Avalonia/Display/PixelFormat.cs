namespace CDS.ImageDisplay.Display;

/// <summary>
/// The pixel layouts that an <see cref="IImageSource"/> can describe.
/// </summary>
public enum PixelFormat
{
    /// <summary>
    /// One byte per pixel: an 8-bit grey level, shown through the greyscale palette.
    /// </summary>
    Gray8,

    /// <summary>
    /// Three bytes per pixel, in the order blue, green, red.
    /// </summary>
    Bgr24,

    /// <summary>
    /// Four bytes per pixel, in the order blue, green, red, alpha. The colours are not
    /// premultiplied by the alpha.
    /// </summary>
    Bgra32,
}
