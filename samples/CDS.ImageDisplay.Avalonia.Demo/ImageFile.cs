using System.Globalization;
using OpenCvSharp;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// An image file, decoded and, if need be, converted to the 8 bits that the panels can show.
/// </summary>
/// <param name="Image">The 8-bit grey or BGR image. Disposing this disposes it.</param>
/// <param name="Description">The type of the pixels in the file, and how they were converted.</param>
/// <param name="IsStretched">Whether the values of <paramref name="Image"/> differ from the file's.</param>
internal sealed record ImageFile(Mat Image, string Description, bool IsStretched) : IDisposable
{
    // Shown when every pixel has the same value, so there is no range to stretch.
    private const int MidGrey = 128;


    /// <summary>
    /// Decodes an image file. 8-bit images are not changed. Any others are stretched so that their
    /// least value becomes 0 and their greatest 255.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// OpenCV cannot read the file, or the range of its values is too extreme to stretch.
    /// </exception>
    public static ImageFile Decode(byte[] content)
    {
        using Mat image = ReadPixels(content);
        string colour = image.Channels() == 1 ? "grey" : "colour";

        if (image.Depth() == MatType.CV_8U)
        {
            return new ImageFile(image.Clone(), $"8-bit {colour}", IsStretched: false);
        }

        Mat stretched = Stretch(image, out string how);
        return new ImageFile(stretched, $"{DepthName(image)} {colour}, {how}", IsStretched: true);
    }


    /// <inheritdoc/>
    public void Dispose() => Image.Dispose();


    /// <summary>
    /// Decodes a file to one or three channels of whatever type it holds.
    /// </summary>
    private static Mat ReadPixels(byte[] content)
    {
        if (content.Length == 0)
        {
            throw new InvalidDataException("the file is empty.");
        }

        // Without AnyDepth, OpenCV cannot read floating-point files, and it divides 16-bit values by
        // 256, which leaves 12-bit images almost black.
        Mat image = Cv2.ImDecode(content, ImreadModes.AnyColor | ImreadModes.AnyDepth);

        if (image.Empty())
        {
            // Floating-point images with transparency can only be read like this.
            image.Dispose();
            image = Cv2.ImDecode(content, ImreadModes.Unchanged);
        }

        if (image.Empty())
        {
            image.Dispose();
            throw new InvalidDataException("it is not an image that OpenCV can read.");
        }

        if (image.Channels() <= 3)
        {
            return image;
        }

        // The transparency is not part of the picture, and must not affect the range.
        using (image)
        {
            Mat[] channels = Cv2.Split(image);

            try
            {
                var colour = new Mat();
                Cv2.Merge(channels[..3], colour);
                return colour;
            }
            finally
            {
                foreach (Mat channel in channels)
                {
                    channel.Dispose();
                }
            }
        }
    }


    /// <summary>
    /// Converts an image to 8 bits, with one range for all of its channels.
    /// </summary>
    private static Mat Stretch(Mat image, out string how)
    {
        // The same pixels seen as one wide channel, because MinMaxLoc and the masks need that.
        using Mat values = image.ReshapeChannels(1);
        using Mat finite = FindFinite(values);

        if (Cv2.CountNonZero(finite) == 0)
        {
            how = "no finite values";
            return new Mat(image.Size(), MatType.CV_8UC(image.Channels()), Scalar.All(0));
        }

        Cv2.MinMaxLoc(values, out double min, out double max, out _, out _, finite);
        bool isConstant = min == max;
        double scale = isConstant ? 0 : 255 / (max - min);
        (string from, string to) = FormatRange(min, max);

        // The first is a range too wide for a double, and the second one too narrow to divide by.
        if (!double.IsFinite(max - min) || !double.IsFinite(scale))
        {
            throw new InvalidDataException($"its values, from {from} to {to}, cannot be stretched to 8 bits.");
        }

        // Step by step in 64-bit floating point. OpenCV converts straight to 8 bits with less precision,
        // which loses a narrow range that is far from 0.
        using var wide = new Mat();
        values.ConvertTo(wide, MatType.CV_64F);
        Cv2.Subtract(wide, new Scalar(min), wide);
        wide.ConvertTo(wide, MatType.CV_64F, scale, isConstant ? MidGrey : 0);

        using Mat wideImage = wide.ReshapeChannels(image.Channels());
        var result = new Mat();
        wideImage.ConvertTo(result, MatType.CV_8UC(image.Channels()));

        // OpenCV does not define what these become: infinity should be white, and the rest black.
        using Mat shown = result.ReshapeChannels(1);
        using var odd = new Mat();
        Cv2.BitwiseNot(finite, odd);
        shown.SetTo(new Scalar(0), odd);
        Cv2.Compare(values, new Scalar(max), odd, CmpTypes.GT);
        shown.SetTo(new Scalar(255), odd);

        how = isConstant ? $"every value {min:G6} shown as {MidGrey}" : $"range {from} to {to} shown as 0 to 255";
        return result;
    }


    /// <summary>
    /// Writes the ends of a range with six significant digits, or as many more as they need to differ.
    /// </summary>
    private static (string From, string To) FormatRange(double min, double max)
    {
        const int MostDigits = 17; // Enough to tell any two doubles apart.
        string from;
        string to;
        int digits = 6;

        do
        {
            from = min.ToString($"G{digits}", CultureInfo.CurrentCulture);
            to = max.ToString($"G{digits}", CultureInfo.CurrentCulture);
            digits++;
        }
        while (from == to && digits <= MostDigits);

        return (from, to);
    }


    /// <summary>
    /// Finds the values that are neither infinite nor "not a number": 255 for those, otherwise 0.
    /// </summary>
    private static Mat FindFinite(Mat values)
    {
        double limit = values.Depth() == MatType.CV_64F ? double.MaxValue : float.MaxValue;

        if (values.Depth() != MatType.CV_32F && values.Depth() != MatType.CV_64F)
        {
            return new Mat(values.Size(), MatType.CV_8UC1, new Scalar(255));
        }

        var finite = new Mat();
        Cv2.InRange(values, new Scalar(-limit), new Scalar(limit), finite);
        return finite;
    }


    private static string DepthName(Mat image) => image.Depth() switch
    {
        MatType.CV_8S => "signed 8-bit",
        MatType.CV_16U => "16-bit",
        MatType.CV_16S => "signed 16-bit",
        MatType.CV_32S => "signed 32-bit",
        MatType.CV_32F => "32-bit float",
        MatType.CV_64F => "64-bit float",
        _ => image.Type().ToString(),
    };
}
