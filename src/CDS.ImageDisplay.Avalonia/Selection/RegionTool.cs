using System.Drawing;
using Avalonia;
using Avalonia.Data;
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


// Raised once the region can be changed by hand, which it cannot be yet.
#pragma warning disable CS0067
    /// <summary>
    /// Raised while the user is changing the region, with the region as it would be if the drag ended now.
    /// <see cref="Region"/> keeps its old value until then.
    /// </summary>
    public event EventHandler<RegionEventArgs>? RegionDragging;


    /// <summary>
    /// Raised when the user has changed or removed the region. It is not raised for a change made in code, nor
    /// when an image of another size clips the region.
    /// </summary>
    public event EventHandler<RegionEventArgs>? RegionChanged;
#pragma warning restore CS0067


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
    /// Positions are those of the panel's mapping methods, so
    /// <see cref="BitmapDisplayPanel.MapImageToDisplayScaleFactor"/> applies to them, and to the size that the
    /// region is clipped to.
    /// </para>
    /// <para>
    /// The source of a two-way binding receives the clipped region only if that differs from the region the tool
    /// already had. Otherwise the source keeps the value it supplied.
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
        if (_region is not { } region) { return; }

        SelectionDrawing.DrawRectangle(context, mapping, region, LineColor);

        if (CanEdit)
        {
            DrawHandles(context, mapping.Map((RectangleF)region));
        }
    }


    /// <inheritdoc/>
    private protected override void FitSelectionToImage() => Region = _region;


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
}
