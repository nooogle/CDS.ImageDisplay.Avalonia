using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// What the selection tools of a <see cref="BitmapDisplayPanel"/> share: their settings, and the life of a drag.
/// The panel creates its own tools.
/// </summary>
/// <remarks>
/// For the UI thread only: using a tool from another thread throws <see cref="InvalidOperationException"/>.
/// </remarks>
public abstract class SelectionTool : AvaloniaObject
{
    /// <summary>
    /// Defines the <see cref="IsLocked"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsLockedProperty =
        AvaloniaProperty.Register<SelectionTool, bool>(nameof(IsLocked));


    /// <summary>
    /// Defines the <see cref="IsVisible"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsVisibleProperty =
        AvaloniaProperty.Register<SelectionTool, bool>(nameof(IsVisible), defaultValue: true);


    /// <summary>
    /// Defines the <see cref="LineColor"/> property.
    /// </summary>
    public static readonly StyledProperty<Color> LineColorProperty =
        AvaloniaProperty.Register<SelectionTool, Color>(nameof(LineColor), defaultValue: Color.DeepSkyBlue);


    /// <summary>
    /// Defines the <see cref="GrabDistance"/> property.
    /// </summary>
    public static readonly StyledProperty<double> GrabDistanceProperty =
        AvaloniaProperty.Register<SelectionTool, double>(
            nameof(GrabDistance),
            defaultValue: 10,
            validate: distance => distance is >= 0 and <= 100);


    // How far the pointer must move, in device-independent units, before a press is a drag and not a click.
    private const double DragThreshold = 3;

    private readonly Action _requestRepaint;


    /// <param name="requestRepaint">Repaints the panel. It must be safe to call while the panel is rendering.</param>
    private protected SelectionTool(Action requestRepaint) => _requestRepaint = requestRepaint;


    /// <summary>
    /// Whether the user is prevented from changing the selection. It is then drawn without handles. The
    /// default is <see langword="false"/>. The selection can still be set in code.
    /// </summary>
    public bool IsLocked
    {
        get => GetValue(IsLockedProperty);
        set => SetValue(IsLockedProperty, value);
    }


    /// <summary>
    /// Whether the selection is drawn. The default is <see langword="true"/>. The user cannot change a
    /// hidden selection.
    /// </summary>
    public bool IsVisible
    {
        get => GetValue(IsVisibleProperty);
        set => SetValue(IsVisibleProperty, value);
    }


    /// <summary>
    /// The colour of the lines and handles, which always have a black edge. The default is
    /// <see cref="Color.DeepSkyBlue"/>.
    /// </summary>
    public Color LineColor
    {
        get => GetValue(LineColorProperty);
        set => SetValue(LineColorProperty, value);
    }


    /// <summary>
    /// How near the pointer must be to part of the selection to grab it, in device-independent units, from
    /// 0 to 100. The default is 10.
    /// </summary>
    /// <exception cref="ArgumentException">The value is out of range.</exception>
    public double GrabDistance
    {
        get => GetValue(GrabDistanceProperty);
        set => SetValue(GrabDistanceProperty, value);
    }


    /// <summary>
    /// The size of the image as the panel's mapping methods see it, which includes
    /// <see cref="BitmapDisplayPanel.MapImageToDisplayScaleFactor"/>. Empty if there is no image.
    /// </summary>
    internal Size ImageSize { get; private set; }


    /// <summary>
    /// Whether the user can change the selection while the tool is in use.
    /// </summary>
    internal bool CanEdit => IsVisible && !IsLocked && !ImageSize.IsEmpty;


    /// <summary>
    /// Whether a drag is in progress, from the press onwards. It ends without the panel's help if the
    /// selection, the settings or the size of the image change.
    /// </summary>
    internal bool IsDragging => CurrentDrag is not null;


    /// <summary>
    /// The drag in progress, or <see langword="null"/>.
    /// </summary>
    private protected SelectionDrag? CurrentDrag { get; private set; }


    /// <summary>
    /// Removes the selection.
    /// </summary>
    public abstract void Clear();


    /// <summary>
    /// Tells the tool the size of the image, or that there is none. The selection is kept while there is no
    /// image. A change cancels a drag.
    /// </summary>
    internal void SetImageSize(Size size)
    {
        if (ImageSize == size) { return; }

        CancelDrag(notify: false);
        ImageSize = size;

        if (!size.IsEmpty) { FitSelectionToImage(); }
    }


    /// <summary>
    /// Offers the tool a press of the left button. It raises no events.
    /// </summary>
    /// <param name="position">Where the pointer is on the panel.</param>
    /// <param name="mapping">Where the image is.</param>
    /// <returns><see langword="false"/> if the press is not for this tool.</returns>
    internal bool BeginDrag(Avalonia.Point position, OverlayMapping mapping)
    {
        CurrentDrag = CanEdit ? CreateDrag(position, mapping) : null;
        return IsDragging;
    }


    /// <summary>
    /// Follows the pointer, if a drag is in progress.
    /// </summary>
    internal void ContinueDrag(Avalonia.Point position, OverlayMapping mapping)
    {
        if (CurrentDrag is not { } drag) { return; }

        drag.IsMoving |= Avalonia.Point.Distance(drag.Start, position) >= DragThreshold;

        if (drag.IsMoving && drag.Follow(mapping.MapBack(position)))
        {
            RequestRepaint();
            drag.Report(); // Last, because a handler may cancel the drag.
        }
    }


    /// <summary>
    /// Ends the drag, if one is in progress, and keeps its result. The panel must have released the pointer
    /// already, so that handlers find the drag finished.
    /// </summary>
    internal void EndDrag()
    {
        if (CurrentDrag is not { } drag) { return; }

        // Before the selection is set, which would cancel it.
        CurrentDrag = null;

        if (!drag.IsMoving) { drag.Click(); }

        RequestRepaint();
        drag.Commit();
    }


    /// <summary>
    /// Ends the drag, if one is in progress, and keeps the selection from before it.
    /// </summary>
    /// <param name="notify">Whether to raise the event for a drag once more, with that selection.</param>
    internal void CancelDrag(bool notify)
    {
        if (CurrentDrag is not { } drag) { return; }

        CurrentDrag = null;
        RequestRepaint();

        if (drag.Revert() && notify) { drag.Report(); }
    }


    /// <summary>
    /// Offers the tool a key, while the panel has the keyboard focus.
    /// </summary>
    /// <returns>Whether the tool used it.</returns>
    internal virtual bool HandleKey(Key key, KeyModifiers modifiers) => false;


    /// <summary>
    /// Offers the tool a press of the right button, while no drag is in progress.
    /// </summary>
    /// <returns>Whether the tool used it.</returns>
    internal virtual bool HandleRightPress(Avalonia.Point position, OverlayMapping mapping) => false;


    /// <summary>
    /// The cursor that shows what a press would do, or what the drag in progress is doing.
    /// </summary>
    /// <returns><see langword="null"/> for the app's own cursor.</returns>
    internal StandardCursorType? CursorAt(Avalonia.Point position, OverlayMapping mapping) =>
        CurrentDrag?.Cursor ?? (CanEdit ? CursorForPress(position, mapping) : null);


    /// <summary>
    /// Draws the selection. The panel calls this only when it should be seen.
    /// </summary>
    /// <param name="context">What to draw on. It is clipped to the panel.</param>
    /// <param name="mapping">Where the image is.</param>
    /// <param name="panelSize">The size of the panel, in device-independent units.</param>
    internal abstract void Draw(DrawingContext context, OverlayMapping mapping, Avalonia.Size panelSize);


    /// <summary>
    /// Decides what a press of the left button does. Called only while <see cref="CanEdit"/> is true.
    /// </summary>
    /// <returns>The drag, or <see langword="null"/> if the press is not for this tool.</returns>
    private protected abstract SelectionDrag? CreateDrag(Avalonia.Point position, OverlayMapping mapping);


    /// <summary>
    /// The cursor that shows what a press of the left button would do. Called only while <see cref="CanEdit"/> is
    /// true.
    /// </summary>
    /// <returns><see langword="null"/> if the press is not for this tool.</returns>
    private protected abstract StandardCursorType? CursorForPress(Avalonia.Point position, OverlayMapping mapping);


    /// <summary>
    /// Changes the selection as needed for an image of a new size, which <see cref="ImageSize"/> now has.
    /// </summary>
    private protected abstract void FitSelectionToImage();


    /// <summary>
    /// Whether there is a pixel of the image under a position.
    /// </summary>
    private protected bool IsOnImage(PointF position) =>
        position.X >= 0 && position.X < ImageSize.Width && position.Y >= 0 && position.Y < ImageSize.Height;


    /// <summary>
    /// Whether the area between two positions takes in any of the image. A drag that does not is wholly beside it,
    /// so it draws nothing.
    /// </summary>
    private protected bool CoversImage(PointF from, PointF to) =>
        Math.Max(from.X, to.X) > 0 && Math.Min(from.X, to.X) < ImageSize.Width
        && Math.Max(from.Y, to.Y) > 0 && Math.Min(from.Y, to.Y) < ImageSize.Height;


    /// <summary>
    /// The nearest position that is on the image.
    /// </summary>
    private protected PointF LimitToImage(PointF position) => new(
        // The largest is just short of the image's far edge, so that there is always a pixel under it.
        Math.Clamp(position.X, 0, MathF.BitDecrement(ImageSize.Width)),
        Math.Clamp(position.Y, 0, MathF.BitDecrement(ImageSize.Height)));


    /// <summary>
    /// The centre of the pixel under a position, or of the nearest pixel if the position is beside the image.
    /// </summary>
    private protected PointF PixelCentre(PointF position)
    {
        PointF onImage = LimitToImage(position);
        return new PointF(MathF.Floor(onImage.X) + 0.5f, MathF.Floor(onImage.Y) + 0.5f);
    }


    private protected static bool IsFinite(PointF position) => float.IsFinite(position.X) && float.IsFinite(position.Y);


    /// <summary>
    /// Asks for the panel to be repainted. Can be called while it is rendering.
    /// </summary>
    private protected void RequestRepaint() => _requestRepaint();


    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsLockedProperty || change.Property == IsVisibleProperty)
        {
            CancelDrag(notify: false);
        }

        if (change.Property == IsLockedProperty
            || change.Property == IsVisibleProperty
            || change.Property == LineColorProperty)
        {
            RequestRepaint();
        }
    }
}
