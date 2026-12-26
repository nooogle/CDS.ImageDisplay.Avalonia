using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;
using DashStyle = CDS.ImageDisplay.Overlays.DashStyle;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// What the demo draws on the left panel: overlays for each kind of image, the paint hooks, and the circle of the
/// custom mouse mode.
/// </summary>
internal static class DemoOverlays
{
    // The distance between grid lines, in image pixels.
    private const int GridSpacing = 100;

    // How far the shadow is from the image, in device-independent units.
    private const double ShadowOffset = 10;

    private static readonly IImmutableSolidColorBrush s_shadowBrush = new ImmutableSolidColorBrush(Colors.Black, 0.6);
    private static readonly IImmutableSolidColorBrush s_gridBrush = new ImmutableSolidColorBrush(Colors.White, 0.5);
    private static readonly ImmutablePen s_circlePen = new(Brushes.Yellow, 2);


    /// <summary>
    /// Replaces the overlays with one of each shape, in the plain parts of <see cref="DemoImages.CreateTestImage"/>.
    /// Between them they use every dash style.
    /// </summary>
    public static void ShowShapes(OverlayManager overlays)
    {
        using IDisposable update = overlays.BeginUpdate();
        overlays.Clear();

        overlays.AddRectangle(new RectangleF(200, 950, 500, 250), Color.Yellow, 2, Color.FromArgb(64, Color.Yellow));
        AddLabel("Rectangle, solid", 200, 1230);

        overlays.AddCircle(new PointF(1275, 1075), 125, Color.Cyan, 2, lineStyle: DashStyle.Dash);
        AddLabel("Circle, dash", 1150, 1230);

        overlays.AddEllipse(new PointF(2550, 1075), 500, 200, 15, Color.Lime, 2, lineStyle: DashStyle.Dot);
        AddLabel("Ellipse, dot", 2300, 1230);

        overlays.AddRotatedRectangle(new PointF(3150, 1075), 450, 130, 15, Color.Orange, 2, lineStyle: DashStyle.DashDot);
        AddLabel("Rotated rectangle, dash-dot", 2900, 1230);

        overlays.AddLine(new PointF(200, 2700), new PointF(700, 2450), Color.White, 2, DashStyle.DashDotDot);
        AddLabel("Line, dash-dot-dot", 200, 2730);

        overlays.AddDonut(
            new PointF(1400, 2575), 220, 100, thickness: 40, startAngle: 30, sweepAngle: 270,
            lineColor: Color.Yellow, fillColor: Color.FromArgb(96, Color.Magenta));
        AddLabel("Donut slice", 1150, 2730);

        PointF[] points = [new(2300, 2700), new(2400, 2450), new(2600, 2550), new(2750, 2460), new(2700, 2700)];
        overlays.AddPolygon(points, Color.Cyan, 2, Color.FromArgb(64, Color.Cyan));
        AddLabel("Polygon", 2300, 2730);

        overlays.AddCrosshair(new PointF(3050, 2575), 14, 3, Color.Lime, 2);
        AddLabel("Crosshair", 2900, 2730);

        overlays.TextPanel.AddText("Overlays", TextPanelStdMsgTypes.Title);
        overlays.TextPanel.AddText("Shapes follow the image");
        overlays.TextPanel.AddText("Lines and text keep their size");

        void AddLabel(string text, float x, float y) => overlays.AddText(text, new PointF(x, y), Color.White);
    }


    /// <summary>
    /// Replaces the overlays with those for a live frame. Can be called from any thread.
    /// </summary>
    /// <param name="overlays">The overlays of the panel that shows the frame.</param>
    /// <param name="ball">The centre of the ball, from <see cref="DemoImages.DrawLiveFrame"/>.</param>
    /// <param name="number">The frame number, from 0.</param>
    public static void ShowLive(OverlayManager overlays, OpenCvSharp.Point ball, int number)
    {
        using IDisposable update = overlays.BeginUpdate();
        overlays.Clear();
        overlays.AddCircle(ball, DemoImages.BallRadius, Color.Red, 3);
        overlays.AddCrosshair(ball, 14, 3, Color.Red, 2);
        overlays.TextPanel.AddText($"Frame {number}", TextPanelStdMsgTypes.Title);
    }


    /// <summary>
    /// Draws the shadow of the image. A handler for <see cref="BitmapDisplayPanel.PaintUnder"/>.
    /// </summary>
    public static void PaintShadow(object? sender, PanelPaintEventArgs e)
    {
        var panel = (BitmapDisplayPanel)sender!;
        e.Context.FillRectangle(s_shadowBrush, panel.PaintRect.Translate(new Vector(ShadowOffset, ShadowOffset)));
    }


    /// <summary>
    /// Draws a grid over the image. A handler for <see cref="BitmapDisplayPanel.PaintOver"/>.
    /// </summary>
    public static void PaintGrid(object? sender, PanelPaintEventArgs e)
    {
        var panel = (BitmapDisplayPanel)sender!;
        Rect visible = panel.PaintRect.Intersect(new Rect(panel.Bounds.Size));

        // Each line covers the same whole number of physical pixels, or they would differ in width or brightness.
        double scale = TopLevel.GetTopLevel(panel)?.RenderScaling ?? 1;
        double physicalWidth = Math.Max(1, Math.Round(scale));
        double width = physicalWidth / scale;

        using (e.Context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
        {
            for (int x = GridSpacing; x < panel.ImageSize.Width; x += GridSpacing)
            {
                double across = panel.MapImageToDisplay(new PointF(x, 0), DisplayPixelAlign.TopLeft).X;
                e.Context.FillRectangle(s_gridBrush, new Rect(LineStart(across), visible.Top, width, visible.Height));
            }

            for (int y = GridSpacing; y < panel.ImageSize.Height; y += GridSpacing)
            {
                double down = panel.MapImageToDisplay(new PointF(0, y), DisplayPixelAlign.TopLeft).Y;
                e.Context.FillRectangle(s_gridBrush, new Rect(visible.Left, LineStart(down), visible.Width, width));
            }
        }

        // The edge of a line centred as near as possible to a position.
        double LineStart(double centre) => Math.Round((centre * scale) - (physicalWidth / 2)) / scale;
    }


    /// <summary>
    /// Draws a circle over the image. Call it from a handler for <see cref="BitmapDisplayPanel.PaintOver"/>.
    /// </summary>
    /// <param name="panel">The panel being painted.</param>
    /// <param name="context">What to draw on.</param>
    /// <param name="centre">The centre, in image coordinates.</param>
    /// <param name="edge">A place on the edge, in image coordinates.</param>
    public static void DrawCircle(BitmapDisplayPanel panel, DrawingContext context, PointF centre, PointF edge)
    {
        Point middle = panel.MapImageToDisplay(centre, DisplayPixelAlign.TopLeft);
        double radius = Point.Distance(middle, panel.MapImageToDisplay(edge, DisplayPixelAlign.TopLeft));
        context.DrawEllipse(null, s_circlePen, middle, radius, radius);
    }
}
