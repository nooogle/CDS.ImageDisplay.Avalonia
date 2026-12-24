using AwesomeAssertions;
using CDS.ImageDisplay.Demo;
using OpenCvSharp;

namespace CDS.ImageDisplay.Tests.Demo;

/// <summary>
/// Tests for the filters of the demo's right panel.
/// </summary>
[TestClass]
[TestCategory("Demo")]
public sealed class ImageFiltersTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    public void Apply_EachFilter_GivesGreyLevels(int channels)
    {
        using Mat image = GradientWithSquare(channels);

        foreach (ImageFilter filter in Enum.GetValues<ImageFilter>())
        {
            using var result = new Mat();
            ImageFilters.Apply(image, filter, result, steadyScale: false);

            result.Type().Should().Be(MatType.CV_8UC1);
            result.Size().Should().Be(image.Size());
            int levels = LevelCount(result);

            if (filter == ImageFilter.CannyEdges)
            {
                levels.Should().Be(2);
            }
            else
            {
                levels.Should().BeGreaterThan(2, "{0} should show a palette's colours", filter);
            }
        }
    }


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Apply_ImageWithNoEdges_IsBlackExceptInGrey(bool steadyScale)
    {
        using var image = new Mat(40, 60, MatType.CV_8UC3, new Scalar(90, 90, 90));

        foreach (ImageFilter filter in Enum.GetValues<ImageFilter>())
        {
            using var result = new Mat();
            ImageFilters.Apply(image, filter, result, steadyScale);

            Cv2.MinMaxLoc(result, out double min, out double max);
            double expected = filter == ImageFilter.Grey ? 90 : 0;
            (min, max).Should().Be((expected, expected), "that is what {0} should give", filter);
        }
    }


    [TestMethod]
    public void Apply_StillImage_StretchesDistanceToTheWholeRange()
    {
        using Mat image = GradientWithSquare(1);
        using var result = new Mat();

        ImageFilters.Apply(image, ImageFilter.DistanceFromEdges, result, steadyScale: false);

        Cv2.MinMaxLoc(result, out double min, out double max);
        (min, max).Should().Be((0, 255));
    }


    [TestMethod]
    public void Apply_SteadyScale_DoesNotDependOnTheRestOfTheImage()
    {
        // The second image has another shape, so its greatest distance is smaller.
        using var one = new Mat(200, 400, MatType.CV_8UC1, new Scalar(0));
        Cv2.Rectangle(one, new Rect(20, 20, 40, 160), new Scalar(255), -1);
        using Mat two = one.Clone();
        Cv2.Rectangle(two, new Rect(340, 20, 40, 160), new Scalar(255), -1);

        foreach (ImageFilter filter in new[] { ImageFilter.DistanceFromEdges, ImageFilter.EdgeStrength })
        {
            using var resultOne = new Mat();
            using var resultTwo = new Mat();
            ImageFilters.Apply(one, filter, resultOne, steadyScale: true);
            ImageFilters.Apply(two, filter, resultTwo, steadyScale: true);

            using Mat nearOne = resultOne.SubMat(new Rect(0, 0, 150, 200));
            using Mat nearTwo = resultTwo.SubMat(new Rect(0, 0, 150, 200));
            Cv2.Norm(nearOne, nearTwo, NormTypes.INF).Should().Be(0);
            LevelCount(nearOne).Should().BeGreaterThan(2);
        }
    }


    private static Mat GradientWithSquare(int channels)
    {
        using var grey = new Mat(100, 200, MatType.CV_8UC1);

        for (int y = 0; y < grey.Rows; y++)
        {
            Span<byte> row = grey.RowSpan<byte>(y);

            for (int x = 0; x < row.Length; x++)
            {
                row[x] = (byte)(x / 2);
            }
        }

        Cv2.Rectangle(grey, new Rect(60, 30, 50, 40), new Scalar(255), -1);

        var image = new Mat();
        Cv2.Merge([.. Enumerable.Repeat(grey, channels)], image);
        return image;
    }


    private static int LevelCount(Mat image)
    {
        var levels = new HashSet<byte>();

        for (int y = 0; y < image.Rows; y++)
        {
            foreach (byte level in image.RowSpan<byte>(y))
            {
                levels.Add(level);
            }
        }

        return levels.Count;
    }
}
