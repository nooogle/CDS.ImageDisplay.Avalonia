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
/// Shows an image beside a filtered copy, with controls for the features of <see cref="BitmapDisplayPanel"/>.
/// </summary>
public partial class MainWindow : Window
{
    private const string TestImageName = "Test image";

    // Where the pointer is, for the status line. The panel is null while it is over neither.
    private BitmapDisplayPanel? _pointerPanel;
    private Point _pointerPosition;

    // The still image on the left, to filter again when the filter changes. Null while live frames
    // are shown instead, but not while live mode has yet to show its first.
    private Mat? _source;

    // Whether the left panel's values were stretched to 8 bits, so are not those of the file.
    private bool _isStretched;

    private bool _isClosed;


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


    /// <summary>
    /// The files that the Open button offers: those that OpenCV reads on every platform, so not AVIF,
    /// which its Windows and Linux builds lack. Avalonia's own list of image types has no TIFF.
    /// </summary>
    internal static FilePickerFileType ImageFileType { get; } = new("Images")
    {
        Patterns =
        [
            "*.tif", "*.tiff", "*.png", "*.jpg", "*.jpeg", "*.jpe", "*.bmp", "*.dib", "*.gif", "*.webp",
            "*.jp2", "*.hdr", "*.pic", "*.pbm", "*.pgm", "*.ppm", "*.pxm", "*.pnm", "*.pfm", "*.sr", "*.ras",
        ],
        AppleUniformTypeIdentifiers = ["public.tiff", "public.image"],
        MimeTypes = ["image/tiff", "image/*"],
    };


    /// <summary>The running live feed, or <see langword="null"/> while live mode is off.</summary>
    internal LiveFeed? LiveFeed { get; private set; }


    /// <summary>Makes the background for live mode. Tests replace it to make live mode fail.</summary>
    internal Func<Mat> CreateLiveBackground { get; set; } = DemoImages.CreateLiveBackground;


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

            using ImageFile file = await Task.Run(() => ImageFile.Decode(content.ToArray()));

            if (!_isClosed)
            {
                ShowStill(name, file);
            }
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
        _isClosed = true;
        DiscardLive();
        _source?.Dispose();
        _source = null;
        base.OnClosed(e);
    }


    private ImageFilter Filter => (ImageFilter)((Choice)FilterChoice.SelectedItem!).Value;


    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open an image",
                FileTypeFilter = [ImageFileType, FilePickerFileTypes.All],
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


    private void OnTestImageClick(object? sender, RoutedEventArgs e) => ShowTestImage();


    private void OnLiveSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (LiveSwitch.IsChecked == true)
        {
            StartLive();
        }
        else if (LiveFeed is { } feed)
        {
            LiveFeed = null;

            using (feed)
            {
                ShowLastLiveFrame(feed.Stop());
            }
        }
    }


    private void OnFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        // There is neither a feed nor a source while the window is being created.
        if (LiveFeed is { } feed)
        {
            feed.Filter = Filter;
            UpdatePaletteHint();
        }
        else if (_source is not null)
        {
            ShowFiltered(_source, steadyScale: false);
        }
    }


    private void StartLive()
    {
        ClearError();

        // What the window says about the image on the left stays until the first frame replaces it.
        LiveFeed? feed = null;
        feed = new LiveFeed(Filter, CreateLiveBackground, ShowLiveFrame, OnLiveFeedFailed);
        LiveFeed = feed;

        // Runs on the live feed's thread.
        void ShowLiveFrame(Mat frame, Mat filtered)
        {
            LeftPanel.SetImage(frame);
            RightPanel.SetImage(filtered);

            // Posted after the images and at the same priority as the panels use, so it runs after they
            // are in place.
            Dispatcher.UIThread.Post(() => OnLiveFrameShown(feed), DispatcherPriority.Background);
        }
    }


    private void OnLiveFrameShown(LiveFeed? feed)
    {
        // The feed may have ended while this was waiting.
        if (LiveFeed == feed && _source is not null)
        {
            _source.Dispose();
            _source = null;
            _isStretched = false;
            OriginalTitle.Text = "Live (8-bit colour)";
            UpdatePaletteHint();
        }

        // The pixel under a pointer that is still may have changed.
        UpdateStatus();
    }


    /// <summary>
    /// Ends live mode, leaving its last frame on display.
    /// </summary>
    private void StopLive() => LiveSwitch.IsChecked = false;


    /// <summary>
    /// Ends live mode without showing its last frame, for when something else is about to be shown.
    /// </summary>
    private void DiscardLive()
    {
        LiveFeed? feed = LiveFeed;
        LiveFeed = null; // First, so that the switch has nothing left to stop.
        LiveSwitch.IsChecked = false;
        feed?.Dispose();
    }


    /// <summary>
    /// Shows the frame that a feed ended with, so that the filter can still be changed.
    /// </summary>
    /// <param name="frame">The frame. If it is empty, the feed failed at once and the image from before it stays.</param>
    private void ShowLastLiveFrame(Mat frame)
    {
        bool hasFrame = !frame.Empty();

        if (hasFrame)
        {
            SetSource(frame, isStretched: false);
            LeftPanel.SetImage(frame);
            OriginalTitle.Text = "Last live frame (8-bit colour)";
        }

        if (_source is null)
        {
            return;
        }

        try
        {
            // The filter may have changed since the feed last used it. The scale is the feed's, so that
            // stopping does not change the brightness.
            ShowFiltered(_source, steadyScale: hasFrame);
        }
        catch (Exception ex)
        {
            // Filtering may be what ended the feed.
            ShowError($"Could not filter the image: {ex.Message}");
        }
    }


    private void OnLiveFeedFailed(Exception exception) => Dispatcher.UIThread.Post(() =>
    {
        StopLive();
        ShowError($"Live mode stopped: {exception.Message}");
    });


    private void ShowTestImage()
    {
        using var file = new ImageFile(DemoImages.CreateTestImage(), "8-bit colour", IsStretched: false);
        ShowStill(TestImageName, file);
    }


    /// <summary>
    /// Shows an image that is not live, ending live mode. If that fails, everything stays as it was.
    /// </summary>
    internal void ShowStill(string name, ImageFile file)
    {
        // First, because it can fail, and then nothing else may change.
        using var filtered = new Mat();
        ImageFilters.Apply(file.Image, Filter, filtered, steadyScale: false);

        DiscardLive();
        ClearError();
        SetSource(file.Image, file.IsStretched);
        LeftPanel.SetImage(file.Image);
        RightPanel.SetImage(filtered);
        OriginalTitle.Text = $"{name}, {file.Image.Width} × {file.Image.Height} ({file.Description})";
        UpdatePaletteHint();
        UpdateStatus();
    }


    /// <summary>
    /// Keeps a copy of the image on the left.
    /// </summary>
    private void SetSource(Mat image, bool isStretched)
    {
        Mat source = image.Clone();
        _source?.Dispose();
        _source = source;
        _isStretched = isStretched;
    }


    /// <summary>
    /// Shows a filtered copy of the image on the left. An image of the same size keeps the view.
    /// </summary>
    private void ShowFiltered(Mat image, bool steadyScale)
    {
        using var filtered = new Mat();
        ImageFilters.Apply(image, Filter, filtered, steadyScale);
        RightPanel.SetImage(filtered);
        UpdatePaletteHint();
        UpdateStatus();
    }


    private void UpdatePaletteHint()
    {
        bool isColour = _source is null || _source.Channels() > 1; // Live frames are in colour.

        PaletteHint.Text = isColour
            ? "Palettes apply to 8-bit grey images, so only the right panel changes."
            : "Palettes apply to 8-bit grey images, so both panels change.";

        if (Filter == ImageFilter.CannyEdges)
        {
            PaletteHint.Text += " Canny edges are only black or white, so some palettes look like Standard.";
        }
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
            StatusText.Text = "Move the pointer over an image to see its position, pixel value and zoom.";
            return;
        }

        System.Drawing.PointF position = panel.MapDisplayToImage(_pointerPosition);
        int x = (int)Math.Floor(position.X);
        int y = (int)Math.Floor(position.Y);

        string pixel = panel.TryGetPixel(x, y, out PixelValue value)
            ? $"X {x}, Y {y}     {Describe(value)}"
            : "Outside the image";

        bool isLeft = panel == LeftPanel;
        string label = isLeft ? "Original" : ((Choice)FilterChoice.SelectedItem!).Text;

        if (_isStretched)
        {
            label = isLeft ? "Image" : label;
            pixel += isLeft ? " (stretched to 8 bits)" : " (from an image stretched to 8 bits)";
        }

        string zoom = (panel.Zoom * 100).ToString("0.#", CultureInfo.CurrentCulture);
        StatusText.Text = $"{label}     {pixel}     Zoom {zoom}%";
    }


    private static string Describe(PixelValue value) => value.Format == PixelFormat.Gray8
        ? $"Grey {value.Red}"
        : $"R {value.Red}, G {value.Green}, B {value.Blue}";
}
