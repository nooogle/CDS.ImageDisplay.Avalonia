using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;
using OpenCvSharp;
using Rect = OpenCvSharp.Rect;
using Window = Avalonia.Controls.Window;

namespace PackageTest;

/// <summary>
/// Shows a small image, then checks that it, an overlay and a selection came out right.
/// </summary>
public partial class MainWindow : Window
{
    private readonly Mat _image = new(48, 64, MatType.CV_8UC3);


    /// <summary>Creates the window and shows the image: blue on the left, red on the right, a lime square between.</summary>
    public MainWindow()
    {
        InitializeComponent();

        _image[new Rect(0, 0, 32, 48)].SetTo(new Scalar(255, 0, 0));
        _image[new Rect(32, 0, 32, 48)].SetTo(new Scalar(0, 0, 255));

        ImagePanel.SetImage(_image);
        ImagePanel.Overlays.AddRectangle(
            new Rect(24, 16, 16, 16), System.Drawing.Color.Lime, fillColor: System.Drawing.Color.Lime);

        Opened += async (_, _) =>
        {
            // An ordinary app has no way to know when a frame has reached the screen, so wait a little.
            await Task.Delay(TimeSpan.FromSeconds(1));
            Finish();
        };
    }


    private void Finish()
    {
        Console.WriteLine($"{RuntimeInformation.OSDescription}, {RuntimeInformation.ProcessArchitecture}");
        Console.WriteLine($"CDS.ImageDisplay.Avalonia {VersionOf(typeof(BitmapDisplayPanel))}");
        Console.WriteLine($"CDS.ImageDisplay.Avalonia.OpenCvSharp5 {VersionOf(typeof(DrawingConversionExtensions))}");
        Console.WriteLine($"OpenCV {Cv2.GetVersionString()}");

        List<string> faults = [.. CheckPicture(), .. CheckRegion()];
        Program.HasFinished = true;
        Console.WriteLine(faults.Count == 0 ? "PASS" : $"FAIL: {string.Join(" ", faults)}");

        if (!Program.StayOpen && Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Dispatcher.UIThread.Post(() => desktop.Shutdown(faults.Count == 0 ? 0 : 1));
        }
    }


    private IEnumerable<string> CheckPicture()
    {
        using var picture = new RenderTargetBitmap(PixelSize.FromSize(ImagePanel.Bounds.Size, 1));
        picture.Render(ImagePanel);

        (string Name, float X, float Y, (byte Red, byte Green, byte Blue) Colour)[] expected =
        [
            ("left", 8, 24, (0, 0, 255)),
            ("right", 56, 24, (255, 0, 0)),
            ("overlay", 32, 24, (0, 255, 0)),
        ];

        foreach (var (name, x, y, colour) in expected)
        {
            var actual = ReadPixel(picture, ImagePanel.MapImageToDisplay(new System.Drawing.PointF(x, y)));
            if (actual != colour) { yield return $"The {name} colour is {actual}, not {colour}."; }
        }
    }


    private IEnumerable<string> CheckRegion()
    {
        var region = new System.Drawing.Rectangle(4, 6, 20, 10);
        ImagePanel.RegionTool.Region = region;

        if (ImagePanel.RegionTool.Region is not { } selected)
        {
            yield return "There is no region.";
            yield break;
        }

        using Mat crop = _image[selected.ToOpenCvRect()];
        if (crop.Width != 20 || crop.Height != 10) { yield return $"The crop is {crop.Width} x {crop.Height}, not 20 x 10."; }
    }


    private static (byte Red, byte Green, byte Blue) ReadPixel(Bitmap bitmap, Avalonia.Point position)
    {
        var pixel = new byte[4];
        var handle = GCHandle.Alloc(pixel, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(
                new PixelRect((int)position.X, (int)position.Y, 1, 1), handle.AddrOfPinnedObject(), pixel.Length, pixel.Length);
        }
        finally
        {
            handle.Free();
        }

        // The order of the colours depends on the platform.
        if (bitmap.Format == PixelFormats.Rgba8888) { return (pixel[0], pixel[1], pixel[2]); }
        if (bitmap.Format == PixelFormats.Bgra8888) { return (pixel[2], pixel[1], pixel[0]); }
        throw new NotSupportedException($"The bitmap's format is {bitmap.Format}.");
    }


    private static string VersionOf(Type type) =>
        type.Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
}
