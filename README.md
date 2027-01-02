# CDS.ImageDisplay.Avalonia

[![CI](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/actions/workflows/ci.yml/badge.svg)](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/actions/workflows/ci.yml)
[![CodeQL](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/actions/workflows/codeql.yml/badge.svg)](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/actions/workflows/codeql.yml)
[![OpenSSF Scorecard](https://api.securityscorecards.dev/projects/github.com/nooogle/CDS.ImageDisplay.Avalonia/badge)](https://securityscorecards.dev/viewer/?uri=github.com/nooogle/CDS.ImageDisplay.Avalonia)
[![NuGet: CDS.ImageDisplay.Avalonia](https://img.shields.io/nuget/v/CDS.ImageDisplay.Avalonia?label=CDS.ImageDisplay.Avalonia)](https://www.nuget.org/packages/CDS.ImageDisplay.Avalonia)
[![NuGet: CDS.ImageDisplay.Avalonia.OpenCvSharp5](https://img.shields.io/nuget/v/CDS.ImageDisplay.Avalonia.OpenCvSharp5?label=CDS.ImageDisplay.Avalonia.OpenCvSharp5)](https://www.nuget.org/packages/CDS.ImageDisplay.Avalonia.OpenCvSharp5)
[![License](https://img.shields.io/github/license/nooogle/CDS.ImageDisplay.Avalonia)](LICENSE)

An [Avalonia](https://avaloniaui.net) panel for showing images, with zoom, pan, fitting and greyscale
palettes, overlays drawn on the image, tools for selecting a region, a line or points, and a bridge that shows
[OpenCvSharp5](https://github.com/shimat/opencvsharp) `Mat` images and results on it. For imaging and machine-vision apps on macOS, Windows and Linux, on .NET 10.

| Package | Purpose |
|---|---|
| `CDS.ImageDisplay.Avalonia` | `BitmapDisplayPanel`, the image panel. Does not depend on OpenCV. |
| `CDS.ImageDisplay.Avalonia.OpenCvSharp5` | Shows a `Mat` on the panel, draws OpenCvSharp results as overlays, and converts between OpenCvSharp and `System.Drawing` geometry |

## Installing

The packages need .NET 10, and Avalonia 12.2.2 or later. To show images without OpenCV:

```
dotnet add package CDS.ImageDisplay.Avalonia
```

To use OpenCvSharp5, add the bridge, which brings the panel with it, and OpenCvSharp5 with a
[native package for each platform](#choosing-a-native-opencv-package). For a Mac with Apple silicon:

```
dotnet add package CDS.ImageDisplay.Avalonia.OpenCvSharp5
dotnet add package OpenCvSharp5
dotnet add package OpenCvSharp5.runtime.osx.arm64
```

If your project names both `CDS.ImageDisplay.Avalonia` packages, keep them at the same version. Until version 1.0, a new
minor version, such as 0.2, may change the API. The [release notes](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/releases)
say what changed.

The namespaces leave out "Avalonia": `CDS.ImageDisplay.Display`, `CDS.ImageDisplay.Overlays`,
`CDS.ImageDisplay.Selection` and `CDS.ImageDisplay.OpenCv`.

## Using the panel

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:display="using:CDS.ImageDisplay.Display"
        x:Class="MyApp.MainWindow">
  <DockPanel>
    <CheckBox x:Name="LockSwitch" DockPanel.Dock="Top" Content="Lock view" />
    <display:BitmapDisplayPanel x:Name="ImagePanel"
                                IsViewLocked="{Binding #LockSwitch.IsChecked}"
                                GreyscalePaletteMode="Viridis" />
  </DockPanel>
</Window>
```

```csharp
using Avalonia.Controls;
using CDS.ImageDisplay.OpenCv;
using OpenCvSharp;
using Window = Avalonia.Controls.Window; // OpenCvSharp has a Window class too.

namespace MyApp;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        using Mat image = Cv2.ImRead("photo.jpg", ImreadModes.Grayscale);
        ImagePanel.SetImage(image);
    }
}
```

A faint pastel checkerboard fills the panel while there is no image, and surrounds the image once there is one. Set
`Background` to use another brush in both places.

The photo is loaded in grey because palettes apply only to 8-bit grey images. Colour images are shown as
they are.

- `SetImage` copies the pixels before it returns, so the `Mat` can be reused or disposed at once. It can
  be called from any thread. If images arrive faster than they can be shown, only the latest is.
- A `Mat` must be `CV_8UC1`, `CV_8UC3` (BGR) or `CV_8UC4` (BGRA). Other types throw
  `NotSupportedException`.
- Without OpenCV, pass an Avalonia `Bitmap`, or implement `IImageSource` to show pixels in memory.

The image starts fitted to the panel. The mouse wheel, two-finger scrolling and pinching zoom about the
pointer, and dragging pans. Set `DisplayMode` to fit the image again or show it at actual size, and
`ViewSource` to make one panel follow another. Zoom is in physical screen pixels: at a zoom of 1, one
image pixel covers one screen pixel, including on a Retina display.

## Overlays

`Overlays` draws shapes and text over the image: rectangles, circles, ellipses, rotated rectangles, donuts,
lines, polygons, crosshairs, and a text panel in the corner. They can be changed from any thread, so a worker
can show a frame and what it found in it:

```csharp
using System.Drawing;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;
using CDS.ImageDisplay.Overlays;
using OpenCvSharp;

namespace MyApp;

public static class Inspection
{
    // Called on the worker thread for each frame.
    public static void Show(BitmapDisplayPanel panel, Mat frame, Point2f centre, float radius)
    {
        panel.SetImage(frame);

        using (panel.Overlays.BeginUpdate())
        {
            panel.Overlays.Clear();
            panel.Overlays.AddCircle(centre, radius, Color.Lime, lineWidth: 2, lineStyle: DashStyle.Dash);
            panel.Overlays.AddCrosshair(centre, lineColor: Color.Lime);
            panel.Overlays.TextPanel.AddText("Pass", TextPanelStdMsgTypes.Success);
        }
    }
}
```

- Overlays stay until they are cleared, even if the image changes. Inside `BeginUpdate`, the panel keeps
  painting the old ones until the scope ends, so a half-built set is never seen.
- The image is shown when the UI thread is free, so the overlays can briefly be a frame ahead of it, on the
  panel and in an image saved while frames are arriving.
- Positions are measured from the top-left corner of the top-left pixel, so the middle of that pixel is
  (0.5, 0.5). OpenCV calls it (0, 0). The methods that take OpenCvSharp types add the half pixel for you,
  except for `Rect`, `Rect2f` and the position of text, which already start at a corner.
- Positions and sizes are in image pixels and follow the zoom. Line widths, crosshair arms and gaps, and
  font sizes are in Avalonia's device-independent units and do not.
- `Overlays.Enabled = false` hides them without clearing them, and `Overlays.Opacity`, from 0 to 1, fades them
  to show the image behind. Both also apply to a saved image.

`DashStyle` and `FontStyle` have the same names as types in `Avalonia.Media`. In a file that imports both
namespaces, say which you mean:

```csharp
using DashStyle = CDS.ImageDisplay.Overlays.DashStyle;
using FontStyle = CDS.ImageDisplay.Overlays.FontStyle;
```

### Drawing your own

`PaintUnder` is raised before the image is drawn and `PaintOver` after everything else, both on the UI
thread. Draw in panel units, and use `MapImageToDisplay` to find a place on the image:

```csharp
ImagePanel.PaintOver += (_, e) =>
{
    var area = new System.Drawing.RectangleF(100, 100, 200, 150);
    Rect onPanel = ImagePanel.MapImageToDisplay(area);
    e.Context.DrawRectangle(new Pen(Brushes.Yellow, 2), onPanel);
};
ImagePanel.InvalidateVisual();
```

Call `InvalidateVisual` when what a handler draws has changed, but never from inside a handler. An exception
from a handler stops the window drawing.

### Saving the result

On the UI thread, `RenderImageWithOverlays` makes a copy of the image at full size with the shapes drawn on
it. It leaves out the text panel and anything drawn by the paint events, and returns null if there is no
image:

```csharp
using Bitmap? result = ImagePanel.RenderImageWithOverlays();
result?.Save("result.png", PngBitmapEncoderOptions.Default);
```

Line widths, crosshairs and text are in image pixels here, so they look thin and small on a large image.

## Selecting

`MouseMode` lets the user select part of the image with the left button. This shows a region, with a box to
lock it:

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:display="using:CDS.ImageDisplay.Display"
        x:Class="MyApp.CropWindow">
  <DockPanel>
    <CheckBox DockPanel.Dock="Top" Content="Lock region"
              IsChecked="{Binding #ImagePanel.RegionTool.IsLocked, Mode=TwoWay}" />
    <display:BitmapDisplayPanel x:Name="ImagePanel" MouseMode="Region" />
  </DockPanel>
</Window>
```

`RegionChanged` is raised when the user has finished changing the region, so it is the place to crop:

```csharp
using CDS.ImageDisplay.OpenCv;
using OpenCvSharp;
using Window = Avalonia.Controls.Window;

namespace MyApp;

public partial class CropWindow : Window
{
    private readonly Mat _image = Cv2.ImRead("photo.jpg");

    public CropWindow()
    {
        InitializeComponent();
        ImagePanel.SetImage(_image);

        ImagePanel.RegionTool.RegionChanged += (_, e) =>
        {
            if (e.Region is { } region) // Null if the user removed it.
            {
                using var crop = new Mat(_image, region.ToOpenCvRect());
                Cv2.ImWrite("crop.png", crop);
            }
        };
    }
}
```

| `MouseMode` | Left drag | Left click | Right click |
|---|---|---|---|
| `None` | Pans | | |
| `Region` | Draws, moves or resizes the region | Removes it, if beside it | |
| `Line` | Draws or moves the line, or moves one end | Removes it, if beside it | |
| `Points` | Adds or moves a numbered point | Adds a point | Removes a point |
| `Custom` | Up to your app | Up to your app | Up to your app |

- In every mode the wheel, two-finger scrolling and pinching zoom, and holding Space while dragging pans. Escape
  cancels a drag with a selection tool.
- While the panel has the keyboard focus, which it takes when the user draws or clicks the region, the arrow keys
  move the region by 1 pixel, or by 10 with Ctrl or ⌘. With Shift they resize it.
- A press takes the nearest point, or the nearer end of the line. The middle third of the line moves all of it.
- Points and line ends that the user places snap to the centre of a pixel. A line's length is therefore measured from
  centre to centre: 9 across a 10-pixel object. Positions that your code sets are kept exactly.
- Read or set the selection with `RegionTool.Region`, `LineTool.Line` and `PointsTool.Points`, on the UI thread
  only. They change when a drag ends. Until then, `RegionDragging`, `LineDragging` and `PointsDragging` report
  what is being drawn. Neither these nor the `Changed` events are raised when your code sets a selection.
- Each tool has `IsLocked`, `IsVisible`, `LineColor` and `GrabDistance`. While a tool is locked or hidden, dragging
  pans instead.
- The region and the line are shown only in their own mode, and the points in every mode. None of them appears in an
  image saved with `RenderImageWithOverlays`.
- If the user chooses the mode from a list, give the panel the keyboard focus afterwards. Otherwise the list keeps
  it, and Space opens the list again:

```csharp
ModeList.DropDownClosed += (_, _) => ImagePanel.Focus();
```

The tools are read-only properties of the panel, so XAML cannot bind a selection to your view model. Bind it in code,
here to a `Rectangle?` property called `Region`. `LineTool.LineProperty` and `PointsTool.PointsProperty` work the same
way:

```csharp
using Avalonia.Data;
using CDS.ImageDisplay.Selection;

ImagePanel.RegionTool.Bind(RegionTool.RegionProperty, new Binding("Region") { Source = viewModel });
```

### Selecting on a reduced copy of an image

To show a reduced copy but select in the full-size image, set `MapImageToDisplayScaleFactor`, for example to 0.5 for
a half-size copy. If the copy's size was rounded up, a selection can then reach a few pixels past the full-size
image, so clip a region before cropping:

```csharp
var wholeImage = new System.Drawing.Rectangle(0, 0, fullImage.Width, fullImage.Height);
var toCrop = System.Drawing.Rectangle.Intersect(region, wholeImage);

if (toCrop.Width > 0 && toCrop.Height > 0)
{
    using var crop = new Mat(fullImage, toCrop.ToOpenCvRect());
}
```

Check points and the ends of a line in the same way before reading the pixels under them.

### Passing positions to OpenCV

A region is in whole pixels, so `ToOpenCvRect` is all it needs. Points and the ends of a line are at the centres
of pixels, unless your code sets them elsewhere. Like overlays, they are measured from the corner of the top-left
pixel, so its centre is (0.5, 0.5), but OpenCV calls that (0, 0). These methods convert them:

| Method | Gives |
|---|---|
| `position.ToOpenCvPixel()` | The OpenCV pixel that a position is in, such as the one the user clicked |
| `pixel.ToPixelCornerPointF()` | The middle of an OpenCV pixel, as a position to select or draw |
| `positions.ToPixelCentrePoint2fArray()` | Exact positions for OpenCV, half a pixel less |
| `positions.ToPixelCornerPointFArray()` | Exact positions from OpenCV, half a pixel more |

```csharp
Point2f[] forOpenCv = ImagePanel.PointsTool.Points.ToPixelCentrePoint2fArray();
```

For one position, such as a line's end, use `ToPixelCentrePoint2f()`.

### Handling the mouse yourself

In `Custom` mode the left button is yours. The panel gives the pointer's position on the image, and `PaintOver` can
draw the result. This draws a line while the button is held, in a window with an `ImagePanel` like the one above:

```csharp
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using CDS.ImageDisplay.Selection;

namespace MyApp;

public partial class DrawWindow : Window
{
    public DrawWindow()
    {
        InitializeComponent();

        System.Drawing.PointF? start = null;
        System.Drawing.PointF end = default;

        ImagePanel.MouseMode = ImageMouseMode.Custom;

        ImagePanel.ImagePointerPressed += (_, e) =>
        {
            if (ImagePanel.MouseMode == ImageMouseMode.Custom && !e.IsPanning && e.Button == MouseButton.Left)
            {
                start = end = e.ImagePosition;
            }
        };

        ImagePanel.ImagePointerMoved += (_, e) =>
        {
            if (!e.IsPanning && start is not null)
            {
                end = e.ImagePosition;
                ImagePanel.InvalidateVisual();
            }
        };

        ImagePanel.ImagePointerReleased += (_, e) =>
        {
            if (!e.IsPanning && e.Button == MouseButton.Left && start is not null)
            {
                // Use the line from start to e.ImagePosition here.
                start = null;
                ImagePanel.InvalidateVisual();
            }
        };

        ImagePanel.PointerCaptureLost += (_, _) =>
        {
            start = null;
            ImagePanel.InvalidateVisual();
        };

        ImagePanel.PaintOver += (_, e) =>
        {
            if (start is { } from)
            {
                e.Context.DrawLine(
                    new Pen(Brushes.Yellow, 2),
                    ImagePanel.MapImageToDisplay(from),
                    ImagePanel.MapImageToDisplay(end));
            }
        };
    }
}
```

- Ignore events with `IsPanning` set: the user is holding Space, and that drag is for the view.
- A drag can end without `ImagePointerReleased`, for example if the mode changes, so handle `PointerCaptureLost` too.
- The pointer events are raised in every mode, so check `MouseMode` if it can change.

## Choosing a native OpenCV package

OpenCvSharp5 needs a native OpenCV library, which the bridge leaves the app to choose. Add `OpenCvSharp5` itself, and a
native package for each platform that the app runs on. For example, for Windows x64:

```
dotnet add package OpenCvSharp5
dotnet add package OpenCvSharp5.runtime.win
```

| Platform | Package |
|---|---|
| macOS, Apple silicon | `OpenCvSharp5.runtime.osx.arm64` |
| macOS, Intel | `OpenCvSharp5.runtime.osx.x64` |
| Windows x64 | `OpenCvSharp5.runtime.win`, or `OpenCvSharp5.runtime.win.slim` |
| Windows Arm64 | `OpenCvSharp5.runtime.win-arm64`, or `OpenCvSharp5.runtime.win-arm64.slim` |
| Linux x64 | `OpenCvSharp5.official.runtime.linux-x64`, or the same name with `.headless` or `.slim` added |
| Linux Arm64 | `OpenCvSharp5.official.runtime.linux-arm64`, or the same name with `.headless` or `.slim` added |

**The native packages must be exactly the same version as `OpenCvSharp5`.** With both in your project file, you can see
the versions side by side and update them together. A new version of the bridge may need a newer `OpenCvSharp5`, and then
your native packages must be updated to match. If they are wrong, the first call to OpenCV throws a
`TypeInitializationException`. Its inner exception says why:

| Inner exception | Cause |
|---|---|
| `DllNotFoundException`, naming `OpenCvSharpExtern` | The native package for this platform is missing |
| `NotSupportedException`, mentioning "binding ABI" | The native package is a different version from `OpenCvSharp5` |

The slim packages are smaller but leave out some modules, such as `dnn`, `videoio` and `highgui`. The
headless ones leave out only `highgui`, OpenCV's own windows, which an Avalonia app does not need.

## Demo

```
dotnet run --project samples/CDS.ImageDisplay.Avalonia.Demo
```

It shows an image with overlays beside a filtered copy, with controls for the panel's features, selection tools on
the left image, and a live mode fed from a worker thread. Images that are not 8-bit, such as 16-bit and floating-point TIFFs, are stretched to 8 bits by
the demo; the libraries do not do that.

## Building

Needs the .NET 10 SDK, 10.0.400 or later.

```
dotnet build
dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests
```

[MinVer](https://github.com/adamralph/minver) sets the version from git tags such as `v0.1.0`. One tag
covers both packages.

## Licence

[MIT](LICENSE)
