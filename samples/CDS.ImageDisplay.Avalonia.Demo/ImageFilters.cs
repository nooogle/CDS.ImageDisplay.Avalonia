using OpenCvSharp;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// What the right panel shows. Every filter gives an 8-bit grey image, so palettes apply to it.
/// </summary>
public enum ImageFilter
{
    /// <summary>How far each pixel is from the nearest edge.</summary>
    DistanceFromEdges,

    /// <summary>How sharply the brightness changes at each pixel.</summary>
    EdgeStrength,

    /// <summary>The image in grey.</summary>
    Grey,

    /// <summary>255 on an edge, otherwise 0.</summary>
    CannyEdges,
}


/// <summary>
/// Applies the filters, with OpenCV.
/// </summary>
internal static class ImageFilters
{
    // The strength that Sobel gives for a straight edge from black to white.
    private const double FullEdgeStrength = 4 * 255;


    /// <summary>
    /// Applies a filter to an 8-bit grey or BGR image.
    /// </summary>
    /// <param name="image">The image to filter.</param>
    /// <param name="filter">The filter.</param>
    /// <param name="result">Replaced by an 8-bit grey image of the same size.</param>
    /// <param name="steadyScale">
    /// <see langword="false"/> to brighten the result until its greatest value is 255.
    /// <see langword="true"/> to scale it by an amount that depends only on the size of the image, so
    /// that the brightness of live frames does not jump about.
    /// </param>
    public static void Apply(Mat image, ImageFilter filter, Mat result, bool steadyScale)
    {
        using var grey = new Mat();

        if (image.Channels() == 1)
        {
            image.CopyTo(grey);
        }
        else
        {
            Cv2.CvtColor(image, grey, ColorConversionCodes.BGR2GRAY);
        }

        switch (filter)
        {
            case ImageFilter.DistanceFromEdges:
                FindDistances(grey, result, steadyScale);
                break;

            case ImageFilter.EdgeStrength:
                FindEdgeStrength(grey, result, steadyScale);
                break;

            case ImageFilter.Grey:
                grey.CopyTo(result);
                break;

            case ImageFilter.CannyEdges:
                FindEdges(grey, result);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(filter), filter, null);
        }
    }


    private static void FindEdges(Mat grey, Mat edges) => Cv2.Canny(grey, edges, 50, 150);


    private static void FindDistances(Mat grey, Mat result, bool steadyScale)
    {
        using var edges = new Mat();
        FindEdges(grey, edges);

        if (Cv2.CountNonZero(edges) == 0)
        {
            // There is nothing to measure from, and OpenCV would give a meaningless large distance.
            edges.CopyTo(result);
            return;
        }

        // DistanceTransform measures to the nearest zero.
        Cv2.BitwiseNot(edges, edges);
        using var distances = new Mat();
        Cv2.DistanceTransform(edges, distances, DistanceTypes.L2, DistanceTransformMasks.Precise);

        // Half the diagonal is the greatest distance from a single point in the middle.
        double halfDiagonal = Math.Sqrt(((double)grey.Width * grey.Width) + ((double)grey.Height * grey.Height)) / 2;
        ScaleTo8Bit(distances, result, steadyScale ? halfDiagonal : null);
    }


    private static void FindEdgeStrength(Mat grey, Mat result, bool steadyScale)
    {
        using var across = new Mat();
        using var down = new Mat();
        using var strength = new Mat();
        Cv2.Sobel(grey, across, MatType.CV_32F, 1, 0);
        Cv2.Sobel(grey, down, MatType.CV_32F, 0, 1);
        Cv2.Magnitude(across, down, strength);

        ScaleTo8Bit(strength, result, steadyScale ? FullEdgeStrength : null);
    }


    /// <summary>
    /// Scales values from 0 upwards so that <paramref name="white"/>, or the greatest value if that is
    /// null, becomes 255. Anything above stays at 255.
    /// </summary>
    private static void ScaleTo8Bit(Mat values, Mat result, double? white)
    {
        if (white is null)
        {
            Cv2.MinMaxLoc(values, out _, out double max);
            white = max;
        }

        values.ConvertTo(result, MatType.CV_8UC1, white > 0 ? 255 / white.Value : 0);
    }
}
