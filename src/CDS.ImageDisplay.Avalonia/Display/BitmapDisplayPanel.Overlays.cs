using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using CDS.ImageDisplay.Overlays;
using PointF = System.Drawing.PointF;

namespace CDS.ImageDisplay.Display;

/// <content>
/// Drawing the overlays, and repainting when they change.
/// </content>
public partial class BitmapDisplayPanel
{
    // 1 while a repaint posted by RequestOverlayRepaint has not yet run. Any thread.
    private int _isOverlayRepaintPosted;


    /// <summary>
    /// The shapes and text drawn over the image. This property and everything on it can be used from any thread.
    /// </summary>
    public OverlayManager Overlays { get; }


    private void DrawOverlays(DrawingContext context, Rect bounds)
    {
        // From the mapping methods, so that shapes land exactly where those say. Without an image nothing can be
        // mapped, so every shape would be drawn in the corner.
        OverlayMapping? mapping = _view.AnythingToDisplay
            ? new OverlayMapping(
                MapImageToDisplay(PointF.Empty, DisplayPixelAlign.TopLeft), MapImageToDisplay(1f), _renderScaling)
            : null;

        // Clipped here too, because an app can turn ClipToBounds off.
        using (context.PushClip(bounds))
        {
            Overlays.Draw(context, mapping, bounds.Width);
        }
    }


    /// <summary>
    /// Repaints the panel after the overlays have changed. Can be called from any thread, and from a paint hook.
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
