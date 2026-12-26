namespace CDS.ImageDisplay.Display;

/// <summary>
/// Chooses which part of an image pixel a whole-numbered position means when it is mapped to the panel.
/// </summary>
public enum DisplayPixelAlign
{
    /// <summary>
    /// The top-left corner of the image pixel. This is right for every position in this library.
    /// </summary>
    TopLeft,


    /// <summary>
    /// The centre of the image pixel, half a pixel further right and down.
    /// </summary>
    Centre
}
