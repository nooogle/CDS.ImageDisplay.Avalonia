using Avalonia;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;
using Point = Avalonia.Point;
using PointF = System.Drawing.PointF;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// Numbered points on the image of a <see cref="BitmapDisplayPanel"/>. They are drawn in every
/// <see cref="BitmapDisplayPanel.MouseMode"/>, and the user can change them in <see cref="ImageMouseMode.Points"/>.
/// </summary>
/// <remarks>
/// The user adds a point by clicking on the image, moves one by dragging it, and removes one with the right button.
/// Escape cancels a drag, which includes adding a point. The numbers start at 1 and follow the order of
/// <see cref="Points"/>.
/// </remarks>
public sealed class PointsTool : SelectionTool
{
    /// <summary>
    /// Defines the <see cref="Points"/> property.
    /// </summary>
    public static readonly DirectProperty<PointsTool, IReadOnlyList<PointF>> PointsProperty =
        AvaloniaProperty.RegisterDirect<PointsTool, IReadOnlyList<PointF>>(
            nameof(Points),
            tool => tool.Points,
            (tool, points) => tool.Points = points,
            unsetValue: [],
            defaultBindingMode: BindingMode.TwoWay);


    // Replaced, never changed, so a list already handed out stays as it was.
    private IReadOnlyList<PointF> _points = [];

    // The numbers drawn so far, in _numberColor. Laying out text is slow, so each is kept until the colour changes.
    private readonly Dictionary<int, MarkerNumber> _numbers = [];
    private Color _numberColor;


    internal PointsTool(Action requestRepaint)
        : base(requestRepaint)
    {
    }


    /// <summary>
    /// Raised while the user is adding or moving a point, with the points as they would be if the drag ended now.
    /// <see cref="Points"/> keeps its old value until then. For a new point it is first raised as the button goes
    /// down.
    /// </summary>
    /// <remarks>
    /// <para>
    /// If the user or the system interrupts the drag, for example with the Escape key, this is raised once more,
    /// with the old points. It is not when the app does so, by changing the points, <see cref="SelectionTool.IsLocked"/>,
    /// <see cref="SelectionTool.IsVisible"/>, the panel's <see cref="BitmapDisplayPanel.MouseMode"/> or the size of
    /// the image. An interrupted drag never raises <see cref="PointsChanged"/>.
    /// </para>
    /// <para>
    /// A handler may change anything. Setting <see cref="Points"/> ends the drag, so to adjust what the user has
    /// done, do that in <see cref="PointsChanged"/>.
    /// </para>
    /// </remarks>
    public event EventHandler<PointsEventArgs>? PointsDragging;


    /// <summary>
    /// Raised when the user has added, moved or removed a point. It is not raised for a change made in code.
    /// </summary>
    public event EventHandler<PointsEventArgs>? PointsChanged;


    /// <summary>
    /// The points in image coordinates, measured from the top-left corner of the top-left pixel, so the centre of
    /// that pixel is (0.5, 0.5). Empty by default, and never <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The list is copied when it is set, so changing it afterwards has no effect. The list returned never changes:
    /// each change of the points replaces it.
    /// </para>
    /// <para>
    /// Setting it cancels a drag in progress, even if the points are the ones it has. Setting the same points in the
    /// same order is otherwise not a change: the property keeps the list it has, and raises no notification.
    /// </para>
    /// <para>
    /// The user can only put points on the image, at 0 ≤ x &lt; width and 0 ≤ y &lt; height. Others, set in code or
    /// left outside by a smaller image, are kept as they are, but are neither drawn nor within the user's reach
    /// until an image that includes them arrives.
    /// </para>
    /// <para>
    /// A point that the user adds or moves goes to the centre of a pixel, such as (20.5, 30.5). Points set from code
    /// stay exactly where they are.
    /// </para>
    /// <para>
    /// Positions are those of the panel's mapping methods, so
    /// <see cref="BitmapDisplayPanel.MapImageToDisplayScaleFactor"/> applies to them. When that is not 1, a point
    /// can be slightly past the image that the positions refer to, so check it before reading a pixel there.
    /// </para>
    /// <para>
    /// The source of a two-way binding receives the copy, so its type must be <see cref="IReadOnlyList{T}"/>.
    /// </para>
    /// <para>
    /// The panel's <see cref="BitmapDisplayPanel.PointsTool"/> is read-only, so XAML cannot bind this to a view model.
    /// Bind it in code:
    /// <code>panel.PointsTool.Bind(PointsTool.PointsProperty, new Binding("Points") { Source = viewModel });</code>
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A coordinate is not a finite number.</exception>
    /// <exception cref="InvalidOperationException">Used from a thread other than the UI thread.</exception>
    public IReadOnlyList<PointF> Points
    {
        get
        {
            // Avalonia checks this for its other properties, but not for one that has its own field.
            VerifyAccess();
            return _points;
        }

        set
        {
            VerifyAccess();
            ArgumentNullException.ThrowIfNull(value);
            PointF[] points = [.. value];

            if (!points.All(IsFinite))
            {
                throw new ArgumentException("The coordinates of points must be finite numbers.", nameof(value));
            }

            CancelDrag(notify: false);

            if (!points.SequenceEqual(_points))
            {
                SetAndRaise(PointsProperty, ref _points, Array.AsReadOnly(points));
                RequestRepaint();
            }
        }
    }


    /// <inheritdoc/>
    public override void Clear() => Points = [];


    /// <inheritdoc/>
    internal override bool HandleRightPress(Point position, OverlayMapping mapping)
    {
        if (!CanEdit || IndexAt(position, mapping) is not { } index) { return false; }

        ChangeByUser(PointsWith(new HeldPoint(index, null)), index);
        return true;
    }


    /// <inheritdoc/>
    internal override void Draw(DrawingContext context, OverlayMapping mapping, Avalonia.Size panelSize)
    {
        IReadOnlyList<PointF> shown = CurrentDrag is SelectionDrag<HeldPoint> drag ? PointsWith(drag.Current) : _points;

        if (_numberColor != LineColor)
        {
            _numbers.Clear();
            _numberColor = LineColor;
        }

        for (int index = 0; index < shown.Count; index++)
        {
            if (!IsOnImage(shown[index])) { continue; }

            Point centre = mapping.Map(shown[index]);
            int number = index + 1;

            // There may be thousands of points, most of them out of view when zoomed in.
            if (!SelectionDrawing.IsMarkerInView(centre, number, panelSize)) { continue; }

            if (!_numbers.TryGetValue(number, out MarkerNumber? text))
            {
                text = new MarkerNumber(number, LineColor);
                _numbers.Add(number, text);
            }

            SelectionDrawing.DrawMarker(context, mapping, centre, text, LineColor);
        }
    }


    /// <inheritdoc/>
    private protected override StandardCursorType? CursorForPress(Point position, OverlayMapping mapping) =>
        !IsOnImage(mapping.MapBack(position)) ? null
            : IndexAt(position, mapping) is null ? StandardCursorType.Cross
            : StandardCursorType.SizeAll;


    /// <inheritdoc/>
    private protected override SelectionDrag? CreateDrag(Point position, OverlayMapping mapping)
    {
        PointF start = mapping.MapBack(position);

        // Beside the image, the press is for the view.
        if (!IsOnImage(start)) { return null; }

        int? grabbed = IndexAt(position, mapping);
        int index = grabbed ?? _points.Count;
        PointF from = grabbed is null ? start : _points[index];
        var original = new HeldPoint(index, grabbed is null ? null : from);

        return new SelectionDrag<HeldPoint>(
            position,
            grabbed is null ? StandardCursorType.Cross : StandardCursorType.SizeAll,
            original,
            clicked: original,
            follow: pointer => new HeldPoint(
                index, PixelCentre(new PointF(from.X + (pointer.X - start.X), from.Y + (pointer.Y - start.Y)))),
            report: held => PointsDragging?.Invoke(this, new PointsEventArgs(PointsWith(held), index)),
            commit: held => ChangeByUser(PointsWith(held), index))
        {
            // The press itself adds a point, so there is no click to tell from a drag.
            IsMoving = grabbed is null,
        };
    }


    /// <inheritdoc/>
    private protected override void FitSelectionToImage()
    {
        // Points outside the image are kept, for when a larger one arrives.
    }


    private void ChangeByUser(IReadOnlyList<PointF> points, int index)
    {
        Points = points;

        // Read back, because a binding or a handler of the property's change may have replaced them.
        PointsChanged?.Invoke(this, new PointsEventArgs(_points, index));
    }


    /// <summary>
    /// The points with one of them moved, added or removed.
    /// </summary>
    private IReadOnlyList<PointF> PointsWith(HeldPoint held)
    {
        List<PointF> points = [.. _points];

        if (held.Index < points.Count) { points.RemoveAt(held.Index); }

        if (held.Position is { } position) { points.Insert(held.Index, position); }

        return points.AsReadOnly();
    }


    /// <summary>
    /// The index of the point that a press at a position on the panel would take hold of, or null for none.
    /// </summary>
    private int? IndexAt(Point position, OverlayMapping mapping)
    {
        if (!IsOnImage(mapping.MapBack(position))) { return null; }

        int? nearest = null;
        double nearestDistance = GrabDistance;

        for (int index = 0; index < _points.Count; index++)
        {
            if (!IsOnImage(_points[index])) { continue; }

            double distance = Point.Distance(mapping.Map(_points[index]), position);

            // Of points equally near, the last wins, because it is drawn on top.
            if (distance <= nearestDistance)
            {
                nearest = index;
                nearestDistance = distance;
            }
        }

        return nearest;
    }


    /// <summary>
    /// One point during a drag.
    /// </summary>
    /// <param name="Index">Its place in the list. That of a new point is the end.</param>
    /// <param name="Position">Where it is on the image, or null if it is not in the list.</param>
    private readonly record struct HeldPoint(int Index, PointF? Position);
}
