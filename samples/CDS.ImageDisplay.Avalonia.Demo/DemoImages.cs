using OpenCvSharp;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// Makes the images that the demo shows.
/// </summary>
internal static class DemoImages
{
    /// <summary>The side of the checkerboard area of <see cref="CreateTestImage"/>, in pixels.</summary>
    public const int CheckerboardSize = 400;

    private static readonly Scalar s_white = new(255, 255, 255);
    private static readonly Scalar s_black = new(0, 0, 0);


    /// <summary>
    /// Makes a 12-megapixel image with a colour gradient, text, and a one-pixel checkerboard in the
    /// middle, which is what the panel shows first at actual size.
    /// </summary>
    public static Mat CreateTestImage()
    {
        Mat image = CreateGradient(4000, 3000);

        Cv2.PutText(image, "CDS.ImageDisplay", new Point(300, 500), HersheyFonts.HersheySimplex, 12, s_white, 30, LineTypes.AntiAlias);
        Cv2.PutText(image, "4000 x 3000 test image", new Point(300, 800), HersheyFonts.HersheySimplex, 6, s_white, 14, LineTypes.AntiAlias);

        for (int i = 0; i < 6; i++)
        {
            Cv2.Circle(image, new Point(700, 1900), 80 + (i * 80), s_white, 10, LineTypes.AntiAlias);
            Cv2.Rectangle(image, new Rect(2900 + (i * 70), 1500 + (i * 70), 800 - (i * 140), 800 - (i * 140)), s_black, 10);
        }

        var board = new Rect((image.Width - CheckerboardSize) / 2, (image.Height - CheckerboardSize) / 2, CheckerboardSize, CheckerboardSize);
        DrawCheckerboard(image, board);
        Cv2.Rectangle(image, new Rect(board.X - 12, board.Y - 12, board.Width + 24, board.Height + 24), s_white, 6);
        Cv2.PutText(image, "One-pixel checkerboard", new Point(board.X - 10, board.Y - 35), HersheyFonts.HersheySimplex, 1.1, s_white, 2, LineTypes.AntiAlias);

        return image;
    }


    /// <summary>Makes the part of a live frame that does not move.</summary>
    public static Mat CreateLiveBackground() => CreateGradient(1280, 960);


    /// <summary>
    /// Draws one live frame: shapes that move, and a frame number.
    /// </summary>
    /// <param name="frame">Replaced by the new frame. Its memory is reused.</param>
    /// <param name="background">The image from <see cref="CreateLiveBackground"/>.</param>
    /// <param name="number">The frame number, from 0.</param>
    /// <param name="time">The time since the first frame.</param>
    public static void DrawLiveFrame(Mat frame, Mat background, int number, TimeSpan time)
    {
        background.CopyTo(frame);

        double angle = time.TotalSeconds * Math.PI / 2; // One turn every four seconds.
        var centre = new Point(frame.Width / 2, frame.Height / 2);
        var ball = new Point(centre.X + (int)(450 * Math.Cos(angle)), centre.Y + (int)(300 * Math.Sin(angle)));

        Cv2.Line(frame, centre, ball, s_black, 6, LineTypes.AntiAlias);
        Cv2.Circle(frame, ball, 90, s_white, -1, LineTypes.AntiAlias);
        Cv2.PutText(frame, $"Live frame {number}", new Point(40, 90), HersheyFonts.HersheySimplex, 2, s_white, 4, LineTypes.AntiAlias);
    }


    /// <summary>
    /// Finds the edges in a grey or BGR image.
    /// </summary>
    /// <param name="image">The image to search.</param>
    /// <param name="edges">Replaced by an 8-bit grey image: 255 on an edge, otherwise 0.</param>
    public static void FindEdges(Mat image, Mat edges)
    {
        if (image.Channels() == 1)
        {
            Cv2.Canny(image, edges, 50, 150);
            return;
        }

        using var grey = new Mat();
        Cv2.CvtColor(image, grey, ColorConversionCodes.BGR2GRAY);
        Cv2.Canny(grey, edges, 50, 150);
    }


    private static Mat CreateGradient(int width, int height)
    {
        var image = new Mat(height, width, MatType.CV_8UC3);

        for (int y = 0; y < height; y++)
        {
            Span<Vec3b> row = image.RowSpan<Vec3b>(y);
            byte green = (byte)(y * 200 / height);

            for (int x = 0; x < width; x++)
            {
                byte blue = (byte)(x * 255 / width);
                row[x] = new Vec3b(blue, green, (byte)(200 - (blue * 3 / 4)));
            }
        }

        return image;
    }


    private static void DrawCheckerboard(Mat image, Rect area)
    {
        for (int y = area.Top; y < area.Bottom; y++)
        {
            Span<Vec3b> row = image.RowSpan<Vec3b>(y);

            for (int x = area.Left; x < area.Right; x++)
            {
                byte level = (byte)((x + y) % 2 == 0 ? 255 : 0);
                row[x] = new Vec3b(level, level, level);
            }
        }
    }
}
