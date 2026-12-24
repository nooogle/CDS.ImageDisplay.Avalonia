# CDS.ImageDisplay.Avalonia

An [Avalonia](https://avaloniaui.net) panel for showing images, with zoom, pan, fitting and greyscale
palettes, and a bridge that shows [OpenCvSharp5](https://github.com/shimat/opencvsharp) `Mat` images on
it. For imaging and machine-vision apps on macOS, Windows and Linux, on .NET 10.

**Work in progress.** The packages are not published yet, so for now reference the projects from source.
Overlays and selection tools are planned.

| Package | Purpose |
|---|---|
| `CDS.ImageDisplay.Avalonia` | `BitmapDisplayPanel`, the image panel. Does not depend on OpenCV. |
| `CDS.ImageDisplay.Avalonia.OpenCvSharp5` | Shows a `Mat` on the panel, and converts between OpenCvSharp and `System.Drawing` geometry |

The namespaces leave out "Avalonia": `CDS.ImageDisplay.Display` and `CDS.ImageDisplay.OpenCv`.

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

## Choosing a native OpenCV package

OpenCvSharp5 needs a native OpenCV library, which the bridge leaves the app to choose. Add one for each
platform that the app runs on, at the same version as `OpenCvSharp5`:

| Platform | Package |
|---|---|
| macOS, Apple silicon | `OpenCvSharp5.runtime.osx.arm64` |
| macOS, Intel | `OpenCvSharp5.runtime.osx.x64` |
| Windows x64 | `OpenCvSharp5.runtime.win`, or `OpenCvSharp5.runtime.win.slim` |
| Windows Arm64 | `OpenCvSharp5.runtime.win-arm64`, or `OpenCvSharp5.runtime.win-arm64.slim` |
| Linux x64 | `OpenCvSharp5.official.runtime.linux-x64`, or the same name with `.headless` or `.slim` added |
| Linux Arm64 | `OpenCvSharp5.official.runtime.linux-arm64`, or the same name with `.headless` or `.slim` added |

The slim packages are smaller but leave out some modules, such as `dnn`, `videoio` and `highgui`. The
headless ones leave out only `highgui`, OpenCV's own windows, which an Avalonia app does not need.

## Demo

```
dotnet run --project samples/CDS.ImageDisplay.Avalonia.Demo
```

It shows an image beside a filtered copy, with controls for the panel's features and a live mode fed from a
worker thread. Images that are not 8-bit, such as 16-bit and floating-point TIFFs, are stretched to 8 bits by
the demo; the libraries do not do that.

## Building

Needs the .NET 10 SDK.

```
dotnet build
dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests
```

[MinVer](https://github.com/adamralph/minver) sets the version from git tags such as `v0.1.0`. One tag
covers both packages.

## Licence

[MIT](LICENSE)
