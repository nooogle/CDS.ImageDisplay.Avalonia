using System.Drawing;
using Avalonia;
using Avalonia.Input;
using Avalonia.VisualTree;
using CDS.ImageDisplay.Selection;
using Point = Avalonia.Point;

namespace CDS.ImageDisplay.Display;

/// <content>
/// Zooming and panning by hand, who gets a press of the left button, locking the view, and following
/// another panel's view.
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

    // The drag in progress: what it does, the pointer doing it, which this panel has captured, and
    // where that last was on the panel.
    private DragKind _dragKind;
    private IPointer? _dragPointer;
    private SelectionTool? _dragTool; // Null unless the kind is Tool.
    private Point _dragPosition;

    // The pointer whose left button was pressed for the view, until it is released. Unlike
    // _dragPointer, it is also set when the view cannot move, and stays set if the view is locked
    // during the drag: the app must be told all the way through that the drag is not for it.
    private IPointer? _panningPointer;

    // Whether the right button, still held, has been used by a selection tool, so that its release must not open the
    // context menu.
    private bool _isRightPressUsed;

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
    /// What a drag with the left button does.
    /// </summary>
    private enum DragKind
    {
        /// <summary>No drag is in progress.</summary>
        None,

        /// <summary>It pans the view.</summary>
        Pan,

        /// <summary>It belongs to the active selection tool.</summary>
        Tool,

        /// <summary>It belongs to the app.</summary>
        Custom,
    }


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
        _isRightPressUsed = false; // The release of the last press may have been lost.
        RoutePress(e);
    }


    /// <inheritdoc/>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        // While one button is held, pressing or releasing another is reported as a move.
        switch (UpdateKind(e))
        {
            case PointerUpdateKind.LeftButtonPressed:
            case PointerUpdateKind.MiddleButtonPressed:
            case PointerUpdateKind.RightButtonPressed:
            case PointerUpdateKind.XButton1Pressed:
            case PointerUpdateKind.XButton2Pressed:
                RoutePress(e);
                break;

            case PointerUpdateKind.LeftButtonReleased:
            case PointerUpdateKind.MiddleButtonReleased:
            case PointerUpdateKind.RightButtonReleased:
            case PointerUpdateKind.XButton1Released:
            case PointerUpdateKind.XButton2Released:
                RouteRelease(e);
                break;

            default:
                RouteMove(e);
                break;
        }
    }


    /// <inheritdoc/>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        // Before the base class, which opens the context menu. Handling the press does not prevent that.
        if (_isRightPressUsed)
        {
            _isRightPressUsed = false;
            e.Handled = true;
        }

        base.OnPointerReleased(e);
        RouteRelease(e);
    }


    /// <inheritdoc/>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _isRightPressUsed = false;

        if (e.Pointer == _dragPointer)
        {
            SelectionTool? tool = _dragTool;
            ForgetDrag();
            tool?.CancelDrag(notify: true);
            UpdateCursor();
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


    private PointerUpdateKind UpdateKind(PointerEventArgs e) => e.GetCurrentPoint(this).Properties.PointerUpdateKind;


    private void RoutePress(PointerEventArgs e)
    {
        ReportLostRelease(e);
        MouseButton button = UpdateKind(e).GetMouseButton();

        if (button == MouseButton.Left && _dragPointer is null)
        {
            StartDrag(e);
        }
        else if (e.Pointer == _dragPointer)
        {
            e.Handled = true;
        }
        else if (button == MouseButton.Right && _dragPointer is null)
        {
            OfferRightPress(e);
        }

        UpdateCursor(e);
        RaiseImagePointerEvent(ImagePointerPressed, e, button, isPanning: e.Pointer == _panningPointer);
    }


    private void OfferRightPress(PointerEventArgs e)
    {
        if (CurrentMapping() is not { } mapping || ActiveTool is not { } tool) { return; }

        // Set first, so that it is cleared if a handler of the tool's event makes the panel lose the capture: the
        // release then goes elsewhere.
        _isRightPressUsed = true;

        if (tool.HandleRightPress(e.GetPosition(this), mapping))
        {
            e.Handled = true;
        }
        else
        {
            _isRightPressUsed = false;
        }
    }


    private void RouteMove(PointerEventArgs e)
    {
        ReportLostRelease(e);

        if (e.Pointer == _dragPointer)
        {
            if (_dragKind == DragKind.Pan)
            {
                // Relative to the last position, not to the start of the drag, because the view may
                // also change in other ways during a drag, such as by the wheel.
                Point position = e.GetPosition(this);
                Vector distance = position - _dragPosition;
                _dragPosition = position;
                Pan(distance);
            }
            else if (_dragKind == DragKind.Tool)
            {
                ContinueToolDrag(e);
            }

            e.Handled = true;
        }

        UpdateCursor(e);
        RaiseImagePointerEvent(ImagePointerMoved, e, MouseButton.None, isPanning: e.Pointer == _panningPointer);
    }


    private void RouteRelease(PointerEventArgs e)
    {
        ReportLostRelease(e);
        MouseButton button = UpdateKind(e).GetMouseButton();
        bool isPanning = e.Pointer == _panningPointer;

        if (e.Pointer == _dragPointer)
        {
            e.Handled = true;
        }

        if (button == MouseButton.Left)
        {
            if (e.Pointer == _dragPointer && _dragKind == DragKind.Tool)
            {
                ContinueToolDrag(e); // The pointer may have moved since the last event.
            }

            EndLeftPress(e.Pointer);
        }

        UpdateCursor(e);
        RaiseImagePointerEvent(ImagePointerReleased, e, button, isPanning);
    }


    /// <summary>
    /// Decides who gets a press of the left button, and starts the drag unless it is for a view that
    /// cannot move.
    /// </summary>
    private void StartDrag(PointerEventArgs e)
    {
        DragKind kind = DragKind.Pan;
        SelectionTool? tool = null;

        // The spacebar comes first, so that it pans in every mode.
        if (!_isSpaceHeld)
        {
            if (MouseMode == ImageMouseMode.Custom)
            {
                kind = DragKind.Custom;
            }
            else if (CurrentMapping() is { } mapping && ActiveTool is { } active && active.BeginDrag(e.GetPosition(this), mapping))
            {
                kind = DragKind.Tool;
                tool = active;
            }
        }

        if (kind == DragKind.Pan)
        {
            _panningPointer = e.Pointer;

            if (IsViewLocked || !_view.AnythingToDisplay)
            {
                return;
            }
        }

        _dragKind = kind;
        _dragTool = tool;
        _dragPointer = e.Pointer;
        _dragPosition = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;

        if (_dragKind == DragKind.Tool)
        {
            ContinueToolDrag(e); // The press may already have changed something, such as adding a point.
        }
    }


    /// <summary>
    /// Passes a move to the selection tool, unless its drag must be given up.
    /// </summary>
    private void ContinueToolDrag(PointerEventArgs e)
    {
        SelectionTool? tool = _dragTool;

        if (!CanToolDragGoOn)
        {
            EndDrag(notifyTool: true);
        }
        else if (CurrentMapping() is { } mapping)
        {
            tool?.ContinueDrag(e.GetPosition(this), mapping);
        }

        // The tool cancels its own drag when code changes the selection, for example. That may have been
        // before this event or in a handler of it. Either way the pointer now means nothing until the next press.
        if (_dragTool is { IsDragging: false })
        {
            EndDrag();
        }
    }


    /// <summary>
    /// Whether the user can still see and use the panel. Avalonia keeps sending the pointer's moves to a
    /// panel that is disabled or hidden during a drag.
    /// </summary>
    private bool CanToolDragGoOn => IsEffectivelyEnabled && IsEffectivelyVisible;


    /// <summary>
    /// Ends the left button's drag if the button came up without this panel being told, and raises the
    /// missing event. That can happen when another window opens during the drag.
    /// </summary>
    private void ReportLostRelease(PointerEventArgs e)
    {
        PointerPointProperties properties = e.GetCurrentPoint(this).Properties;

        bool isStillHeld = properties.PointerUpdateKind switch
        {
            PointerUpdateKind.LeftButtonPressed => false, // It must have come up to be pressed again.
            PointerUpdateKind.LeftButtonReleased => true, // This is the release.
            _ => properties.IsLeftButtonPressed,
        };

        bool isPanning = e.Pointer == _panningPointer;

        if (isStillHeld || (!isPanning && e.Pointer != _dragPointer))
        {
            return;
        }

        EndLeftPress(e.Pointer);
        RaiseImagePointerEvent(ImagePointerReleased, e, MouseButton.Left, isPanning);

        // After the event, as in a normal release: an app takes the loss of the capture during a drag
        // to mean that the drag was abandoned.
        if (e.Pointer.Captured == this)
        {
            e.Pointer.Capture(null);
        }
    }


    /// <summary>
    /// Notes that a pointer's left button is up, and finishes a selection tool's drag. Otherwise Avalonia
    /// releases the capture itself, after the event.
    /// </summary>
    private void EndLeftPress(IPointer pointer)
    {
        if (pointer == _panningPointer)
        {
            _panningPointer = null;
        }

        if (pointer != _dragPointer)
        {
            return;
        }

        if (_dragTool is not { } tool)
        {
            ForgetDrag();
        }
        else if (!CanToolDragGoOn)
        {
            EndDrag(notifyTool: true);
        }
        else
        {
            // In this order, so that losing the capture does not cancel the drag, and handlers of the
            // tool's events find it finished.
            ForgetDrag();
            pointer.Capture(null);
            tool.EndDrag();
        }
    }


    private void ForgetDrag()
    {
        _dragKind = DragKind.None;
        _dragPointer = null;
        _dragTool = null;
    }


    /// <summary>
    /// Ends the drag in progress, if there is one, while its button is still held. A selection tool keeps
    /// its old selection.
    /// </summary>
    /// <param name="notifyTool">Whether the tool raises its event for a drag once more, with that selection.</param>
    private void EndDrag(bool notifyTool = false)
    {
        IPointer? pointer = _dragPointer;
        SelectionTool? tool = _dragTool;
        ForgetDrag();
        pointer?.Capture(null);
        tool?.CancelDrag(notifyTool);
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
