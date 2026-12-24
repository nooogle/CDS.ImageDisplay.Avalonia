using Avalonia.Media;
using Color = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Overlays;

/// <summary>
/// The shapes and text painted over the image of a <see cref="Display.BitmapDisplayPanel"/>, which owns this as
/// its <see cref="Display.BitmapDisplayPanel.Overlays"/>. Shapes are drawn in the order they are added, and kept
/// until cleared, even if the image changes. While there is no image, they are not drawn. The
/// <see cref="TextPanel"/> is drawn after them, with or without an image.
/// </summary>
/// <remarks>
/// <para>
/// Every member can be used from any thread and never waits for the UI thread. From another thread the
/// repaint is posted to the UI thread, and many changes made before it runs cost one repaint.
/// </para>
/// <para>
/// An image set from another thread is shown only when the UI thread is free, so overlays set with it can
/// briefly be drawn over the image before it, on the panel or in
/// <see cref="Display.BitmapDisplayPanel.RenderImageWithOverlays"/>.
/// </para>
/// <para>
/// Do not change overlays from inside another control's <c>Render</c> method, because Avalonia throws an
/// exception. The panel's own paint hooks can change them.
/// </para>
/// <para>
/// Positions and sizes are in image pixels, measured from the top-left corner of the top-left pixel, so the
/// middle of that pixel is (0.5, 0.5). They are multiplied by
/// <see cref="Display.BitmapDisplayPanel.MapImageToDisplayScaleFactor"/>. Line widths, crosshair arms and
/// gaps, and font sizes are in device-independent units, so they do not change with zoom. A shape with a
/// position, size or angle that is not a finite number is accepted but not drawn.
/// </para>
/// <para>
/// To replace one frame's results with the next without the panel ever painting a half-built set, wrap the
/// changes in <see cref="BeginUpdate"/>:
/// <code>
/// using (panel.Overlays.BeginUpdate())
/// {
///     panel.Overlays.Clear();
///     panel.Overlays.AddCircle(centre, 10f);
/// }
/// </code>
/// </para>
/// </remarks>
public sealed class OverlayManager
{
    private const double MinFontSize = 1;
    private const double MaxFontSize = 10_000;

    // Never called while holding Gate.
    private readonly Action _requestRepaint;

    // The shapes are immutable. These three are guarded by Gate.
    private readonly List<OverlayShape> _shapes = [];
    private OverlayShape[]? _frozenShapes; // Set while an update is open, so that painting sees the previous frame.
    private int _updateDepth;

    private volatile bool _enabled = true;
    private double _opacity = 1; // A double cannot be volatile, so use Volatile to read and write it.


    /// <summary>
    /// Creates a manager with no shapes or text.
    /// </summary>
    /// <param name="requestRepaint">
    /// Asks for a repaint after a change. It is called on whichever thread made the change, which may be the
    /// UI thread in the middle of painting.
    /// </param>
    internal OverlayManager(Action requestRepaint)
    {
        _requestRepaint = requestRepaint;
        TextPanel = new OverlayTextPanel(this);
    }


    /// <summary>
    /// True to draw the overlays, false to skip them without clearing them. Defaults to true.
    /// <see cref="BeginUpdate"/> does not delay this.
    /// </summary>
    public bool Enabled
    {
        get => _enabled;

        set
        {
            _enabled = value;
            _requestRepaint();
        }
    }


    /// <summary>
    /// How solid the overlays are, from 0 (invisible) to 1 (as added), for example to see the image behind them.
    /// It applies to the shapes and the <see cref="TextPanel"/>, on top of any transparency in their own colours.
    /// Each part is faded on its own, so a lower shape, or a shape's fill under its outline, shows through.
    /// Defaults to 1. <see cref="BeginUpdate"/> does not delay this.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between 0 and 1.</exception>
    public double Opacity
    {
        get => Volatile.Read(ref _opacity);

        set
        {
            // Written so that NaN is refused too.
            if (value is not (>= 0 and <= 1))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The opacity must be between 0 and 1.");
            }

            Volatile.Write(ref _opacity, value);
            _requestRepaint();
        }
    }


    /// <summary>
    /// The caption box in the panel's top-left corner. Changes to its lines and style are part of a
    /// <see cref="BeginUpdate"/> batch.
    /// </summary>
    public OverlayTextPanel TextPanel { get; }


    /// <summary>Guards the shape list, the text panel and the update state.</summary>
    internal object Gate { get; } = new();


    /// <summary>
    /// Starts a batch of changes: until the returned scope is disposed, the panel keeps painting the
    /// overlays as they were, then swaps in the result and repaints once. Scopes may nest, and those open on
    /// different threads count as nested: the swap happens when all are closed.
    /// </summary>
    /// <returns>A scope that ends the batch when disposed.</returns>
    public IDisposable BeginUpdate()
    {
        lock (Gate)
        {
            if (_updateDepth++ == 0)
            {
                _frozenShapes = [.. _shapes];
                TextPanel.Freeze();
            }
        }

        return new UpdateScope(this);
    }


    /// <summary>
    /// Adds a rectangle.
    /// </summary>
    /// <param name="rect">The rectangle, in image coordinates.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddRectangle(
        RectangleF rect,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        AddShape(new RectangleShape(rect, CreateLines(lineColor, lineWidth, lineStyle), fillColor));
    }


    /// <summary>
    /// Adds a circle.
    /// </summary>
    /// <param name="centre">The centre, in image coordinates.</param>
    /// <param name="radius">The radius, in image pixels.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddCircle(
        PointF centre,
        float radius,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        AddShape(new CircleShape(centre, radius, CreateLines(lineColor, lineWidth, lineStyle), fillColor));
    }


    /// <summary>
    /// Adds an ellipse.
    /// </summary>
    /// <param name="centre">The centre, in image coordinates.</param>
    /// <param name="majorAxis">The major axis length, in image pixels.</param>
    /// <param name="minorAxis">The minor axis length, in image pixels.</param>
    /// <param name="angleDegrees">The clockwise rotation of the major axis, in degrees.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddEllipse(
        PointF centre,
        float majorAxis,
        float minorAxis,
        float angleDegrees = 0f,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        AddShape(new EllipseShape(
            centre, majorAxis, minorAxis, angleDegrees, CreateLines(lineColor, lineWidth, lineStyle), fillColor));
    }


    /// <summary>
    /// Adds a rotated rectangle, using the OpenCV <c>RotatedRect</c> convention.
    /// </summary>
    /// <param name="centre">The centre, in image coordinates.</param>
    /// <param name="width">The width, in image pixels.</param>
    /// <param name="height">The height, in image pixels.</param>
    /// <param name="angleDegrees">The clockwise rotation, in degrees.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddRotatedRectangle(
        PointF centre,
        float width,
        float height,
        float angleDegrees = 0f,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        AddShape(new RotatedRectangleShape(
            centre, width, height, angleDegrees, CreateLines(lineColor, lineWidth, lineStyle), fillColor));
    }


    /// <summary>
    /// Adds a donut (or donut-slice, when <paramref name="sweepAngle"/> is less than 360).
    /// </summary>
    /// <param name="centre">The centre, in image coordinates.</param>
    /// <param name="semiMajorAxis">The semi-major axis of the reference ellipse, in image pixels.</param>
    /// <param name="semiMinorAxis">The semi-minor axis of the reference ellipse, in image pixels.</param>
    /// <param name="thickness">The radial thickness of the ring, in image pixels. Defaults to 10.</param>
    /// <param name="startAngle">The angle the arc starts at, in degrees clockwise from the major axis.</param>
    /// <param name="sweepAngle">The sweep of the arc, in degrees. Defaults to 360 (a full ring).</param>
    /// <param name="majorAxisAngleDegrees">The clockwise rotation of the major axis, in degrees.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddDonut(
        PointF centre,
        float semiMajorAxis,
        float semiMinorAxis,
        float thickness = 10f,
        float startAngle = 0f,
        float sweepAngle = 360f,
        float majorAxisAngleDegrees = 0f,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        AddShape(new DonutShape(
            centre,
            semiMajorAxis,
            semiMinorAxis,
            thickness,
            startAngle,
            sweepAngle,
            majorAxisAngleDegrees,
            CreateLines(lineColor, lineWidth, lineStyle),
            fillColor));
    }


    /// <summary>
    /// Adds a straight line.
    /// </summary>
    /// <param name="start">The start point, in image coordinates.</param>
    /// <param name="end">The end point, in image coordinates.</param>
    /// <param name="lineColor">The line colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The line width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="lineStyle">The line dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddLine(
        PointF start,
        PointF end,
        Color? lineColor = null,
        float lineWidth = 1f,
        DashStyle lineStyle = DashStyle.Solid)
    {
        AddShape(new LineShape(start, end, CreateLines(lineColor, lineWidth, lineStyle)));
    }


    /// <summary>
    /// Adds a closed polygon. The points are copied. Fewer than three draw nothing.
    /// </summary>
    /// <param name="points">The vertices, in image coordinates.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="points"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddPolygon(
        IEnumerable<PointF> points,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        if (points is null) { throw new ArgumentNullException(nameof(points)); }

        AddShape(new PolygonShape(
            points as PointF[] ?? [.. points], CreateLines(lineColor, lineWidth, lineStyle), fillColor));
    }


    /// <summary>
    /// Adds a crosshair.
    /// </summary>
    /// <param name="centre">The centre, in image coordinates.</param>
    /// <param name="length">The length of each arm, in device-independent units. Defaults to 10.</param>
    /// <param name="centreGap">The gap between the centre and each arm, in device-independent units. Defaults to 2.</param>
    /// <param name="lineColor">The line colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The line width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="lineStyle">The line dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public void AddCrosshair(
        PointF centre,
        float length = 10f,
        float centreGap = 2f,
        Color? lineColor = null,
        float lineWidth = 1f,
        DashStyle lineStyle = DashStyle.Solid)
    {
        AddShape(new CrosshairShape(centre, length, centreGap, CreateLines(lineColor, lineWidth, lineStyle)));
    }


    /// <summary>
    /// Adds a piece of text at a location on the image. The text does not change size with zoom.
    /// </summary>
    /// <param name="text">The text to display.</param>
    /// <param name="location">The top-left corner of the text, in image coordinates.</param>
    /// <param name="color">The text colour. Defaults to red if not specified.</param>
    /// <param name="fontSize">
    /// The font size, in device-independent units rather than points: from 1 to 10,000. Defaults to 12.
    /// </param>
    /// <param name="fontName">The font name. Defaults to "Arial". A default font replaces one that is not installed.</param>
    /// <param name="fontStyle">The font style. Defaults to <see cref="FontStyle.Regular"/>.</param>
    /// <exception cref="ArgumentNullException">The text or font name is null.</exception>
    /// <exception cref="ArgumentException">The font name is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The font size is not between 1 and 10,000.</exception>
    public void AddText(
        string text,
        PointF location,
        Color? color = null,
        double fontSize = 12,
        string fontName = "Arial",
        FontStyle fontStyle = FontStyle.Regular)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentException.ThrowIfNullOrEmpty(fontName);
        CheckFontSize(fontSize, nameof(fontSize));

        AddShape(new TextShape(text, location, color ?? Color.Red, fontSize, fontName, fontStyle));
    }


    /// <summary>
    /// Removes the shapes and the lines of the <see cref="TextPanel"/>, which keeps its style.
    /// </summary>
    public void Clear()
    {
        lock (Gate)
        {
            _shapes.Clear();
            TextPanel.ClearWithoutNotifying();
        }

        NotifyChanged();
    }


    /// <summary>
    /// Removes the shapes, but not the lines of the <see cref="TextPanel"/>.
    /// </summary>
    public void ClearShapes()
    {
        lock (Gate) { _shapes.Clear(); }
        NotifyChanged();
    }


    /// <summary>
    /// Asks for a repaint, unless an update is open: then the repaint waits for the update to close. Do not
    /// call this while holding <see cref="Gate"/>.
    /// </summary>
    internal void NotifyChanged()
    {
        lock (Gate)
        {
            if (_updateDepth > 0) { return; }
        }

        _requestRepaint();
    }


    /// <summary>
    /// Throws, on the caller's thread, for a font size that the renderer cannot draw.
    /// </summary>
    internal static void CheckFontSize(double fontSize, string parameterName)
    {
        // Written so that NaN is refused too.
        if (fontSize is not (>= MinFontSize and <= MaxFontSize))
        {
            throw new ArgumentOutOfRangeException(
                parameterName, fontSize, $"The font size must be between {MinFontSize} and {MaxFontSize}.");
        }
    }


    /// <summary>
    /// Draws the shapes and then the text panel, unless <see cref="Enabled"/> is false. Call on the UI thread only.
    /// </summary>
    /// <param name="context">What to draw on.</param>
    /// <param name="mapping">Where the image is, or null to leave out the shapes because there is no image.</param>
    /// <param name="panelWidth">The width of the panel, in device-independent units.</param>
    internal void Draw(DrawingContext context, OverlayMapping? mapping, double panelWidth)
    {
        if (!_enabled) { return; }

        // Read together, so that an update that closes while drawing cannot mix old shapes with new text.
        OverlayShape[] shapes;
        TextPanelContent text;
        lock (Gate)
        {
            shapes = GetShapes();
            text = TextPanel.GetContent();
        }

        using (context.PushOpacity(Opacity))
        {
            if (mapping is { } imageMapping) { DrawAll(shapes, context, imageMapping); }
            TextPanel.Draw(context, panelWidth, text);
        }
    }


    /// <summary>
    /// Draws every shape, in the order added, but not the text panel, unless <see cref="Enabled"/> is false. Call on the
    /// UI thread only.
    /// </summary>
    internal void DrawShapes(DrawingContext context, OverlayMapping mapping)
    {
        if (!_enabled) { return; }

        OverlayShape[] shapes;
        lock (Gate) { shapes = GetShapes(); }

        using (context.PushOpacity(Opacity))
        {
            DrawAll(shapes, context, mapping);
        }
    }


    // Call while holding Gate.
    private OverlayShape[] GetShapes() => _frozenShapes ?? [.. _shapes];


    private static void DrawAll(OverlayShape[] shapes, DrawingContext context, OverlayMapping mapping)
    {
        foreach (OverlayShape shape in shapes)
        {
            shape.Draw(context, mapping);
        }
    }


    private void EndUpdate()
    {
        lock (Gate)
        {
            if (--_updateDepth > 0) { return; }

            _frozenShapes = null;
            TextPanel.Unfreeze();
        }

        _requestRepaint();
    }


    private void AddShape(OverlayShape shape)
    {
        lock (Gate) { _shapes.Add(shape); }
        NotifyChanged();
    }


    // The width is checked here, on the caller's thread, because the renderer throws for a bad one, and an
    // exception while rendering stops the window drawing.
    private static LineStyle CreateLines(Color? lineColor, float lineWidth, DashStyle lineStyle)
    {
        if (!float.IsFinite(lineWidth) || lineWidth < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(lineWidth), lineWidth, "The line width must be a finite number that is not negative.");
        }

        return new LineStyle(lineColor ?? Color.Red, lineWidth, lineStyle);
    }


    private sealed class UpdateScope(OverlayManager owner) : IDisposable
    {
        private OverlayManager? _owner = owner;

        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.EndUpdate();
    }
}
