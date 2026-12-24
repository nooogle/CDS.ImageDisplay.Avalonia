using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CDS.ImageDisplay.Overlays;
using Bitmap = Avalonia.Media.Imaging.Bitmap;
using PointF = System.Drawing.PointF;

namespace CDS.ImageDisplay.Display;

/// <content>
/// Drawing the overlays, on the panel or on a copy of the image, and repainting when they change.
/// </content>
public partial class BitmapDisplayPanel
{
    // 1 while a repaint posted by RequestOverlayRepaint has not yet run. Any thread.
    private int _isOverlayRepaintPosted;


    /// <summary>
    /// The shapes and text drawn over the image. This property and everything on it can be used from any thread.
    /// </summary>
    public OverlayManager Overlays { get; }


    /// <summary>
    /// Makes a copy of the image at its full size with the overlay shapes drawn on it, for example to save.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The result is at 96 dpi, one unit to an image pixel. The image has the greyscale palette applied. Zoom,
    /// pan, screen scale and <see cref="SmoothWhenReduced"/> have no effect. Shape positions and sizes are
    /// multiplied by <see cref="MapImageToDisplayScaleFactor"/>, while line widths, crosshairs and text keep
    /// their sizes, which are here in image pixels. <see cref="Background"/>,
    /// <see cref="OverlayManager.TextPanel"/>, the selection and the paint hooks are left out, and so are the
    /// shapes if <see cref="OverlayManager.Enabled"/> is false. <see cref="OverlayManager.Opacity"/> applies.
    /// While a <see cref="OverlayManager.BeginUpdate"/> scope is open, the shapes are those from before it.
    /// </para>
    /// <para>
    /// The image is the one the panel has now. One set from another thread is included only once the panel
    /// has taken it. <see cref="ImageSize"/> and <see cref="ImageSizeChanged"/> do not reflect it until then
    /// either.
    /// </para>
    /// <para>
    /// The result is premultiplied by alpha, so the colour of a partly transparent pixel is kept less
    /// precisely: it can change by one level at half transparency, and by more the more transparent it is.
    /// Opaque pixels are exact.
    /// </para>
    /// <para>
    /// It takes about 0.2 s for a 12,000 × 9,000 image. Call on the UI thread only; the panel need not be in
    /// a window.
    /// </para>
    /// </remarks>
    /// <returns>A new bitmap, which the caller must dispose, or <see langword="null"/> if there is no image.</returns>
    /// <exception cref="InvalidOperationException">Called from a thread other than the UI thread.</exception>
    public Bitmap? RenderImageWithOverlays()
    {
        VerifyAccess();

        if (_buffer.Bitmap is not { } image) { return null; }

        var result = new RenderTargetBitmap(image.PixelSize, new Vector(96, 96));

        try
        {
            using DrawingContext context = result.CreateDrawingContext();
            using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None }))
            {
                context.DrawImage(image, new Rect(result.Size));
            }

            // Subpixel text would leave coloured fringes in the saved image.
            using (context.PushTextOptions(new TextOptions { TextRenderingMode = TextRenderingMode.Antialias }))
            {
                Overlays.DrawShapes(context, new OverlayMapping(default, _view.MapImageToDisplayScaleFactor, 1));
            }
        }
        catch
        {
            result.Dispose();
            throw;
        }

        return result;
    }


    private void DrawOverlays(DrawingContext context, Rect bounds)
    {
        // Clipped here too, because an app can turn ClipToBounds off.
        using (context.PushClip(bounds))
        {
            Overlays.Draw(context, CurrentMapping(), bounds.Width);
        }
    }


    /// <summary>
    /// Where the image is on the panel, or null without an image: nothing can be mapped then, so everything would
    /// be drawn in the corner.
    /// </summary>
    private OverlayMapping? CurrentMapping() =>
        // From the mapping methods, so that what is drawn lands exactly where those say.
        _view.AnythingToDisplay
            ? new OverlayMapping(
                MapImageToDisplay(PointF.Empty, DisplayPixelAlign.TopLeft), MapImageToDisplay(1f), _renderScaling)
            : null;


    /// <summary>
    /// Repaints the panel after the overlays or a selection have changed. Can be called from any thread, and
    /// from a paint hook.
    /// </summary>
    private void RequestOverlayRepaint()
    {
        if (CheckAccess() && !s_isRendering)
        {
            InvalidateVisual();
            return;
        }

        // One posted repaint shows every change made before it runs, so a fast producer cannot build up a
        // queue. Background is below Input, so it cannot hold up the wheel and mouse either.
        if (Interlocked.Exchange(ref _isOverlayRepaintPosted, 1) == 0)
        {
            Dispatcher.Post(RunPostedOverlayRepaint, DispatcherPriority.Background);
        }
    }


    private void RunPostedOverlayRepaint()
    {
        // Cleared first, so that a change made from now on posts again.
        Volatile.Write(ref _isOverlayRepaintPosted, 0);
        InvalidateVisual();
    }
}
