using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;
using OpenCvSharp;
using Point = Avalonia.Point;
using Window = Avalonia.Controls.Window;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// Shows an image beside its edges, with controls for the features of <see cref="BitmapDisplayPanel"/>.
/// </summary>
public partial class MainWindow : Window
{
    private const string TestImageName = "Test image";

    // Where the pointer is, for the status line. The panel is null while it is over neither.
    private BitmapDisplayPanel? _pointerPanel;
    private Point _pointerPosition;


    /// <summary>
    /// Creates the window, showing the test image.
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();

        foreach (BitmapDisplayPanel panel in new[] { LeftPanel, RightPanel })
        {
            // The panel marks a move as handled while it is being dragged.
            panel.AddHandler(PointerMovedEvent, OnPanelPointerMoved, handledEventsToo: true);
            panel.PointerExited += OnPanelPointerExited;

            // Zooming moves the image under a pointer that is still.
            panel.PaintRectChanged += (_, _) => UpdateStatus();
        }

        ShowTestImage();
        UpdateStatus();
    }


    /// <summary>The running live feed, or <see langword="null"/> while live mode is off.</summary>
    internal LiveFeed? LiveFeed { get; private set; }


    /// <summary>
    /// Reads an image file and shows it, ending live mode. If that fails, the user is told and
    /// everything else stays as it was.
    /// </summary>
    /// <param name="name">The name to show to the user.</param>
    /// <param name="openRead">Opens the file. It is an argument so that its errors are shown too.</param>
    internal async Task OpenFileAsync(string name, Func<Task<Stream>> openRead)
    {
        OpenButton.IsEnabled = false;

        try
        {
            using var content = new MemoryStream();

            await using (Stream stream = await openRead())
            {
                await stream.CopyToAsync(content);
            }

            using var edges = new Mat();
            using Mat image = await Task.Run(() => Decode(content.ToArray(), edges));

            StopLive();
            ShowStill(name, image, edges);
        }
        catch (Exception ex)
        {
            // There are many ways for a file to be unreadable, and none should end the app.
            ShowError($"Could not open {name}: {ex.Message}");
        }
        finally
        {
            OpenButton.IsEnabled = true;
        }
    }


    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        StopLive();
        base.OnClosed(e);
    }


    /// <summary>
    /// Decodes an image file and finds its edges.
    /// </summary>
    private static Mat Decode(byte[] content, Mat edges)
    {
        // AnyColor gives 8-bit grey for a grey file, so that palettes apply to it, and BGR for others.
        Mat? image = content.Length == 0 ? null : Cv2.ImDecode(content, ImreadModes.AnyColor);

        if (image is null || image.Empty())
        {
            image?.Dispose();
            throw new InvalidDataException("it is not an image that OpenCV can read.");
        }

        try
        {
            DemoImages.FindEdges(image, edges);
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }


    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open an image",
                FileTypeFilter = [FilePickerFileTypes.ImageAll, FilePickerFileTypes.All],
            });

            if (files is [IStorageFile file])
            {
                using (file)
                {
                    await OpenFileAsync(file.Name, file.OpenReadAsync);
                }
            }
        }
        catch (Exception ex)
        {
            // Nothing above an async void method can catch this.
            ShowError($"Could not choose a file: {ex.Message}");
        }
    }


    private void OnTestImageClick(object? sender, RoutedEventArgs e)
    {
        StopLive();
        ShowTestImage();
    }


    private void OnLiveSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (LiveSwitch.IsChecked != true)
        {
            // The last frame stays on display.
            LiveFeed?.Dispose();
            LiveFeed = null;
        }
        else if (LiveFeed is null)
        {
            ClearError();
            OriginalTitle.Text = "Live (colour)";
            ShowPaletteHint(isColour: true);
            LiveFeed = new LiveFeed(ShowLiveFrame, OnLiveFeedFailed);
        }
    }


    private void StopLive() => LiveSwitch.IsChecked = false;


    /// <summary>
    /// Shows a frame. Runs on the live feed's thread.
    /// </summary>
    private void ShowLiveFrame(Mat frame, Mat edges)
    {
        LeftPanel.SetImage(frame);
        RightPanel.SetImage(edges);

        // The pixel under a pointer that is still may have changed. Posted after the images and at
        // the same priority as the panels use, so it runs after they are in place.
        Dispatcher.UIThread.Post(UpdateStatus, DispatcherPriority.Background);
    }


    private void OnLiveFeedFailed(Exception exception) => Dispatcher.UIThread.Post(() =>
    {
        StopLive();
        ShowError($"Live mode stopped: {exception.Message}");
    });


    private void ShowTestImage()
    {
        using Mat image = DemoImages.CreateTestImage();
        using var edges = new Mat();
        DemoImages.FindEdges(image, edges);
        ShowStill(TestImageName, image, edges);
    }


    private void ShowStill(string name, Mat image, Mat edges)
    {
        ClearError();
        LeftPanel.SetImage(image);
        RightPanel.SetImage(edges);

        bool isColour = image.Channels() > 1;
        OriginalTitle.Text = $"{name}, {image.Width} × {image.Height} ({(isColour ? "colour" : "8-bit grey")})";
        ShowPaletteHint(isColour);
        UpdateStatus();
    }


    private void ShowPaletteHint(bool isColour)
    {
        PaletteHint.Text = (isColour
            ? "Palettes only apply to 8-bit grey images, so they change the edges but not this colour original."
            : "Palettes apply to both images, because this original is 8-bit grey.")
            + " Edges are only black or white, so with them Fire and Hot look the same as Standard.";
    }


    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorBar.IsVisible = true;
    }


    private void ClearError() => ErrorBar.IsVisible = false;


    private void OnPanelPointerMoved(object? sender, PointerEventArgs e)
    {
        _pointerPanel = (BitmapDisplayPanel)sender!;
        _pointerPosition = e.GetPosition(_pointerPanel);
        UpdateStatus();
    }


    private void OnPanelPointerExited(object? sender, PointerEventArgs e)
    {
        if (_pointerPanel == sender)
        {
            _pointerPanel = null;
            UpdateStatus();
        }
    }


    private void UpdateStatus()
    {
        if (_pointerPanel is not { } panel)
        {
            StatusText.Text = "Move the pointer over an image to see its position, original pixel value and zoom.";
            return;
        }

        System.Drawing.PointF position = panel.MapDisplayToImage(_pointerPosition);
        int x = (int)Math.Floor(position.X);
        int y = (int)Math.Floor(position.Y);

        string pixel = panel.TryGetPixel(x, y, out PixelValue value)
            ? $"X {x}, Y {y}     {Describe(value)}"
            : "Outside the image";

        string zoom = (panel.Zoom * 100).ToString("0.#", CultureInfo.CurrentCulture);
        StatusText.Text = $"{(panel == LeftPanel ? "Original" : "Edges")}     {pixel}     Zoom {zoom}%";
    }


    private static string Describe(PixelValue value) => value.Format == PixelFormat.Gray8
        ? $"Grey {value.Red}"
        : $"R {value.Red}, G {value.Green}, B {value.Blue}";
}
