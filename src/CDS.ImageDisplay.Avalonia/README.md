# CDS.ImageDisplay.Avalonia

An [Avalonia](https://avaloniaui.net) control for showing images, with zoom, pan, greyscale palettes, overlay shapes
and text, and tools for selecting a region, a line or points. It is for imaging and machine-vision apps on macOS,
Windows and Linux.

It needs .NET 10, and Avalonia 12.2.2 or later.

```
dotnet add package CDS.ImageDisplay.Avalonia
```

To show OpenCV images, add
[CDS.ImageDisplay.Avalonia.OpenCvSharp5](https://www.nuget.org/packages/CDS.ImageDisplay.Avalonia.OpenCvSharp5) as well.
This package does not depend on OpenCV.

## Example

In a new Avalonia app called `MyApp`, replace the contents of `MainWindow.axaml`. The namespaces leave out
"Avalonia":

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:display="using:CDS.ImageDisplay.Display"
        x:Class="MyApp.MainWindow"
        Title="MyApp">
  <display:BitmapDisplayPanel x:Name="ImagePanel" MouseMode="Region" />
</Window>
```

And of `MainWindow.axaml.cs`, giving the path of an image of your own:

```csharp
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace MyApp;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        using var image = new Bitmap("photo.jpg");
        ImagePanel.SetImage(image);

        ImagePanel.Overlays.AddText("Drag to select a region", new System.Drawing.PointF(10, 10), System.Drawing.Color.Lime);
        ImagePanel.RegionTool.RegionChanged += (_, e) => Title = $"Selected: {e.Region}";
    }
}
```

The image starts fitted to the window. The mouse wheel, two-finger scrolling and pinching zoom, and holding Space
while dragging pans.

## Before you update

Until version 1.0, a new minor version, such as 0.2, may change the API. The
[release notes](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/releases) say what changed.

## More

- [Full guide](https://github.com/nooogle/CDS.ImageDisplay.Avalonia#readme), with every feature and more examples
- [Problems and questions](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/issues)
- [MIT licence](https://github.com/nooogle/CDS.ImageDisplay.Avalonia/blob/master/LICENSE)
