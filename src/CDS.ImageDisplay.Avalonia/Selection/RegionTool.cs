using System.Drawing;
using Avalonia;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using Point = Avalonia.Point;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// One rectangular region of interest on the image of a <see cref="BitmapDisplayPanel"/>. It is drawn while
/// the panel's <see cref="BitmapDisplayPanel.MouseMode"/> is <see cref="ImageMouseMode.Region"/>, but can be
/// read and set in any mode.
/// </summary>
/// <remarks>
/// <para>
/// The user draws a region by dragging, moves it by its inside, resizes it by its edges and corners, and removes
/// it by clicking elsewhere. Escape cancels a drag.
/// </para>
/// <para>
/// While the panel has the keyboard focus, the arrow keys move the region by 1 pixel, or by 10 with Ctrl or ⌘.
/// With Shift they resize it, by moving its right or bottom edge.
/// </para>
/// </remarks>
public sealed class RegionTool : SelectionTool
{
    // A shorter side, in device-independent units, has no handle at its middle, to keep handles apart.
    private const double MinSideForMiddleHandle = 32;


    /// <summary>
    /// Defines the <see cref="Region"/> property.
    /// </summary>
    public static readonly DirectProperty<RegionTool, Rectangle?> RegionProperty =
        AvaloniaProperty.RegisterDirect<RegionTool, Rectangle?>(
            nameof(Region),
            tool => tool.Region,
            (tool, region) => tool.Region = region,
            defaultBindingMode: BindingMode.TwoWay);


    private Rectangle? _region;


    internal RegionTool(Action requestRepaint)
        : base(requestRepaint)
    {
    }


    /// <summary>
    /// Raised while the user is changing the region, with the region as it would be if the drag ended now.
    /// <see cref="Region"/> keeps its old value until then.
    /// </summary>
    /// <remarks>
    /// <para>
    /// If the user or the system interrupts the drag, for example with the Escape key, this is raised once more,
    /// with the old region. It is not when the app does so, by changing the region, <see cref="SelectionTool.IsLocked"/>,
    /// <see cref="SelectionTool.IsVisible"/>, the panel's <see cref="BitmapDisplayPanel.MouseMode"/> or the size of
    /// the image. An interrupted drag never raises <see cref="RegionChanged"/>.
    /// </para>
    /// <para>
    /// A handler may change anything. Setting <see cref="Region"/> ends the drag, so to adjust what the user has
    /// drawn, do that in <see cref="RegionChanged"/>.
    /// </para>
    /// </remarks>
    public event EventHandler<RegionEventArgs>? RegionDragging;


    /// <summary>
    /// Raised when the user has changed or removed the region. It is not raised for a change made in code, nor
    /// when an image of another size clips the region.
    /// </summary>
    public event EventHandler<RegionEventArgs>? RegionChanged;


    /// <summary>
    /// The region in whole image pixels, or <see langword="null"/> (the default) for none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is clipped to the image, both when it is set and when an image of another size arrives. If no part of
    /// it is on the image, it becomes <see langword="null"/>. While there is no image it is kept as it is, and it
    /// is clipped when one arrives.
    /// </para>
    /// <para>
    /// Setting it cancels a drag in progress, even if the value is the one it has.
    /// </para>
    /// <para>
    /// Positions are those of the panel's mapping methods, so
    /// <see cref="BitmapDisplayPanel.MapImageToDisplayScaleFactor"/> applies to them, and to the size that the
    /// region is clipped to. When that is not 1, the region can reach slightly past the image that the positions
    /// refer to, so clip it to that image before cropping.
    /// </para>
    /// <para>
    /// The source of a two-way binding receives the clipped region only if that differs from the region the tool
    /// already had. Otherwise the source keeps the value it supplied.
    /// </para>
    /// <para>
    /// The panel's <see cref="BitmapDisplayPanel.RegionTool"/> is read-only, so XAML cannot bind this to a view model.
    /// Bind it in code:
    /// <code>panel.RegionTool.Bind(RegionTool.RegionProperty, new Binding("Region") { Source = viewModel });</code>
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">Used from a thread other than the UI thread.</exception>
    public Rectangle? Region
    {
        get
        {
            // Avalonia checks this for its other properties, but not for one that has its own field.
            VerifyAccess();
            return _region;
        }

        set
        {
            VerifyAccess();
            CancelDrag(notify: false);

            if (SetAndRaise(RegionProperty, ref _region, ClipToImage(value)))
            {
                RequestRepaint();
            }
        }
    }


    /// <inheritdoc/>
    public override void Clear() => Region = null;


    /// <inheritdoc/>
    internal override void Draw(DrawingContext context, OverlayMapping mapping, Avalonia.Size panelSize)
    {
        Rectangle? shown = CurrentDrag is SelectionDrag<Rectangle?> drag ? drag.Current : _region;

        if (shown is not { } region) { return; }

        SelectionDrawing.DrawRectangle(context, mapping, region, LineColor);

        if (CanEdit)
        {
            DrawHandles(context, mapping.Map((RectangleF)region));
        }
    }


    /// <inheritdoc/>
    internal override bool HandleKey(Key key, KeyModifiers modifiers)
    {
        (int X, int Y) direction = key switch
        {
            Key.Left => (-1, 0),
            Key.Right => (1, 0),
            Key.Up => (0, -1),
            Key.Down => (0, 1),
            _ => default,
        };

        if (direction == default || modifiers.HasFlag(KeyModifiers.Alt) || !CanEdit) { return false; }

        // During a drag, even of the first region, the key is used up, so that it does not move the keyboard focus
        // instead.
        if (IsDragging) { return true; }

        if (_region is not { } region) { return false; }

        int step = (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0 ? 10 : 1;
        int x = direction.X * step;
        int y = direction.Y * step;

        Rectangle changed = modifiers.HasFlag(KeyModifiers.Shift)
            ? region with
            {
                Width = Math.Clamp(region.Width + x, 1, ImageSize.Width - region.X),
                Height = Math.Clamp(region.Height + y, 1, ImageSize.Height - region.Y),
            }
            : region with
            {
                X = Math.Clamp(region.X + x, 0, ImageSize.Width - region.Width),
                Y = Math.Clamp(region.Y + y, 0, ImageSize.Height - region.Height),
            };

        if (changed != region) { ChangeByUser(changed); }

        return true;
    }


    /// <inheritdoc/>
    private protected override StandardCursorType? CursorForPress(Point position, OverlayMapping mapping) =>
        CursorFor(GripAt(position, mapping));


    /// <inheritdoc/>
    private protected override SelectionDrag? CreateDrag(Point position, OverlayMapping mapping)
    {
        PointF start = mapping.MapBack(position);
        Grip? grip = GripAt(position, mapping);

        return new SelectionDrag<Rectangle?>(
            position,
            CursorFor(grip),
            original: _region,
            clicked: grip is null ? null : _region,
            follow: _region is { } region && grip is { } held
                ? pointer => MoveEdges(region, held, pointer.X - start.X, pointer.Y - start.Y)
                : pointer => CoversImage(start, pointer) ? Draw(start, pointer) : _region,
            report: dragged => RegionDragging?.Invoke(this, new RegionEventArgs(dragged)),
            commit: ChangeByUser);
    }


    /// <inheritdoc/>
    private protected override void FitSelectionToImage() => Region = _region;


    private void ChangeByUser(Rectangle? region)
    {
        Region = region;

        // Read back, because a binding or a handler of the property's change may have replaced it.
        RegionChanged?.Invoke(this, new RegionEventArgs(_region));
    }


    /// <summary>
    /// What a press at a position on the panel would take hold of, or null for nothing.
    /// </summary>
    private Grip? GripAt(Point position, OverlayMapping mapping)
    {
        if (_region is not { } region) { return null; }

        Rect rect = mapping.Map((RectangleF)region);

        return EdgesAt(position.X, rect.Left, rect.Right) is { } x && EdgesAt(position.Y, rect.Top, rect.Bottom) is { } y
            ? new Grip(x, y)
            : null;
    }


    /// <summary>
    /// Which of a region's two edges across one axis are within reach, or null if the position is too far away.
    /// </summary>
    private Edges? EdgesAt(double position, double low, double high)
    {
        if (position < low - GrabDistance || position > high + GrabDistance) { return null; }

        // At most a third of the side, so that there is always a middle to move a small region by.
        double inwards = Math.Min(GrabDistance, (high - low) / 3);

        return position < low + inwards ? Edges.Low
            : position > high - inwards ? Edges.High
            : Edges.None;
    }


    private static StandardCursorType CursorFor(Grip? grip) => grip switch
    {
        null => StandardCursorType.Cross,
        (Edges.None, Edges.None) => StandardCursorType.SizeAll,
        (_, Edges.None) => StandardCursorType.SizeWestEast,
        (Edges.None, _) => StandardCursorType.SizeNorthSouth,
        (Edges.Low, Edges.Low) => StandardCursorType.TopLeftCorner,
        (Edges.High, Edges.Low) => StandardCursorType.TopRightCorner,
        (Edges.Low, Edges.High) => StandardCursorType.BottomLeftCorner,
        _ => StandardCursorType.BottomRightCorner,
    };


    /// <summary>
    /// The region with the edges that are held moved by a distance on the image, or all of it if none are.
    /// </summary>
    private Rectangle MoveEdges(Rectangle region, Grip grip, float distanceX, float distanceY)
    {
        if (grip == default)
        {
            return region with
            {
                X = ToNearestEdge(region.X + distanceX, ImageSize.Width - region.Width),
                Y = ToNearestEdge(region.Y + distanceY, ImageSize.Height - region.Height),
            };
        }

        (int left, int right) = MoveEdge(grip.X, region.Left, region.Right, distanceX, ImageSize.Width);
        (int top, int bottom) = MoveEdge(grip.Y, region.Top, region.Bottom, distanceY, ImageSize.Height);
        return Rectangle.FromLTRB(left, top, right, bottom);
    }


    /// <summary>
    /// Moves one of two edges, or neither. They change places if it passes the other.
    /// </summary>
    private static (int Low, int High) MoveEdge(Edges held, int low, int high, float distance, int limit)
    {
        switch (held)
        {
            case Edges.Low:
                int movedLow = ToNearestEdge(low + distance, limit);

                // One on top of the other leaves one pixel, on the side that the edge came from.
                return movedLow == high ? (high - 1, high) : (Math.Min(movedLow, high), Math.Max(movedLow, high));

            case Edges.High:
                int movedHigh = ToNearestEdge(high + distance, limit);
                return movedHigh == low ? (low, low + 1) : (Math.Min(movedHigh, low), Math.Max(movedHigh, low));

            default:
                return (low, high);
        }
    }


    /// <summary>
    /// The region between two positions on the image, or beside it.
    /// </summary>
    private Rectangle Draw(PointF from, PointF to)
    {
        (int left, int right) = Span(from.X, to.X, ImageSize.Width);
        (int top, int bottom) = Span(from.Y, to.Y, ImageSize.Height);
        return Rectangle.FromLTRB(left, top, right, bottom);
    }


    /// <summary>
    /// The pixels between two positions along one axis. There is always at least one: if both are nearest to the
    /// same pixel edge, it is the pixel at the second position.
    /// </summary>
    private static (int Low, int High) Span(float from, float to, int limit)
    {
        int start = ToNearestEdge(from, limit);
        int end = ToNearestEdge(to, limit);

        if (start == end)
        {
            int pixel = (int)Math.Clamp(MathF.Floor(to), 0, limit - 1);
            return (pixel, pixel + 1);
        }

        return (Math.Min(start, end), Math.Max(start, end));
    }


    // Limited first, because a position far beside the image can be too large for an int.
    private static int ToNearestEdge(float position, int limit) => (int)MathF.Floor(Math.Clamp(position, 0, limit) + 0.5f);


    private void DrawHandles(DrawingContext context, Rect rect)
    {
        SelectionDrawing.DrawHandle(context, rect.TopLeft, LineColor);
        SelectionDrawing.DrawHandle(context, rect.TopRight, LineColor);
        SelectionDrawing.DrawHandle(context, rect.BottomLeft, LineColor);
        SelectionDrawing.DrawHandle(context, rect.BottomRight, LineColor);

        if (rect.Width >= MinSideForMiddleHandle)
        {
            SelectionDrawing.DrawHandle(context, new Point(rect.Center.X, rect.Top), LineColor);
            SelectionDrawing.DrawHandle(context, new Point(rect.Center.X, rect.Bottom), LineColor);
        }

        if (rect.Height >= MinSideForMiddleHandle)
        {
            SelectionDrawing.DrawHandle(context, new Point(rect.Left, rect.Center.Y), LineColor);
            SelectionDrawing.DrawHandle(context, new Point(rect.Right, rect.Center.Y), LineColor);
        }
    }


    private Rectangle? ClipToImage(Rectangle? region)
    {
        Size image = ImageSize;

        if (region is not { } rect || image.IsEmpty) { return region; }

        // As long, because the far edges of a rectangle meaning "from here to the end" can be beyond int, where
        // Rectangle.Intersect overflows and finds nothing.
        long left = Math.Max(0L, rect.X);
        long top = Math.Max(0L, rect.Y);
        long right = Math.Min(image.Width, (long)rect.X + rect.Width);
        long bottom = Math.Min(image.Height, (long)rect.Y + rect.Height);

        return right > left && bottom > top
            ? new Rectangle((int)left, (int)top, (int)(right - left), (int)(bottom - top))
            : null;
    }


    /// <summary>
    /// Which of the two edges across one axis are held.
    /// </summary>
    private enum Edges
    {
        /// <summary>Neither.</summary>
        None,

        /// <summary>The left or top one.</summary>
        Low,

        /// <summary>The right or bottom one.</summary>
        High,
    }


    /// <summary>
    /// What a press takes hold of: an edge, a corner, or the whole region if no edge is held.
    /// </summary>
    private readonly record struct Grip(Edges X, Edges Y);
}
