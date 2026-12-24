using System.Drawing;
using Avalonia;
using Avalonia.Input;
using Avalonia.VisualTree;
using Point = Avalonia.Point;

namespace CDS.ImageDisplay.Display;

/// <content>
/// Zooming and panning by hand, locking the view, and following another panel's view.
/// </content>
public partial class BitmapDisplayPanel
{
    // The zoom for one notch of a mouse wheel, as in the WinForms panel.
    private const double WheelZoomPerNotch = 1.24;

    // Enough notches to go from one zoom limit to the other. More would overflow the zoom factor.
    private const double MaxWheelNotches = 50;


    /// <summary>
    /// Defines the <see cref="IsViewLocked"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsViewLockedProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, bool>(nameof(IsViewLocked));


    /// <summary>
    /// Defines the <see cref="ViewSource"/> property.
    /// </summary>
    public static readonly StyledProperty<BitmapDisplayPanel?> ViewSourceProperty =
        AvaloniaProperty.Register<BitmapDisplayPanel, BitmapDisplayPanel?>(
            nameof(ViewSource),
            coerce: CoerceViewSource);


    // The zoom reached by gestures, before the snap to 1. Without it, a slow gesture could never
    // leave 1, because each small step would snap back. Null when the view's zoom was not set by a
    // gesture; otherwise the view is in Free mode and shows this zoom, snapped.
    private double? _unsnappedZoom;

    // The pointer that is panning the view, and where it last was on the panel.
    private IPointer? _dragPointer;
    private Point _dragPosition;

    // ViewSource while this panel is in a visual tree, otherwise null. The source holds a reference
    // to this panel through its event, so staying subscribed would keep a discarded panel alive.
    private BitmapDisplayPanel? _followedPanel;

    // The view when ViewChanged was last raised.
    private (float Zoom, PointF DisplayCentre, PointF ImageCentre) _reportedView;


    /// <summary>
    /// Raised for followers when the zoom or either target centre has changed. Unlike
    /// <see cref="PaintRectChanged"/>, this includes a pan too small to move the image at a zoom of 1.
    /// </summary>
    private event EventHandler? ViewChanged;


    /// <summary>
    /// Whether the mouse wheel, trackpad and dragging are prevented from changing the view. The
    /// default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// The view can still be changed in code, and still follows <see cref="ViewSource"/>.
    /// </remarks>
    public bool IsViewLocked
    {
        get => GetValue(IsViewLockedProperty);
        set => SetValue(IsViewLockedProperty, value);
    }


    /// <summary>
    /// Another panel whose zoom and pan this one follows, or <see langword="null"/> (the default)
    /// to follow none. Setting it to <see langword="null"/> leaves the view as it is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The view is copied at once, whenever the source's view changes, and when this panel is
    /// resized or its image changes size. If that changes this panel's view, its
    /// <see cref="DisplayMode"/> switches to <see cref="BitmapDisplayMode.Free"/>. In between, this
    /// panel can still be zoomed and panned separately, by hand unless <see cref="IsViewLocked"/> is
    /// set, or in code; the next copy replaces that.
    /// </para>
    /// <para>
    /// The zoom and the image's distance from the top-left corner of the panel are copied, both in
    /// physical screen pixels. Panels of the same size therefore show the same part of the image. A
    /// larger panel shows more of it to the right and below, so an image centred in the source is not
    /// centred there. On screens of different scales the image covers the same number of screen
    /// pixels, so it looks smaller on the screen with the higher scale.
    /// </para>
    /// <para>
    /// Nothing is copied while either panel has no image, or while this panel is not in a window; it
    /// matches again afterwards.
    /// </para>
    /// <para>
    /// Following is meant to be one-way. Panels that follow each other in a loop are not supported:
    /// the app does not hang, but a fitted view may be lost when the panels are resized or given
    /// images of another size.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">The value is this panel.</exception>
    public BitmapDisplayPanel? ViewSource
    {
        get => GetValue(ViewSourceProperty);
        set => SetValue(ViewSourceProperty, value);
    }


    /// <summary>
    /// Zooms as a gesture does: about a position on the panel, which keeps the same image point under
    /// it, and without losing steps too small to leave a zoom of 1.
    /// </summary>
    /// <param name="position">The position to zoom about.</param>
    /// <param name="factor">
    /// The number to multiply the zoom by. Ignored unless it is finite and above zero.
    /// </param>
    /// <returns>
    /// <see langword="false"/> if there was nothing to do: no image, an unusable factor, or a zoom
    /// already at its limit.
    /// </returns>
    internal bool ZoomAbout(Point position, double factor)
    {
        if (!_view.AnythingToDisplay || !double.IsFinite(factor) || factor <= 0)
        {
            return false;
        }

        double previous = _unsnappedZoom ?? _view.Zoom;
        double target = Math.Clamp(previous * factor, ZoomLimits.MinZoom, ZoomLimits.MaxZoom);

        if (target == previous)
        {
            return false;
        }

        LeaveCentredMode();
        _unsnappedZoom = target;
        float zoom = VirtualDisplay.LimitZoom((float)target);

        if (zoom != _view.Zoom)
        {
            // Worked out from the target centres, not PaintRect, which is rounded at a zoom of 1:
            // zooming through 1 repeatedly would make the image drift.
            PointF displayPoint = ToPhysical(position);
            PointF displayCentre = _view.TargetDisplayCentre;
            PointF imageCentre = _view.TargetImageCentre;

            var imagePoint = new PointF(
                imageCentre.X + ((displayPoint.X - displayCentre.X) / _view.Zoom),
                imageCentre.Y + ((displayPoint.Y - displayCentre.Y) / _view.Zoom));

            SetFreeView(zoom, displayPoint, imagePoint);
        }

        PublishView();
        return true;
    }


    /// <inheritdoc/>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        double notches = Math.Clamp(e.Delta.Y, -MaxWheelNotches, MaxWheelNotches);

        if (!IsViewLocked && ZoomAbout(e.GetPosition(this), Math.Pow(WheelZoomPerNotch, notches)))
        {
            e.Handled = true;
        }
    }


    /// <inheritdoc/>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        if (_dragPointer is null
            && !IsViewLocked
            && _view.AnythingToDisplay
            && e.GetCurrentPoint(this).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
        {
            _dragPointer = e.Pointer;
            _dragPosition = e.GetPosition(this);
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }


    /// <inheritdoc/>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        if (e.Pointer != _dragPointer)
        {
            return;
        }

        // Releasing the left button while another is held is reported as a move, not a release.
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            EndDrag();
            return;
        }

        // Relative to the last position, not to the start of the drag, because the view may also
        // change in other ways during a drag, such as by the wheel.
        Point position = e.GetPosition(this);
        Pan(position - _dragPosition);
        _dragPosition = position;
        e.Handled = true;
    }


    /// <inheritdoc/>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        if (e.Pointer == _dragPointer)
        {
            EndDrag();
            e.Handled = true;
        }
    }


    /// <inheritdoc/>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);

        if (e.Pointer == _dragPointer)
        {
            _dragPointer = null;
        }
    }


    private static BitmapDisplayPanel? CoerceViewSource(AvaloniaObject panel, BitmapDisplayPanel? value) =>
        ReferenceEquals(panel, value)
            ? throw new ArgumentException("A panel cannot follow itself.", nameof(value))
            : value;


    private void OnTouchPadMagnify(PointerDeltaEventArgs e)
    {
        // On macOS each event has the change in magnification since the last one, positive to
        // enlarge, in both X and Y.
        if (!IsViewLocked && ZoomAbout(e.GetPosition(this), 1 + e.Delta.X))
        {
            e.Handled = true;
        }
    }


    /// <summary>
    /// Moves the image by a distance on the panel.
    /// </summary>
    private void Pan(Vector distance)
    {
        if (!_view.AnythingToDisplay || distance == default)
        {
            return;
        }

        LeaveCentredMode();
        PointF centre = _view.TargetDisplayCentre;

        _view.TargetDisplayCentre = new PointF(
            (float)(centre.X + (distance.X * _renderScaling)),
            (float)(centre.Y + (distance.Y * _renderScaling)));

        PublishView();
    }


    private void EndDrag()
    {
        IPointer? pointer = _dragPointer;
        _dragPointer = null;
        pointer?.Capture(null);
    }


    /// <summary>
    /// Switches the view to <see cref="BitmapDisplayMode.Free"/>, remembering a centred mode so that
    /// it can return when an image of another size arrives.
    /// </summary>
    private void LeaveCentredMode()
    {
        if (_view.Mode != BitmapDisplayMode.Free)
        {
            _modeToRestore = _view.Mode;
            _view.Mode = BitmapDisplayMode.Free;
        }
    }


    /// <summary>
    /// Sets the whole view, which must be in <see cref="BitmapDisplayMode.Free"/> mode.
    /// </summary>
    private void SetFreeView(float zoom, PointF displayCentre, PointF imageCentre)
    {
        _view.Zoom = zoom;
        _view.TargetDisplayCentre = displayCentre;
        _view.TargetImageCentre = imageCentre;
    }


    /// <summary>
    /// Starts following a panel instead of the current one, or stops if it is null.
    /// </summary>
    private void Follow(BitmapDisplayPanel? source)
    {
        if (_followedPanel == source)
        {
            return;
        }

        if (_followedPanel is not null)
        {
            _followedPanel.ViewChanged -= OnFollowedViewChanged;
        }

        _followedPanel = source;

        if (source is not null)
        {
            source.ViewChanged += OnFollowedViewChanged;
            CopyFollowedView();
            PublishView();
        }
    }


    private void OnFollowedViewChanged(object? sender, EventArgs e)
    {
        CopyFollowedView();
        PublishView();
    }


    /// <summary>
    /// Copies the view of the followed panel, if there is one. Call <see cref="PublishView"/> after.
    /// </summary>
    private void CopyFollowedView()
    {
        // With no image, the source's view says nothing useful, and a view given to this panel would
        // be lost when its image arrives.
        if (_followedPanel?._view is not { AnythingToDisplay: true } source || !_view.AnythingToDisplay)
        {
            return;
        }

        // Not only to save time: a panel that already matches must not be switched out of a centred
        // mode.
        if (CurrentView(source) == CurrentView(_view))
        {
            return;
        }

        LeaveCentredMode();
        _unsnappedZoom = null;
        SetFreeView(source.Zoom, source.TargetDisplayCentre, source.TargetImageCentre);
    }


    private void ReportViewToFollowers()
    {
        var view = CurrentView(_view);

        // Also what stops panels that follow each other from looping for ever, although that is not
        // otherwise supported: the second time round, nothing has changed.
        if (_reportedView != view)
        {
            _reportedView = view;
            ViewChanged?.Invoke(this, EventArgs.Empty);
        }
    }


    private static (float Zoom, PointF DisplayCentre, PointF ImageCentre) CurrentView(VirtualDisplay view) =>
        (view.Zoom, view.TargetDisplayCentre, view.TargetImageCentre);
}
