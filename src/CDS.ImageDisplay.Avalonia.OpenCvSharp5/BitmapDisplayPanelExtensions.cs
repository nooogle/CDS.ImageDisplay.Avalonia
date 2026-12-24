using CDS.ImageDisplay.Display;
using OpenCvSharp;

namespace CDS.ImageDisplay.OpenCv;

/// <summary>
/// Shows OpenCV images on a <see cref="BitmapDisplayPanel"/>.
/// </summary>
public static class BitmapDisplayPanelExtensions
{
    /// <summary>
    /// Copies a <see cref="Mat"/> and shows it, as
    /// <see cref="BitmapDisplayPanel.SetImage(IImageSource?)"/> does. Can be called from any thread.
    /// </summary>
    /// <remarks>
    /// The pixels are copied before this returns, so the <see cref="Mat"/> may be changed or
    /// disposed at once. A region of a larger <see cref="Mat"/> can be shown without cloning it.
    /// </remarks>
    /// <param name="panel">The panel to show the image on.</param>
    /// <param name="image">
    /// A <c>CV_8UC1</c>, <c>CV_8UC3</c> (BGR) or <c>CV_8UC4</c> (BGRA) image, or
    /// <see langword="null"/> (or an empty <see cref="Mat"/>) to remove the image.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="panel"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">
    /// The image has another type, or has more than two dimensions; the previous image is kept.
    /// </exception>
    public static void SetImage(this BitmapDisplayPanel panel, Mat? image)
    {
        if (panel is null) { throw new ArgumentNullException(nameof(panel)); }

        if (image is null || image.Empty())
        {
            panel.ClearImage();
            return;
        }

        panel.SetImage(new MatImageSource(image));

        // The source holds only the address of the pixels, so the Mat must not be finalised
        // until they have been copied.
        GC.KeepAlive(image);
    }
}
