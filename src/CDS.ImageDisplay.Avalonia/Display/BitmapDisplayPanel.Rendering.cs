using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;

namespace CDS.ImageDisplay.Display;

/// <content>
/// Drawing the background, the image, the hatch shown while there is no image, the overlays, the selection
/// and the paint hooks.
/// </content>
public partial class BitmapDisplayPanel
{
    // The distance between hatch lines along each edge, in device-independent units.
    private const double HatchSpacing = 8;

    private static readonly IImmutableSolidColorBrush s_hatchFill = new ImmutableSolidColorBrush(Color.FromRgb(48, 48, 48));
    private static readonly IPen s_hatchPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(88, 88, 88)));

    // Whether this thread is inside the Render of any panel. Shared by all panels, because Avalonia throws if
    // any control in a window is invalidated while the window is rendering.
    [ThreadStatic]
    private static bool s_isRendering;


    /// <summary>
    /// Raised during each repaint, after the background and before the image, or before the hatch
    /// shown while there is no image.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Raised on the UI thread. Draw with <see cref="PanelPaintEventArgs.Context"/>, which is in
    /// device-independent panel units, is clipped to the panel and is valid only during the event.
    /// <c>MapImageToDisplay</c> gives the panel position of a position in the image.
    /// </para>
    /// <para>
    /// Call <see cref="Visual.InvalidateVisual"/> to ask for a repaint, for example when what the
    /// handler draws has changed. Do not call it from inside a handler, nor change anything that
    /// repaints the panel, such as the zoom or the image: Avalonia throws if a control is invalidated
    /// while it is rendering. Post the change to the dispatcher instead. <see cref="Overlays"/> and the
    /// selection tools can be changed from a handler: they post their own repaint.
    /// </para>
    /// <para>
    /// An exception thrown by a handler stops the window drawing.
    /// </para>
    /// </remarks>
    public event EventHandler<PanelPaintEventArgs>? PaintUnder;


    /// <summary>
    /// Raised during each repaint, after everything else has been drawn, including the overlays and the
    /// selection.
    /// </summary>
    /// <remarks>
    /// The rules for <see cref="PaintUnder"/> apply.
    /// </remarks>
    public event EventHandler<PanelPaintEventArgs>? PaintOver;


    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (context is null) { throw new ArgumentNullException(nameof(context)); }

        bool wasRendering = s_isRendering;
        s_isRendering = true;

        try
        {
            RenderLayers(context);
        }
        finally
        {
            s_isRendering = wasRendering;
        }
    }


    private void RenderLayers(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);

        // Always filled, even if only with transparency: an area where nothing is drawn receives
        // no pointer input.
        context.FillRectangle(Background ?? Brushes.Transparent, bounds);

        RaisePaintHook(PaintUnder, context, bounds);

        if (_buffer.Bitmap is { } bitmap)
        {
            DrawImage(context, bitmap);
        }
        else
        {
            DrawNoImageHatch(context, bounds);
        }

        DrawOverlays(context, bounds);
        DrawSelection(context, bounds);
        RaisePaintHook(PaintOver, context, bounds);
    }


    private void RaisePaintHook(EventHandler<PanelPaintEventArgs>? hook, DrawingContext context, Rect bounds)
    {
        if (hook is null) { return; }

        // Clipped here too, because an app can turn ClipToBounds off.
        using (context.PushClip(bounds))
        {
            hook(this, new PanelPaintEventArgs(context));
        }
    }


    private void DrawImage(DrawingContext context, WriteableBitmap bitmap)
    {
        bool smooth = SmoothWhenReduced && _view.Zoom < 1;

        var options = new RenderOptions
        {
            BitmapInterpolationMode = smooth ? BitmapInterpolationMode.MediumQuality : BitmapInterpolationMode.None,
        };

        using (context.PushRenderOptions(options))
        {
            context.DrawImage(bitmap, PaintRect);
        }
    }


    /// <summary>
    /// Draws a light grey diagonal cross-hatch on a dark grey fill.
    /// </summary>
    private static void DrawNoImageHatch(DrawingContext context, Rect bounds)
    {
        context.FillRectangle(s_hatchFill, bounds);

        using (context.PushClip(bounds))
        using (context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased }))
        {
            for (double x = -bounds.Height; x < bounds.Width; x += HatchSpacing)
            {
                context.DrawLine(s_hatchPen, new Point(x, 0), new Point(x + bounds.Height, bounds.Height));
                context.DrawLine(s_hatchPen, new Point(x + bounds.Height, 0), new Point(x, bounds.Height));
            }
        }
    }
}
