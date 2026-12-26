# CDS.ImageDisplay.Avalonia.OpenCvSharp5

Shows [OpenCvSharp5](https://github.com/shimat/opencvsharp) `Mat` images on the
[CDS.ImageDisplay.Avalonia](https://www.nuget.org/packages/CDS.ImageDisplay.Avalonia) panel, draws OpenCV results over
them, and converts positions between the two. For macOS, Windows and Linux.

It needs .NET 10, and Avalonia 12.2.2 or later.

```
dotnet add package CDS.ImageDisplay.Avalonia.OpenCvSharp5
```

This brings the panel with it. You must also add a native OpenCV package, as below.

## Add OpenCV itself

Add `OpenCvSharp5`, and a native package for each platform that your app runs on. For a Mac with Apple silicon:

```
dotnet add package OpenCvSharp5
dotnet add package OpenCvSharp5.runtime.osx.arm64
```

| Platform | Native package |
|---|---|
| macOS, Apple silicon | `OpenCvSharp5.runtime.osx.arm64` |
| macOS, Intel | `OpenCvSharp5.runtime.osx.x64` |
| Windows x64 | `OpenCvSharp5.runtime.win`, or `OpenCvSharp5.runtime.win.slim` |
| Windows Arm64 | `OpenCvSharp5.runtime.win-arm64`, or `OpenCvSharp5.runtime.win-arm64.slim` |
| Linux x64 | `OpenCvSharp5.official.runtime.linux-x64`, or the same name with `.headless` or `.slim` added |
| Linux Arm64 | `OpenCvSharp5.official.runtime.linux-arm64`, or the same name with `.headless` or `.slim` added |

**The native packages must be exactly the same version as `OpenCvSharp5`.** With both in your project file, you can
see the versions side by side and update them together. If they are wrong, the first call to OpenCV throws a
`TypeInitializationException`. Its inner exception says why:

| Inner exception | Cause |
|---|---|
| `DllNotFoundException`, naming `OpenCvSharpExtern` | The native package for this platform is missing |
| `NotSupportedException`, mentioning "binding ABI" | The native package is a different version from `OpenCvSharp5` |

## Example

In a new Avalonia app called `MyApp`, replace the contents of `MainWindow.axaml`. The namespaces leave out
"Avalonia":

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:display="using:CDS.ImageDisplay.Display"
        x:Class="MyApp.MainWindow"
        Title="MyApp">
  <display:BitmapDisplayPanel x:Name="ImagePanel" />
</Window>
```

And of `MainWindow.axaml.cs`:

```csharp
using CDS.ImageDisplay.OpenCv;
using OpenCvSharp;
using Window = Avalonia.Controls.Window; // OpenCvSharp has a Window class too.

namespace MyApp;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Or load a picture: Cv2.ImRead("photo.jpg")
        using var image = new Mat(480, 640, MatType.CV_8UC3, Scalar.DarkSlateGray);
        Cv2.Circle(image, new Point(320, 240), 100, Scalar.Orange, thickness: -1);
        ImagePanel.SetImage(image);

        // Overlays are drawn over the image, and do not change it.
        ImagePanel.Overlays.AddRectangle(new Rect(220, 140, 200, 200), System.Drawing.Color.Lime);
        ImagePanel.Overlays.AddCrosshair(new Point2f(320, 240), lineColor: System.Drawing.Color.Lime);
    }
}
```

`SetImage` takes a `CV_8UC1`, `CV_8UC3` (BGR) or `CV_8UC4` (BGRA) `Mat`, and copies it.

## Before you update

- Keep `CDS.ImageDisplay.Avalonia` and this package at the same version, if your project names both.
- A new version may need a newer `OpenCvSharp5`. Update your native packages to match.
- Until version 1.0, a new minor version, such as 0.2, may change the API. The
  [release notes](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/releases) say what changed.

## More

- [Full guide](https://github.com/nooogle/CDS.ImageDisplay.Avalonia#readme), with every feature and more examples
- [Problems and questions](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/issues)
- [MIT licence](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/blob/master/LICENSE)
