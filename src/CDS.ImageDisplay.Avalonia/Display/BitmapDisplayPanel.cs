using System.Drawing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Selection;
using Bitmap = Avalonia.Media.Imaging.Bitmap;
using Point = Avalonia.Point;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Display;

/// <summary>
/// Shows an image, with zoom, pan, display modes, greyscale palettes and mapping between image and
/// control coordinates.
/// </summary>
/// <remarks>
/// <para>
/// An image starts fitted to the panel and is refitted when the panel is resized, until the user
/// zooms or pans, or <see cref="Zoom"/> or <see cref="DisplayMode"/> changes that.
/// </para>
/// <para>
/// The mouse wheel, two-finger scrolling and pinching on a trackpad zoom about the pointer, and
/// dragging with the left button pans. <see cref="IsViewLocked"/> turns these off. <see cref="MouseMode"/>
/// can give the left button another use; holding the spacebar then makes a drag pan.
/// </para>
/// <para>
/// Image positions use <c>System.Drawing</c> types and are measured from the top-left corner of the
/// top-left pixel. Positions on the panel use Avalonia types, in device-independent units. Zoom is
/// in physical screen pixels, so at a zoom of 1 one image pixel covers one screen pixel at any
/// screen scale.
/// </para>
/// <para>
/// <see cref="SetImage(IImageSource?)"/>, <see cref="SetImage(Bitmap?)"/> and <see cref="ClearImage"/>
/// can be called from any thread, and <see cref="Overlays"/> can be used from any thread. Everything else is
/// for the UI thread only.
/// </para>
/// </remarks>
public partial class BitmapDisplayPanel : Control
{
    /// <summary>
    /// Defines the <see cref="Zoom"/> property.
    /// </summary>
    public static readonly StyledProperty<double> ZoomProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, double>(
            nameof(Zoom),
            defaultValue: 1,
            defaultBindingMode: BindingMode.TwoWay,
            validate: double.IsFinite,
            coerce: CoerceZoom);


    /// <summary>
    /// Defines the <see cref="DisplayMode"/> property.
    /// </summary>
    public static readonly StyledProperty<BitmapDisplayMode> DisplayModeProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, BitmapDisplayMode>(
            nameof(DisplayMode),
            defaultValue: BitmapDisplayMode.FitToWindowCentred,
            defaultBindingMode: BindingMode.TwoWay,
            validate: Enum.IsDefined);


    /// <summary>
    /// Defines the <see cref="GreyscalePaletteMode"/> property.
    /// </summary>
    public static readonly StyledProperty<GreyscalePaletteMode> GreyscalePaletteModeProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, GreyscalePaletteMode>(
            nameof(GreyscalePaletteMode),
            defaultValue: GreyscalePaletteMode.Standard,
            validate: Enum.IsDefined);


    /// <summary>
    /// Defines the <see cref="CustomGreyscalePalette"/> property.
    /// </summary>
    public static readonly StyledProperty<GreyscalePalette?> CustomGreyscalePaletteProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, GreyscalePalette?>(nameof(CustomGreyscalePalette));


    /// <summary>
    /// Defines the <see cref="SmoothWhenReduced"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> SmoothWhenReducedProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, bool>(nameof(SmoothWhenReduced), defaultValue: true);


    /// <summary>
    /// Defines the <see cref="Background"/> property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, IBrush?>(nameof(Background));


    // The zoom and pan maths, in physical pixels. It is the authority on the view: Zoom and
    // DisplayMode are compared with it to tell a change made by the app from one made here.
    private readonly VirtualDisplay _view;

    // An image set on another thread passes through three buffers, which change places instead of
    // being copied:
    //   _workerBuffer   being filled; guarded by _workerLock
    //   _pendingBuffer  complete, waiting for the UI thread; guarded by _pendingLock
    //   _buffer         on display; this field is used only by the UI thread
    // The UI thread never takes _workerLock, so it never waits for a worker's copy. _pendingLock is
    // only held for a moment. Where both are needed, _workerLock is taken first.
    //
    // Avalonia's renderer reads the bitmap of _buffer too, on its own thread, and may still draw it
    // after the buffers have changed places. By then a worker may be filling it again, so a source
    // that is far faster than the screen can briefly show frames out of order.
    private ImageBuffer _buffer = new();

    private readonly object _workerLock = new();
    private ImageBuffer _workerBuffer = new();

    private readonly object _pendingLock = new();
    private ImageBuffer _pendingBuffer = new();

    // These three are guarded by _pendingLock.
    private bool _hasPendingImage;
    private bool _clearedSinceDisplayed; // A worker has removed the image, even if it then set another.
    private bool _isApplyPosted;

    // EffectiveGreyscalePalette, for workers: they cannot read Avalonia properties.
    private volatile GreyscalePalette _palette = GreyscalePalette.ForMode(GreyscalePaletteMode.Standard);

    // The centred mode that a zoom or pan left for Free, to return to when an image of another size
    // arrives. Null while the mode is the one the app chose.
    private BitmapDisplayMode? _modeToRestore;

    private TopLevel? _topLevel;

    // Physical pixels per device-independent unit. The last known value is kept while detached.
    private double _renderScaling = 1;

    // The value when PaintRectChanged was last raised.
    private Rect _reportedPaintRect;


    static BitmapDisplayPanel()
    {
        ClipToBoundsProperty.OverrideDefaultValue<BitmapDisplayPanel>(true);
        AffectsRender<BitmapDisplayPanel>(SmoothWhenReducedProperty, BackgroundProperty);
        PointerTouchPadGestureMagnifyEvent.AddClassHandler<BitmapDisplayPanel>((panel, e) => panel.OnTouchPadMagnify(e));
        FocusableProperty.OverrideMetadata<BitmapDisplayPanel>(new StyledPropertyMetadata<bool>(coerce: CoerceFocusable));
    }


    /// <summary>
    /// Creates a panel with no image.
    /// </summary>
    public BitmapDisplayPanel()
    {
        _view = new VirtualDisplay((_, _) => InvalidateVisual());
        Overlays = new OverlayManager(RequestOverlayRepaint);
        RegionTool = new RegionTool(RequestOverlayRepaint);
        RegionTool.PropertyChanged += (_, _) => UpdateCursor();
        LineTool = new LineTool(RequestOverlayRepaint);
        LineTool.PropertyChanged += (_, _) => UpdateCursor();
        PointsTool = new PointsTool(RequestOverlayRepaint);
        PointsTool.PropertyChanged += (_, _) => UpdateCursor();
    }


    /// <summary>
    /// Raised when <see cref="ImageSize"/> has changed.
    /// </summary>
    public event EventHandler? ImageSizeChanged;


    /// <summary>
    /// Raised when <see cref="PaintRect"/> has changed, for example by zooming or resizing.
    /// </summary>
    public event EventHandler? PaintRectChanged;


    /// <summary>
    /// The zoom level, in physical screen pixels per image pixel. It is limited to
    /// <see cref="ZoomLimits.MinZoom"/> and <see cref="ZoomLimits.MaxZoom"/>, and snaps to 1 when
    /// within <see cref="ZoomLimits.SnapToZoom1Tolerance"/> of it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Changing it, or zooming or panning by hand, in a centred display mode switches to
    /// <see cref="BitmapDisplayMode.Free"/>. The centred mode comes back when the image is cleared or
    /// replaced by one of a different size.
    /// </para>
    /// <para>
    /// Setting this property in code does so even if the panel already has that zoom. A style or
    /// binding that supplies the zoom the panel already has cannot, because nothing changes.
    /// </para>
    /// <para>
    /// The source of a two-way binding can keep a value beyond the limits, although the panel's own
    /// zoom is limited.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The value is not a finite number.</exception>
    public double Zoom
    {
        get => GetValue(ZoomProperty);

        set
        {
            // Read first: handlers of a change may set a centred mode, which must then stay.
            bool isAlreadyShown = VirtualDisplay.LimitZoom((float)value) == _view.Zoom;

            SetValue(ZoomProperty, value);

            // Setting the zoom already shown raises no property change, but the app has still chosen
            // exactly this zoom.
            _unsnappedZoom = null;

            if (isAlreadyShown && _view.Mode != BitmapDisplayMode.Free)
            {
                LeaveCentredMode();
                PublishView();
            }
        }
    }


    /// <summary>
    /// How the image is placed in the panel. The default is
    /// <see cref="BitmapDisplayMode.FitToWindowCentred"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// After setting this to <see cref="BitmapDisplayMode.Free"/>, the mode and zoom are kept
    /// whatever size of image arrives.
    /// </para>
    /// <para>
    /// That is not noticed when a style, XAML or a binding chooses <see cref="BitmapDisplayMode.Free"/>
    /// while the panel is already in that mode after a zoom or pan, because nothing changes. An image
    /// of a different size then still returns to the centred mode.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The value is not a defined display mode.</exception>
    public BitmapDisplayMode DisplayMode
    {
        get => GetValue(DisplayModeProperty);

        set
        {
            // SetValue checks both of these too, but only after the lines below have taken effect.
            VerifyAccess();

            if (!Enum.IsDefined(value))
            {
                throw new ArgumentException($"{value} is not a defined display mode.", nameof(value));
            }

            // Choosing Free when a zoom has already switched to it raises no property change, so
            // OnPropertyChanged cannot see that the app has now chosen it.
            _modeToRestore = null;
            _unsnappedZoom = null;
            SetValue(DisplayModeProperty, value);
        }
    }


    /// <summary>
    /// The palette for <see cref="PixelFormat.Gray8"/> images; other images are unaffected.
    /// <see cref="GreyscalePaletteMode.Custom"/> uses <see cref="CustomGreyscalePalette"/>.
    /// Changing it updates the image already shown.
    /// </summary>
    public GreyscalePaletteMode GreyscalePaletteMode
    {
        get => GetValue(GreyscalePaletteModeProperty);
        set => SetValue(GreyscalePaletteModeProperty, value);
    }


    /// <summary>
    /// The palette shown while <see cref="GreyscalePaletteMode"/> is
    /// <see cref="GreyscalePaletteMode.Custom"/>; the standard greyscale palette is shown while
    /// this is <see langword="null"/>. Make one with <see cref="GreyscalePalette.FromColors"/> or
    /// <see cref="GreyscalePalette.FromStops"/>.
    /// </summary>
    /// <remarks>
    /// Setting this does not change <see cref="GreyscalePaletteMode"/>.
    /// </remarks>
    public GreyscalePalette? CustomGreyscalePalette
    {
        get => GetValue(CustomGreyscalePaletteProperty);
        set => SetValue(CustomGreyscalePaletteProperty, value);
    }


    /// <summary>
    /// Whether the image is smoothed when shown below a zoom of 1. The default is
    /// <see langword="true"/>. At a zoom of 1 and above, pixels always have hard edges.
    /// </summary>
    public bool SmoothWhenReduced
    {
        get => GetValue(SmoothWhenReducedProperty);
        set => SetValue(SmoothWhenReducedProperty, value);
    }


    /// <summary>
    /// The brush behind the image, which fills the panel while there is no image. The default is
    /// <see langword="null"/>, which gives a faint pastel checkerboard.
    /// </summary>
    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }


    /// <summary>
    /// The size of the image in pixels, or <see cref="Size.Empty"/> if there is no image.
    /// </summary>
    public Size ImageSize
    {
        get
        {
            VerifyAccess();
            return _view.ImageSize;
        }
    }


    /// <summary>
    /// Where the whole image is drawn on the panel, which may extend beyond it. Empty if there is
    /// nothing to display.
    /// </summary>
    public Rect PaintRect
    {
        get
        {
            VerifyAccess();
            return ToPanel(_view.PaintRect);
        }
    }


    /// <summary>
    /// The palette that <see cref="GreyscalePaletteMode"/> and <see cref="CustomGreyscalePalette"/>
    /// currently select.
    /// </summary>
    public GreyscalePalette EffectiveGreyscalePalette
    {
        get
        {
            VerifyAccess();
            GreyscalePaletteMode mode = GreyscalePaletteMode;

            return mode == GreyscalePaletteMode.Custom
                ? CustomGreyscalePalette ?? GreyscalePalette.ForMode(GreyscalePaletteMode.Standard)
                : GreyscalePalette.ForMode(mode);
        }
    }


    /// <summary>
    /// A scale factor applied when mapping image coordinates to the panel. The inverse is applied
    /// when mapping the other way.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Clamped to the range 0.01 to 100. NaN is ignored. The default is 1. This does not affect how the image is
    /// drawn, only the mapping methods, the positions and sizes of <see cref="Overlays"/>, and the
    /// selection tools, which are clipped to the image again when this changes.
    /// </para>
    /// <para>
    /// Useful when positions come from an image of a different resolution. For example, positions
    /// found in a full-size image that is displayed at half size need a scale factor of 0.5.
    /// </para>
    /// <para>
    /// The region and line are clipped after each change of this and of the image's size. When both change
    /// together, set this first if it gets smaller, and the image first if this gets larger. Otherwise part of a
    /// selection may be lost in between.
    /// </para>
    /// <para>
    /// The tools take the size of the other image to be the displayed size divided by this, rounded. If the
    /// displayed size was itself rounded up, that is slightly too large, so a selection can reach a few pixels past
    /// the other image. For example, an image 103 wide displayed 52 wide at 0.5 is taken to be 104 wide. Clip
    /// a selection to the other image before reading its pixels.
    /// </para>
    /// </remarks>
    public float MapImageToDisplayScaleFactor
    {
        get
        {
            VerifyAccess();
            return _view.MapImageToDisplayScaleFactor;
        }

        set
        {
            VerifyAccess();
            _view.MapImageToDisplayScaleFactor = value;
            TellToolsTheImageSize();
            RequestOverlayRepaint();
            UpdateCursor();
        }
    }


    /// <summary>
    /// Copies an image and shows it. The source is not used after this returns. Can be called from
    /// any thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An image of the same size as the previous one keeps the view. One of a different size
    /// returns to the centred display mode that a zoom or pan had left, if any.
    /// </para>
    /// <para>
    /// On the UI thread this takes effect at once, replacing any image still waiting from another
    /// thread. On other threads the image is shown, and events are raised, when the UI thread is
    /// next free; if several arrive before then, only the latest is shown.
    /// </para>
    /// </remarks>
    /// <param name="source">
    /// The image, or <see langword="null"/> (or a source with no pixels) to remove the image.
    /// </param>
    /// <exception cref="ArgumentException">The source is invalid; the previous image is kept.</exception>
    public void SetImage(IImageSource? source)
    {
        if (CheckAccess())
        {
            SetImageOnUIThread(source);
        }
        else
        {
            SetImageOnWorkerThread(source);
        }
    }


    /// <summary>
    /// Copies an Avalonia bitmap and shows it, as <see cref="SetImage(IImageSource?)"/> does. Can be
    /// called from any thread.
    /// </summary>
    /// <param name="image">The image, or <see langword="null"/> to remove the image.</param>
    /// <exception cref="NotSupportedException">The bitmap's pixels cannot be read.</exception>
    public void SetImage(Bitmap? image)
    {
        if (image is null)
        {
            ClearImage();
            return;
        }

        // CopyPixels converts to the format of the bitmap it copies into.
        using var copy = new WriteableBitmap(image.PixelSize, image.Dpi, PixelFormats.Bgra8888, AlphaFormat.Unpremul);
        using ILockedFramebuffer frame = copy.Lock();
        image.CopyPixels(frame);
        SetImage(new FramebufferSource(frame));
    }


    /// <summary>
    /// Removes the image. Can be called from any thread, and takes effect when
    /// <see cref="SetImage(IImageSource?)"/> would.
    /// </summary>
    /// <remarks>
    /// The next image starts a new view, even if it is the same size as this one.
    /// </remarks>
    public void ClearImage() => SetImage((IImageSource?)null);


    /// <summary>
    /// Centres the image, keeping the zoom. Does nothing unless <see cref="DisplayMode"/> is
    /// <see cref="BitmapDisplayMode.Free"/>, because the image is already centred in other modes.
    /// </summary>
    public void CentreImage()
    {
        VerifyAccess();
        _view.Centre();
        PublishView();
    }


    /// <summary>
    /// Reads one pixel of the image, as it was supplied: the greyscale palette does not affect it.
    /// </summary>
    /// <remarks>
    /// This takes the image's own pixels, so <see cref="MapImageToDisplayScaleFactor"/> does not apply. When
    /// that is not 1, multiply a position from <see cref="MapDisplayToImage(Point)"/> by it before rounding down
    /// to a column and row.
    /// </remarks>
    /// <param name="x">The column, from 0 at the left.</param>
    /// <param name="y">The row, from 0 at the top.</param>
    /// <param name="value">The pixel, or the default value if the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> if there is no image or the position is outside it.</returns>
    public bool TryGetPixel(int x, int y, out PixelValue value)
    {
        VerifyAccess();
        return _buffer.TryGetPixel(x, y, out value);
    }


    /// <summary>
    /// Maps a position on the image to the panel.
    /// </summary>
    /// <param name="imagePoint">A position on the image.</param>
    /// <param name="align">
    /// <see cref="DisplayPixelAlign.Centre"/> adds half the displayed size of an image pixel, so that
    /// a whole-numbered position maps to the middle of its pixel.
    /// </param>
    /// <returns>A position on the panel, or the origin if there is nothing to display.</returns>
    public Point MapImageToDisplay(PointF imagePoint, DisplayPixelAlign align = DisplayPixelAlign.TopLeft)
    {
        VerifyAccess();
        PointF point = _view.MapImageToDisplay(imagePoint) + AlignmentOffset(align);
        return new Point(point.X / _renderScaling, point.Y / _renderScaling);
    }


    /// <summary>
    /// Maps a rectangle on the image to the panel.
    /// </summary>
    /// <param name="imageRect">A rectangle on the image.</param>
    /// <param name="align">
    /// <see cref="DisplayPixelAlign.Centre"/> moves the result by half the displayed size of an image
    /// pixel. Its size is unaffected.
    /// </param>
    /// <returns>A rectangle on the panel, or an empty one if there is nothing to display.</returns>
    public Rect MapImageToDisplay(RectangleF imageRect, DisplayPixelAlign align = DisplayPixelAlign.TopLeft)
    {
        VerifyAccess();
        RectangleF rect = _view.MapImageToDisplay(imageRect);
        rect.Location += AlignmentOffset(align);
        return ToPanel(rect);
    }


    /// <summary>
    /// Maps a distance on the image to the panel.
    /// </summary>
    /// <param name="imageDistance">A distance in image pixels.</param>
    /// <returns>A distance in device-independent units, or 0 if there is nothing to display.</returns>
    public double MapImageToDisplay(float imageDistance)
    {
        VerifyAccess();
        return _view.MapImageToDisplay(imageDistance) / _renderScaling;
    }


    /// <summary>
    /// Maps a position on the panel, such as the pointer's, to the image.
    /// </summary>
    /// <param name="displayPoint">A position on the panel.</param>
    /// <returns>
    /// A position on the image, which may be outside it, or an empty point if there is nothing to
    /// display.
    /// </returns>
    public PointF MapDisplayToImage(Point displayPoint)
    {
        VerifyAccess();
        return _view.MapDisplayToImage(ToPhysical(displayPoint));
    }


    /// <summary>
    /// Maps a rectangle on the panel to the image.
    /// </summary>
    /// <param name="displayRect">A rectangle on the panel.</param>
    /// <returns>
    /// A rectangle on the image, which may extend beyond it, or an empty one if there is nothing to
    /// display.
    /// </returns>
    public RectangleF MapDisplayToImage(Rect displayRect)
    {
        VerifyAccess();
        PointF topLeft = ToPhysical(displayRect.TopLeft);
        PointF bottomRight = ToPhysical(displayRect.BottomRight);
        return _view.MapDisplayToImage(RectangleF.FromLTRB(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y));
    }


    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _topLevel = TopLevel.GetTopLevel(this);

        if (_topLevel is not null)
        {
            _topLevel.ScalingChanged += OnTopLevelScalingChanged;
            WatchKeys(_topLevel);
        }

        UpdateDisplaySize();
        Follow(ViewSource);
    }


    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_topLevel is not null)
        {
            _topLevel.ScalingChanged -= OnTopLevelScalingChanged;
            StopWatchingKeys(_topLevel);
            _topLevel = null;
        }

        // The button's release will not reach this panel, and must not be reported if the panel is added back.
        _panningPointer = null;

        Follow(null);
        base.OnDetachedFromVisualTree(e);
    }


    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ZoomProperty)
        {
            OnZoomPropertyChanged();
        }
        else if (change.Property == DisplayModeProperty)
        {
            OnDisplayModePropertyChanged();
        }
        else if (change.Property == GreyscalePaletteModeProperty || change.Property == CustomGreyscalePaletteProperty)
        {
            _palette = EffectiveGreyscalePalette;
            _buffer.Palette = _palette;
            InvalidateVisual();
        }
        else if (change.Property == BoundsProperty)
        {
            UpdateDisplaySize();
        }
        else if (change.Property == ViewSourceProperty)
        {
            if (this.IsAttachedToVisualTree())
            {
                Follow(ViewSource);
            }
        }
        else if (change.Property == IsViewLockedProperty)
        {
            if (_dragKind == DragKind.Pan)
            {
                EndDrag(); // Only ever in progress when this has just become true.
            }
        }
        else if (change.Property == MouseModeProperty)
        {
            OnMouseModePropertyChanged();
        }
    }


    private static double CoerceZoom(AvaloniaObject panel, double value)
    {
        // The view holds the zoom as a float. A value it accepts is returned untouched, so that the
        // app reads back exactly what it set.
        float zoom = (float)value;
        float limited = VirtualDisplay.LimitZoom(zoom);
        return limited == zoom ? value : limited;
    }


    private void OnZoomPropertyChanged()
    {
        float zoom = (float)Zoom;

        if (zoom == _view.Zoom)
        {
            return; // PublishView is reporting the view's own zoom.
        }

        LeaveCentredMode();
        _unsnappedZoom = null;
        _view.Zoom = zoom;
        PublishView();
    }


    private void OnDisplayModePropertyChanged()
    {
        if (DisplayMode == _view.Mode)
        {
            return; // PublishView is reporting the view's own mode.
        }

        _modeToRestore = null;
        _unsnappedZoom = null;
        _view.Mode = DisplayMode;
        PublishView();
    }


    private void OnTopLevelScalingChanged(object? sender, EventArgs e) => UpdateDisplaySize();


    private void UpdateDisplaySize()
    {
        _renderScaling = _topLevel?.RenderScaling ?? _renderScaling;

        var size = new Size(
            (int)Math.Round(Bounds.Width * _renderScaling),
            (int)Math.Round(Bounds.Height * _renderScaling));

        if (_view.DisplaySize != size)
        {
            _view.DisplaySize = size;
            CopyFollowedView();
        }

        PublishView();
    }


    private void SetImageOnUIThread(IImageSource? source)
    {
        // First, because it throws if the source is invalid, and then nothing else may change.
        _buffer.SetImage(source);

        bool clearedFirst;

        lock (_pendingLock)
        {
            // This image is newer than one still waiting. A callback already posted finds nothing.
            _hasPendingImage = false;
            clearedFirst = _clearedSinceDisplayed;
            _clearedSinceDisplayed = false;

            if (_buffer.Bitmap is null)
            {
                _pendingBuffer.SetImage(null); // Frees the old pixels.
            }
        }

        OnImageReplaced(clearedFirst);
    }


    /// <summary>
    /// Copies an image on the calling thread and leaves it for the UI thread to show.
    /// </summary>
    private void SetImageOnWorkerThread(IImageSource? source)
    {
        bool post;

        lock (_workerLock)
        {
            _workerBuffer.Palette = _palette;
            _workerBuffer.SetImage(source);
            bool cleared = _workerBuffer.Bitmap is null;

            lock (_pendingLock)
            {
                (_pendingBuffer, _workerBuffer) = (_workerBuffer, _pendingBuffer);
                _hasPendingImage = true;
                _clearedSinceDisplayed |= cleared;

                // One callback shows whatever is latest when it runs, so a fast producer cannot
                // build up a queue.
                post = !_isApplyPosted;
                _isApplyPosted = true;
            }

            if (cleared)
            {
                _workerBuffer.SetImage(null); // Frees the pixels of the image it replaced.
            }
        }

        if (post)
        {
            // Background is below Input. At Default, which is above it, a fast producer always has
            // another callback queued before any input is handled, so the app stops responding.
            Dispatcher.Post(ApplyPendingImage, DispatcherPriority.Background);
        }
    }


    /// <summary>
    /// Shows the image that a worker thread left, if there still is one.
    /// </summary>
    private void ApplyPendingImage()
    {
        bool clearedFirst;

        lock (_pendingLock)
        {
            _isApplyPosted = false;

            if (!_hasPendingImage)
            {
                return;
            }

            (_buffer, _pendingBuffer) = (_pendingBuffer, _buffer);
            _hasPendingImage = false;
            clearedFirst = _clearedSinceDisplayed;
            _clearedSinceDisplayed = false;

            if (_buffer.Bitmap is null)
            {
                _pendingBuffer.SetImage(null); // Frees the old pixels.
            }
        }

        // The palette may have changed since the worker used it. Like the events, this is outside
        // the lock because it can take a while.
        _buffer.Palette = _palette;
        OnImageReplaced(clearedFirst);
    }


    /// <summary>
    /// Updates the view after the buffer's image has changed.
    /// </summary>
    /// <param name="clearedFirst">
    /// Whether the previous image was removed before this one was set. That starts a new view, so
    /// it must count even when the panel was never drawn without an image. Otherwise the result of
    /// clearing and setting on a worker would depend on timing.
    /// </param>
    private void OnImageReplaced(bool clearedFirst)
    {
        Size previousSize = _view.ImageSize;

        if (clearedFirst)
        {
            SetViewImageSize(Size.Empty);
            TellToolsTheImageSize();
        }

        SetViewImageSize(_buffer.Size);

        if (clearedFirst || previousSize != _view.ImageSize)
        {
            CopyFollowedView();
        }

        // The pixels have changed even if the view has not.
        InvalidateVisual();
        PublishView(imageSizeChanged: previousSize != _view.ImageSize);
    }


    private void SetViewImageSize(Size size)
    {
        Size previousSize = _view.ImageSize;

        if (previousSize == size)
        {
            return;
        }

        _view.ImageSize = size;
        _unsnappedZoom = null;

        // A zoom set while there was no image was meant for this one, so it is kept.
        if (!previousSize.IsEmpty && _modeToRestore is { } mode)
        {
            _modeToRestore = null;
            _view.Mode = mode;
        }
    }


    /// <summary>
    /// Brings the properties into line with the view, then raises the events for what changed.
    /// Call this after every change to the view.
    /// </summary>
    /// <remarks>
    /// Handlers and bindings may change the view again from inside this. That is safe because the
    /// view is read afresh at each step.
    /// </remarks>
    private void PublishView(bool imageSizeChanged = false)
    {
        // Before the properties and events, so that their handlers find selections that fit the image.
        TellToolsTheImageSize();

        // SetCurrentValue leaves the app's bindings in place.
        if (DisplayMode != _view.Mode)
        {
            SetCurrentValue(DisplayModeProperty, _view.Mode);
        }

        if ((float)Zoom != _view.Zoom)
        {
            SetCurrentValue(ZoomProperty, _view.Zoom);
        }

        UpdateCursor();

        // Before the events, so that their handlers find both panels matching.
        ReportViewToFollowers();

        if (imageSizeChanged)
        {
            ImageSizeChanged?.Invoke(this, EventArgs.Empty);
        }

        Rect paintRect = PaintRect;

        if (_reportedPaintRect != paintRect)
        {
            _reportedPaintRect = paintRect;
            PaintRectChanged?.Invoke(this, EventArgs.Empty);
        }
    }


    private SizeF AlignmentOffset(DisplayPixelAlign align) =>
        align == DisplayPixelAlign.Centre && _view.AnythingToDisplay ? _view.SizeOfHalfDisplayPixel : SizeF.Empty;


    private PointF ToPhysical(Point point) =>
        new((float)(point.X * _renderScaling), (float)(point.Y * _renderScaling));


    private Rect ToPanel(RectangleF physical) => new(
        physical.X / _renderScaling,
        physical.Y / _renderScaling,
        physical.Width / _renderScaling,
        physical.Height / _renderScaling);


    /// <summary>
    /// The pixels of a locked <see cref="PixelFormats.Bgra8888"/> bitmap.
    /// </summary>
    private sealed class FramebufferSource(ILockedFramebuffer frame) : IImageSource
    {
        public int Width => frame.Size.Width;

        public int Height => frame.Size.Height;

        public int Stride => frame.RowBytes;

        public IntPtr Scan0 => frame.Address;

        public PixelFormat PixelFormat => PixelFormat.Bgra32;
    }
}
