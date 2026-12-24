using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Selection;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Display;

/// <content>
/// The mouse mode, the selection tools, the pointer events in image coordinates, the keyboard focus and the
/// spacebar.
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


    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        // Here the spacebar is for panning, so it must not also scroll or click something further out.
        if (e.Key == Key.Space && MouseMode != ImageMouseMode.None)
        {
            e.Handled = true;
        }
    }


    private static bool CoerceFocusable(AvaloniaObject panel, bool value) =>
        panel.IsSet(FocusableProperty) ? value : panel.GetValue(MouseModeProperty) != ImageMouseMode.None;


    private void OnMouseModePropertyChanged()
    {
        if (_dragKind is DragKind.Tool or DragKind.Custom)
        {
            EndDrag();
        }

        CoerceValue(FocusableProperty);
        RequestOverlayRepaint();
    }


    /// <summary>
    /// Passes on the size of the image, which each tool ignores unless it has changed.
    /// </summary>
    private void TellToolsTheImageSize() => RegionTool.SetImageSize(MappedImageSize());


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
        if (CurrentMapping() is not { } mapping || MouseMode != ImageMouseMode.Region || !RegionTool.IsVisible)
        {
            return;
        }

        // Clipped here too, because an app can turn ClipToBounds off.
        using (context.PushClip(bounds))
        {
            RegionTool.Draw(context, mapping, bounds.Size);
        }
    }


    /// <summary>
    /// Starts watching the window for the spacebar, which works wherever the keyboard focus is.
    /// </summary>
    private void WatchSpacebar(TopLevel topLevel)
    {
        topLevel.AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        topLevel.AddHandler(KeyUpEvent, OnWindowKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);

        if (topLevel is WindowBase window)
        {
            window.Deactivated += OnWindowDeactivated;
        }
    }


    /// <summary>
    /// Undoes <see cref="WatchSpacebar"/>. Otherwise the window would keep a discarded panel alive.
    /// </summary>
    private void StopWatchingSpacebar(TopLevel topLevel)
    {
        topLevel.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
        topLevel.RemoveHandler(KeyUpEvent, OnWindowKeyUp);

        if (topLevel is WindowBase window)
        {
            window.Deactivated -= OnWindowDeactivated;
        }

        _isSpaceHeld = false;
    }


    // These two only watch: the key still belongs to whatever has the focus.
    private void OnWindowKeyDown(object? sender, KeyEventArgs e) => _isSpaceHeld |= e.Key == Key.Space;


    private void OnWindowKeyUp(object? sender, KeyEventArgs e) => _isSpaceHeld &= e.Key != Key.Space;


    // The key may be released while another window is active, which this one never hears of.
    private void OnWindowDeactivated(object? sender, EventArgs e) => _isSpaceHeld = false;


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
