namespace CDS.ImageDisplay.Display;

/// <summary>
/// The value of one image pixel, as it was supplied: a greyscale palette does not change it.
/// </summary>
/// <param name="Format">The pixel format of the image.</param>
/// <param name="Blue">The blue channel, or the grey level of a <see cref="PixelFormat.Gray8"/> pixel.</param>
/// <param name="Green">The green channel, or the grey level of a <see cref="PixelFormat.Gray8"/> pixel.</param>
/// <param name="Red">The red channel, or the grey level of a <see cref="PixelFormat.Gray8"/> pixel.</param>
/// <param name="Alpha">The alpha channel; 255 unless the image is <see cref="PixelFormat.Bgra32"/>.</param>
public readonly record struct PixelValue(PixelFormat Format, byte Blue, byte Green, byte Red, byte Alpha);
