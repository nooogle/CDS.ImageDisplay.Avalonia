using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;

namespace CDS.ImageDisplay.Tests.Overlays;

/// <summary>
/// Draws overlay shapes on a small black bitmap, without a panel.
/// </summary>
internal static class ShapeCanvas
{
    /// <summary>The width and height of the canvas in physical pixels.</summary>
    public const int Size = 100;

    /// <summary>
    /// Draws <paramref name="shapes"/> on black and returns the pixels, indexed [x, y]. The canvas has
    /// <see cref="OverlayMapping.RenderScaling"/> pixels per unit. Call on the headless UI thread.
    /// </summary>
    public static Color[,] Draw(OverlayMapping mapping, params OverlayShape[] shapes) => Draw(mapping, context =>
    {
        foreach (OverlayShape shape in shapes) { shape.Draw(context, mapping); }
    });

    /// <summary>As the other overload, but calls <paramref name="draw"/> to draw on the canvas.</summary>
    public static Color[,] Draw(OverlayMapping mapping, Action<DrawingContext> draw)
    {
        double dpi = 96 * mapping.RenderScaling;
        using var bitmap = new RenderTargetBitmap(new PixelSize(Size, Size), new Vector(dpi, dpi));

        using (DrawingContext context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.Black, new Rect(bitmap.Size));
            draw(context);
        }

        return ReadPixels(bitmap);
    }

    private static Color[,] ReadPixels(RenderTargetBitmap bitmap)
    {
        // Every pixel is opaque, so premultiplied and plain colours are the same.
        const int stride = Size * 4;
        var bytes = new byte[stride * Size];
        GCHandle handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, Size, Size), handle.AddrOfPinnedObject(), bytes.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        // The platform chooses the channel order.
        bool isRgba = bitmap.Format == Avalonia.Platform.PixelFormats.Rgba8888;
        var pixels = new Color[Size, Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int offset = (y * stride) + (x * 4);
                (byte first, byte green, byte third) = (bytes[offset], bytes[offset + 1], bytes[offset + 2]);
                pixels[x, y] = isRgba ? Color.FromArgb(first, green, third) : Color.FromArgb(third, green, first);
            }
        }

        return pixels;
    }
}
