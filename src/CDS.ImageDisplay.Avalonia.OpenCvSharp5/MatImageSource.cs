using CDS.ImageDisplay.Display;
using OpenCvSharp;

namespace CDS.ImageDisplay.OpenCv;

/// <summary>
/// Describes the pixels of a <see cref="Mat"/> as an <see cref="IImageSource"/>, without copying
/// them. It is valid only while the <see cref="Mat"/> is alive and unchanged.
/// </summary>
internal sealed class MatImageSource : IImageSource
{
    /// <param name="mat">A <see cref="Mat"/> that is not empty.</param>
    /// <exception cref="NotSupportedException">
    /// The type of <paramref name="mat"/> cannot be shown, or it has more than two dimensions.
    /// </exception>
    public MatImageSource(Mat mat)
    {
        // Width and Height are -1 beyond two dimensions, which would read as "no image".
        if (mat.Dims > 2)
        {
            throw new NotSupportedException(
                $"Only two-dimensional images can be shown, not a Mat with {mat.Dims} dimensions.");
        }

        MatType type = mat.Type();

        if (type == MatType.CV_8UC1)
        {
            PixelFormat = PixelFormat.Gray8;
        }
        else if (type == MatType.CV_8UC3)
        {
            PixelFormat = PixelFormat.Bgr24;
        }
        else if (type == MatType.CV_8UC4)
        {
            PixelFormat = PixelFormat.Bgra32;
        }
        else
        {
            throw new NotSupportedException(
                $"Only CV_8UC1, CV_8UC3 and CV_8UC4 images can be shown, not {type}.");
        }

        Width = mat.Width;
        Height = mat.Height;

        // With one row no second row is ever read, and for a one-dimensional Mat Step() is the size
        // of one element, not of the row. So give the length of the row: every supported type has
        // one byte per channel.
        Stride = Height == 1 ? Width * mat.Channels() : checked((int)mat.Step());
        Scan0 = mat.Data;
    }


    public int Width { get; }


    public int Height { get; }


    public int Stride { get; }


    public IntPtr Scan0 { get; }


    public PixelFormat PixelFormat { get; }
}
