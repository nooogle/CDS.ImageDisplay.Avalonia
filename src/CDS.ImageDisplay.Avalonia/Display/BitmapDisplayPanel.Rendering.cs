using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;

namespace CDS.ImageDisplay.Display;

/// <content>
/// Drawing the background, the image, and the hatch shown while there is no image.
/// </content>
public partial class BitmapDisplayPanel
{
    // The distance between hatch lines along each edge, in device-independent units.
    private const double HatchSpacing = 8;

    private static readonly IImmutableSolidColorBrush s_hatchFill = new ImmutableSolidColorBrush(Color.FromRgb(48, 48, 48));
    private static readonly IPen s_hatchPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(88, 88, 88)));


    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (context is null) { throw new ArgumentNullException(nameof(context)); }

        var bounds = new Rect(Bounds.Size);

        // Always filled, even if only with transparency: an area where nothing is drawn receives
        // no pointer input.
        context.FillRectangle(Background ?? Brushes.Transparent, bounds);

        if (_buffer.Bitmap is { } bitmap)
        {
            DrawImage(context, bitmap);
        }
        else
        {
            DrawNoImageHatch(context, bounds);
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
            context.DrawImage(bitmap, GetDrawingRect());
        }
    }


    /// <summary>
    /// The <see cref="PaintRect"/>, moved to the nearest whole physical pixel at a zoom of 1.
    /// </summary>
    /// <remarks>
    /// Centring often leaves the image half a pixel off the screen's grid. Drawn there, its edges
    /// blend with the background and rounding can drop a row or column of the image.
    /// </remarks>
    private Rect GetDrawingRect()
    {
        System.Drawing.RectangleF rect = _view.PaintRect;

        if (_view.Zoom == 1)
        {
            rect.X = MathF.Floor(rect.X + 0.5f);
            rect.Y = MathF.Floor(rect.Y + 0.5f);
        }

        return ToPanel(rect);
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
