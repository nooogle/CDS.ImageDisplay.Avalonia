using Avalonia;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using Point = Avalonia.Point;
using PointF = System.Drawing.PointF;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// One straight line on the image of a <see cref="BitmapDisplayPanel"/>. It is drawn while the panel's
/// <see cref="BitmapDisplayPanel.MouseMode"/> is <see cref="ImageMouseMode.Line"/>, but can be read and set in
/// any mode.
/// </summary>
/// <remarks>
/// The user draws a line by dragging, moves one end by that end or both by the line between them, and removes it
/// by clicking elsewhere. Escape cancels a drag.
/// </remarks>
public sealed class LineTool : SelectionTool
{
    /// <summary>
    /// Defines the <see cref="Line"/> property.
    /// </summary>
    public static readonly DirectProperty<LineTool, ImageLine?> LineProperty =
        AvaloniaProperty.RegisterDirect<LineTool, ImageLine?>(
            nameof(Line),
            tool => tool.Line,
            (tool, line) => tool.Line = line,
            defaultBindingMode: BindingMode.TwoWay);


    private ImageLine? _line;


    internal LineTool(Action requestRepaint)
        : base(requestRepaint)
    {
    }


    /// <summary>
    /// Raised while the user is changing the line, with the line as it would be if the drag ended now.
    /// <see cref="Line"/> keeps its old value until then.
    /// </summary>
    /// <remarks>
    /// <para>
    /// If the user or the system interrupts the drag, for example with the Escape key, this is raised once more,
    /// with the old line. It is not when the app does so, by changing the line, <see cref="SelectionTool.IsLocked"/>,
    /// <see cref="SelectionTool.IsVisible"/>, the panel's <see cref="BitmapDisplayPanel.MouseMode"/> or the size of
    /// the image. An interrupted drag never raises <see cref="LineChanged"/>.
    /// </para>
    /// <para>
    /// A handler may change anything. Setting <see cref="Line"/> ends the drag, so to adjust what the user has
    /// drawn, do that in <see cref="LineChanged"/>.
    /// </para>
    /// </remarks>
    public event EventHandler<LineEventArgs>? LineDragging;


    /// <summary>
    /// Raised when the user has changed or removed the line. It is not raised for a change made in code, nor
    /// when an image of another size moves the line's ends.
    /// </summary>
    public event EventHandler<LineEventArgs>? LineChanged;


    /// <summary>
    /// The line in image coordinates, or <see langword="null"/> (the default) for none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each end is limited to the image separately, to 0 ≤ x &lt; width and 0 ≤ y &lt; height, both when the line
    /// is set and when an image of another size arrives. While there is no image it is kept as it is, and it is
    /// limited when one arrives.
    /// </para>
    /// <para>
    /// An end that the user draws or moves goes to the centre of a pixel, such as (20.5, 30.5), and a line moved
    /// as a whole goes by whole pixels. A line set from code is not moved to pixel centres, and can have zero length.
    /// </para>
    /// <para>
    /// Setting it cancels a drag in progress, even if the value is the one it has.
    /// </para>
    /// <para>
    /// Positions are those of the panel's mapping methods, so
    /// <see cref="BitmapDisplayPanel.MapImageToDisplayScaleFactor"/> applies to them, and to the size that the
    /// ends are limited to. When that is not 1, an end can be slightly past the image that the positions refer to,
    /// so check it before reading a pixel there.
    /// </para>
    /// <para>
    /// The source of a two-way binding receives the limited line only if that differs from the line the tool
    /// already had. Otherwise the source keeps the value it supplied.
    /// </para>
    /// <para>
    /// The panel's <see cref="BitmapDisplayPanel.LineTool"/> is read-only, so XAML cannot bind this to a view model.
    /// Bind it in code:
    /// <code>panel.LineTool.Bind(LineTool.LineProperty, new Binding("Line") { Source = viewModel });</code>
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentException">A coordinate is not a finite number.</exception>
    /// <exception cref="InvalidOperationException">Used from a thread other than the UI thread.</exception>
    public ImageLine? Line
    {
        get
        {
            // Avalonia checks this for its other properties, but not for one that has its own field.
            VerifyAccess();
            return _line;
        }

        set
        {
            VerifyAccess();

            if (value is { } line && !(IsFinite(line.Start) && IsFinite(line.End)))
            {
                throw new ArgumentException("The ends of a line must be finite numbers.", nameof(value));
            }

            CancelDrag(notify: false);

            if (SetAndRaise(LineProperty, ref _line, LimitToImage(value)))
            {
                RequestRepaint();
            }
        }
    }


    /// <inheritdoc/>
    public override void Clear() => Line = null;


    /// <inheritdoc/>
    internal override void Draw(DrawingContext context, OverlayMapping mapping, Avalonia.Size panelSize)
    {
        ImageLine? shown = CurrentDrag is SelectionDrag<ImageLine?> drag ? drag.Current : _line;

        if (shown is not { } line) { return; }

        SelectionDrawing.DrawLine(context, mapping, line.Start, line.End, LineColor);

        if (CanEdit)
        {
            SelectionDrawing.DrawHandle(context, mapping.Map(line.Start), LineColor);
            SelectionDrawing.DrawHandle(context, mapping.Map(line.End), LineColor);
        }
    }


    /// <inheritdoc/>
    private protected override StandardCursorType? CursorForPress(Point position, OverlayMapping mapping) =>
        CursorFor(GripAt(position, mapping));


    /// <inheritdoc/>
    private protected override SelectionDrag? CreateDrag(Point position, OverlayMapping mapping)
    {
        PointF start = mapping.MapBack(position);
        Grip? grip = GripAt(position, mapping);

        // An end dragged onto the other would leave no line, so the line stays as it last was. Only a click elsewhere
        // removes it.
        ImageLine? last = _line;

        return new SelectionDrag<ImageLine?>(
            position,
            CursorFor(grip),
            original: _line,
            clicked: grip is null ? null : _line,
            follow: _line is { } line && grip is { } held
                ? pointer => last = Move(line, held, pointer.X - start.X, pointer.Y - start.Y) ?? last
                : pointer => CoversImage(start, pointer) ? Between(PixelCentre(start), PixelCentre(pointer)) : _line,
            report: dragged => LineDragging?.Invoke(this, new LineEventArgs(dragged)),
            commit: ChangeByUser);
    }


    /// <inheritdoc/>
    private protected override void FitSelectionToImage() => Line = _line;


    private void ChangeByUser(ImageLine? line)
    {
        Line = line;

        // Read back, because a binding or a handler of the property's change may have replaced it.
        LineChanged?.Invoke(this, new LineEventArgs(_line));
    }


    /// <summary>
    /// What a press at a position on the panel would take hold of, or null for nothing.
    /// </summary>
    private Grip? GripAt(Point position, OverlayMapping mapping)
    {
        if (_line is not { } line) { return null; }

        Point start = mapping.Map(line.Start);
        Point end = mapping.Map(line.End);

        double along = FractionAlong(position, start, end);
        bool isOnLine = Point.Distance(position, start + ((end - start) * along)) <= GrabDistance;

        // The middle third is never an end, so that a short line can still be moved.
        if (isOnLine && along is > 1.0 / 3 and < 2.0 / 3) { return Grip.Whole; }

        bool isAtStart = IsAtEnd(position, start);
        bool isAtEnd = IsAtEnd(position, end);

        if (isAtStart && isAtEnd)
        {
            return Point.Distance(position, end) < Point.Distance(position, start) ? Grip.End : Grip.Start;
        }

        return isAtStart ? Grip.Start
            : isAtEnd ? Grip.End
            : isOnLine ? Grip.Whole
            : null;
    }


    // A square around the end, as in the WinForms control.
    private bool IsAtEnd(Point position, Point end) =>
        Math.Abs(position.X - end.X) <= GrabDistance && Math.Abs(position.Y - end.Y) <= GrabDistance;


    /// <summary>
    /// How far along a line the place on it nearest to a position is, from 0 at the start to 1 at the end.
    /// </summary>
    private static double FractionAlong(Point position, Point start, Point end)
    {
        Vector line = end - start;
        double lengthSquared = line.SquaredLength;
        return lengthSquared > 0 ? Math.Clamp(Vector.Dot(position - start, line) / lengthSquared, 0, 1) : 0;
    }


    private static StandardCursorType CursorFor(Grip? grip) =>
        grip is null ? StandardCursorType.Cross : StandardCursorType.SizeAll;


    /// <summary>
    /// The line with what is held moved by a distance on the image.
    /// </summary>
    private ImageLine? Move(ImageLine line, Grip grip, float distanceX, float distanceY)
    {
        PointF Moved(PointF end) => new(end.X + distanceX, end.Y + distanceY);

        switch (grip)
        {
            case Grip.Start:
                return Between(PixelCentre(Moved(line.Start)), line.End);

            case Grip.End:
                return Between(line.Start, PixelCentre(Moved(line.End)));

            default:
                // The movement is limited and in whole pixels, not the ends, so that the line keeps its length and
                // angle, even if it was set between pixel centres.
                distanceX = LimitMovement(distanceX, line.Start.X, line.End.X, ImageSize.Width);
                distanceY = LimitMovement(distanceY, line.Start.Y, line.End.Y, ImageSize.Height);

                // Each end is still limited, against rounding.
                return new ImageLine(LimitToImage(Moved(line.Start)), LimitToImage(Moved(line.End)));
        }
    }


    /// <summary>
    /// The line between two ends, or none if they are the same place.
    /// </summary>
    private static ImageLine? Between(PointF start, PointF end) => start == end ? null : new ImageLine(start, end);


    /// <summary>
    /// The nearest movement by whole pixels that keeps both ends on the image.
    /// </summary>
    private static float LimitMovement(float distance, float first, float second, int length) => Math.Clamp(
        MathF.Floor(distance + 0.5f),
        MathF.Ceiling(-Math.Min(first, second)),
        MathF.Floor(MathF.BitDecrement(length) - Math.Max(first, second)));


    private ImageLine? LimitToImage(ImageLine? line) =>
        line is { } ends && !ImageSize.IsEmpty ? new ImageLine(LimitToImage(ends.Start), LimitToImage(ends.End)) : line;


    /// <summary>
    /// What a press takes hold of.
    /// </summary>
    private enum Grip
    {
        /// <summary>The start alone.</summary>
        Start,

        /// <summary>The end alone.</summary>
        End,

        /// <summary>Both ends.</summary>
        Whole,
    }
}
