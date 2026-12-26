using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Selection;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Display;

/// <content>
/// The mouse mode, the selection tools, the pointer events in image coordinates, the keyboard focus, the keys
/// and the cursor.
/// </content>
public partial class BitmapDisplayPanel
{
    /// <summary>
    /// Defines the <see cref="MouseMode"/> property.
    /// </summary>
    public static readonly StyledProperty<ImageMouseMode> MouseModeProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, ImageMouseMode>(
            nameof(MouseMode),
            defaultValue: ImageMouseMode.None,
            validate: Enum.IsDefined);


    // Whether the spacebar is down, wherever the keyboard focus is in the window.
    private bool _isSpaceHeld;

    // Whether Focusable is being worked out from the mode. Otherwise it is being given a value by the app: while
    // that is being set, Avalonia does not yet report that there is one.
    private bool _isModeSettingFocusable;

    // Where the pointer last was on the panel. Null until it has been there.
    private Point? _pointerPosition;

    // The cursor shown for a selection tool, and what gives the app's own back when disposed. Both null while
    // the app's is shown.
    private StandardCursorType? _toolCursor;
    private IDisposable? _toolCursorValue;


    /// <summary>
    /// Raised when a button is pressed over the panel, in every <see cref="MouseMode"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only <see cref="ImageMouseMode.Custom"/> gives the left button to the app. Ignore the event if
    /// <see cref="ImagePointerEventArgs.IsPanning"/> is set, because that drag is for the view.
    /// </para>
    /// <para>
    /// While a button is held, the panel also reports moves outside it. A drag normally ends with
    /// <see cref="ImagePointerReleased"/>, but it can also end without one, for example when
    /// <see cref="MouseMode"/> changes or another control captures the pointer. Handle
    /// <see cref="InputElement.PointerCaptureLost"/> too, to abandon a drag that is still in progress.
    /// It is raised after a normal release as well.
    /// </para>
    /// <para>
    /// Handlers of this and the other pointer events may change anything, including the mode and the
    /// image.
    /// </para>
    /// </remarks>
    public event EventHandler<ImagePointerEventArgs>? ImagePointerPressed;


    /// <summary>
    /// Raised when the pointer moves over the panel, or anywhere while a button pressed on the panel
    /// is held, in every <see cref="MouseMode"/>.
    /// </summary>
    public event EventHandler<ImagePointerEventArgs>? ImagePointerMoved;


    /// <summary>
    /// Raised when a button is released, in every <see cref="MouseMode"/>. A drag can also end without
    /// this: see <see cref="ImagePointerPressed"/>.
    /// </summary>
    public event EventHandler<ImagePointerEventArgs>? ImagePointerReleased;


    /// <summary>
    /// What the left mouse button does. The default is <see cref="ImageMouseMode.None"/>, which pans
    /// the view.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Changing it ends a drag in progress, unless that drag is panning the view.
    /// </para>
    /// <para>
    /// Unless the app sets <see cref="InputElement.Focusable"/>, the panel can take the keyboard focus
    /// in every mode but <see cref="ImageMouseMode.None"/>. It takes it when the left button is pressed
    /// on it, or by the Tab key.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The value is not a defined mode.</exception>
    public ImageMouseMode MouseMode
    {
        get => GetValue(MouseModeProperty);
        set => SetValue(MouseModeProperty, value);
    }


    /// <summary>
    /// The rectangular region of interest, which is drawn while <see cref="MouseMode"/> is
    /// <see cref="ImageMouseMode.Region"/>.
    /// </summary>
    public RegionTool RegionTool { get; }


    /// <summary>
    /// The line selection, which is drawn while <see cref="MouseMode"/> is <see cref="ImageMouseMode.Line"/>.
    /// </summary>
    public LineTool LineTool { get; }


    /// <summary>
    /// The numbered points, which are drawn in every <see cref="MouseMode"/>. The user can change them while it is
    /// <see cref="ImageMouseMode.Points"/>.
    /// </summary>
    public PointsTool PointsTool { get; }


    /// <summary>
    /// The selection tool that <see cref="MouseMode"/> chooses, if any.
    /// </summary>
    private SelectionTool? ActiveTool => MouseMode switch
    {
        ImageMouseMode.Region => RegionTool,
        ImageMouseMode.Line => LineTool,
        ImageMouseMode.Points => PointsTool,
        _ => null,
    };


    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        // Here the spacebar is for panning, so it must not also scroll or click something further out.
        if (IsPanningKey(e) && MouseMode != ImageMouseMode.None)
        {
            e.Handled = true;
        }
        else if (!e.Handled && ActiveTool?.HandleKey(e.Key, e.KeyModifiers) == true)
        {
            e.Handled = true;
        }
    }


    /// <summary>
    /// Whether a key press is the spacebar, alone or with Shift. With another modifier it is a shortcut: Alt+Space
    /// opens the window's menu on Windows, and the key's release may then never arrive.
    /// </summary>
    private static bool IsPanningKey(KeyEventArgs e) =>
        e.Key == Key.Space && (e.KeyModifiers & (KeyModifiers.Alt | KeyModifiers.Control | KeyModifiers.Meta)) == 0;


    private static bool CoerceFocusable(AvaloniaObject sender, bool value)
    {
        var panel = (BitmapDisplayPanel)sender;

        if (panel._isModeSettingFocusable) { return panel.MouseMode != ImageMouseMode.None; }

        // The app is setting its value or taking it away, and Avalonia does not say which until this has returned.
        // Without a value from the app, the mode decides again.
        panel.Dispatcher.Post(panel.LetModeDecideFocusable, DispatcherPriority.Send);
        return value;
    }


    /// <summary>
    /// Works out <see cref="InputElement.Focusable"/> from the mode, unless the app has given it a value.
    /// </summary>
    private void LetModeDecideFocusable()
    {
        // Not IsSet, which is also true once the coercion has replaced the default value.
        if (GetBaseValue(FocusableProperty).HasValue) { return; }

        _isModeSettingFocusable = true;

        try
        {
            CoerceValue(FocusableProperty);
        }
        finally
        {
            _isModeSettingFocusable = false;
        }
    }


    private void OnMouseModePropertyChanged()
    {
        if (_dragKind is DragKind.Tool or DragKind.Custom)
        {
            EndDrag();
        }

        LetModeDecideFocusable();
        RequestOverlayRepaint();
        UpdateCursor();
    }


    /// <summary>
    /// Passes on the size of the image, which each tool ignores unless it has changed.
    /// </summary>
    private void TellToolsTheImageSize()
    {
        // Read afresh for each, because clipping a selection raises its property change, and a handler of that may
        // set another image.
        RegionTool.SetImageSize(MappedImageSize());
        LineTool.SetImageSize(MappedImageSize());
        PointsTool.SetImageSize(MappedImageSize());
    }


    /// <summary>
    /// The size of the image as the mapping methods see it, or empty if there is no image.
    /// </summary>
    private Size MappedImageSize()
    {
        Size size = _view.ImageSize;

        return size.IsEmpty ? size : new Size(Scale(size.Width), Scale(size.Height));

        // At least 1, because rounding a very small image to nothing would remove the selection.
        int Scale(int length) => Math.Max(1, (int)Math.Round(length / (double)_view.MapImageToDisplayScaleFactor));
    }


    private void DrawSelection(DrawingContext context, Rect bounds)
    {
        if (CurrentMapping() is not { } mapping) { return; }

        // Clipped here too, because an app can turn ClipToBounds off.
        using (context.PushClip(bounds))
        {
            // The points are shown in every mode, under the region or line.
            DrawTool(PointsTool);

            if (ActiveTool is { } active && active != PointsTool) { DrawTool(active); }
        }

        void DrawTool(SelectionTool tool)
        {
            if (tool.IsVisible) { tool.Draw(context, mapping, bounds.Size); }
        }
    }


    /// <summary>
    /// Notes where the pointer is and shows the cursor for it.
    /// </summary>
    private void UpdateCursor(PointerEventArgs e)
    {
        _pointerPosition = e.GetPosition(this);
        UpdateCursor();
    }


    /// <summary>
    /// Shows the cursor for what a press of the left button would do, or for the drag in progress. That is the
    /// app's own unless it is up to a selection tool.
    /// </summary>
    private void UpdateCursor()
    {
        StandardCursorType? type = ToolCursor();

        if (_toolCursor == type) { return; }

        // Set first, because a handler of the property's change may come back here.
        _toolCursor = type;
        _toolCursorValue?.Dispose();

        // At this priority it hides the app's value without replacing it, and an app that sets the cursor
        // meanwhile gets that one back.
        _toolCursorValue = type is { } shown
            ? SetValue(CursorProperty, new Cursor(shown), BindingPriority.Animation)
            : null;
    }


    private StandardCursorType? ToolCursor()
    {
        if (_pointerPosition is not { } position || CurrentMapping() is not { } mapping) { return null; }

        if (_dragTool is { IsDragging: true } dragging) { return dragging.CursorAt(position, mapping); }

        return _isSpaceHeld || _dragKind != DragKind.None ? null : ActiveTool?.CursorAt(position, mapping);
    }


    /// <summary>
    /// Starts watching the window for the spacebar, which works wherever the keyboard focus is, and for Escape
    /// during a drag.
    /// </summary>
    private void WatchKeys(TopLevel topLevel)
    {
        topLevel.AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        topLevel.AddHandler(KeyUpEvent, OnWindowKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);

        if (topLevel is WindowBase window)
        {
            window.Deactivated += OnWindowDeactivated;
        }
    }


    /// <summary>
    /// Undoes <see cref="WatchKeys"/>. Otherwise the window would keep a discarded panel alive.
    /// </summary>
    private void StopWatchingKeys(TopLevel topLevel)
    {
        topLevel.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
        topLevel.RemoveHandler(KeyUpEvent, OnWindowKeyUp);

        if (topLevel is WindowBase window)
        {
            window.Deactivated -= OnWindowDeactivated;
        }

        SetSpaceHeld(false);
    }


    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (IsPanningKey(e))
        {
            // Only watched: the key still belongs to whatever has the focus.
            SetSpaceHeld(true);
        }
        else if (e.Key == Key.Escape && !e.Handled && _dragTool is { IsDragging: true })
        {
            // Taken here, before the control with the focus, because the app may not let the panel have that.
            // The key must not also close a dialog.
            e.Handled = true;
            EndDrag(notifyTool: true);
            UpdateCursor();
        }
    }


    private void OnWindowKeyUp(object? sender, KeyEventArgs e)
    {
        // Whatever modifiers are held by now.
        if (e.Key == Key.Space) { SetSpaceHeld(false); }
    }


    // The key may be released while another window is active, which this one never hears of.
    private void OnWindowDeactivated(object? sender, EventArgs e) => SetSpaceHeld(false);


    private void SetSpaceHeld(bool isHeld)
    {
        _isSpaceHeld = isHeld;
        UpdateCursor();
    }


    private void RaiseImagePointerEvent(
        EventHandler<ImagePointerEventArgs>? handler,
        PointerEventArgs e,
        MouseButton button,
        bool isPanning)
    {
        if (handler is null)
        {
            return;
        }

        Point position = e.GetPosition(this);

        handler(this, new ImagePointerEventArgs(MapDisplayToImage(position), IsOverImage(position), button, isPanning, e));
    }


    private bool IsOverImage(Point position)
    {
        // MapImageToDisplayScaleFactor is left out, because the image's size is in its own pixels.
        var pixel = _view.MapDisplayToImage(ToPhysical(position), ignoreScaleFactor: true);

        return _view.AnythingToDisplay
            && pixel.X >= 0 && pixel.X < _view.ImageSize.Width
            && pixel.Y >= 0 && pixel.Y < _view.ImageSize.Height;
    }
}
