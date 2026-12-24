namespace CDS.ImageDisplay.Display;

/// <summary>
/// Describes an image held in memory, so that its pixels can be copied for display.
/// </summary>
public interface IImageSource
{
    /// <summary>
    /// Width in pixels. A width of zero means there is no image.
    /// </summary>
    int Width { get; }


    /// <summary>
    /// Height in pixels. A height of zero means there is no image.
    /// </summary>
    int Height { get; }


    /// <summary>
    /// Bytes from the start of one row to the start of the next: row N starts at
    /// <see cref="Scan0"/> + N × <see cref="Stride"/>. It need not be a multiple of 4, and is
    /// negative for a bottom-up image. Its magnitude must cover one row of pixels, otherwise
    /// setting the image throws <see cref="ArgumentException"/>. Nothing past the last pixel of
    /// the last row is read, so <see cref="Scan0"/> may point into a larger buffer, such as a
    /// region of interest within a bigger image.
    /// </summary>
    int Stride { get; }


    /// <summary>
    /// Address of the first pixel of the top displayed row. For a bottom-up image (negative
    /// <see cref="Stride"/>) that is the last row in memory, not the start of the buffer.
    /// </summary>
    IntPtr Scan0 { get; }


    /// <summary>
    /// The layout of each pixel.
    /// </summary>
    PixelFormat PixelFormat { get; }
}
