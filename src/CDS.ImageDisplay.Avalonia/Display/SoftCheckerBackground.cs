using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace CDS.ImageDisplay.Display;

/// <summary>
/// Draws the default background of a <see cref="BitmapDisplayPanel"/>: a pale grey checkerboard, with every
/// other square tinted rose, sand, mint or sky in turn.
/// </summary>
/// <remarks>
/// The colours are faint, and average out to almost grey, so that they don't affect how the image looks.
/// CDS.ImageDisplay.WinForms has the same pattern; keep the two in step.
/// </remarks>
internal static class SoftCheckerBackground
{
    /// <summary>The width and height of the repeating tile, in squares.</summary>
    internal const int SquaresPerTile = 8;

    /// <summary>The width and height of a square, in device-independent units.</summary>
    internal const int SquareSize = 8;

    private static readonly Color s_plain = Color.FromRgb(0xE6, 0xE7, 0xE9);

    private static readonly Color[] s_tints =
    [
        Color.FromRgb(0xE4, 0xDC, 0xE0),
        Color.FromRgb(0xE2, 0xE0, 0xDA),
        Color.FromRgb(0xD9, 0xE0, 0xDF),
        Color.FromRgb(0xD8, 0xDF, 0xE5),
    ];

    // Made on first use, because a bitmap can't be made until the app has set up Avalonia.
    private static readonly Lazy<IBrush> s_brush = new(CreateBrush);


    /// <summary>
    /// The colour of a square, counted from the top left.
    /// </summary>
    internal static Color GetSquareColour(int column, int row) =>
        (column + row) % 2 != 0 ? s_plain : s_tints[(((column + row) / 2) + row) % s_tints.Length];


    /// <summary>
    /// Fills <paramref name="bounds"/> with the pattern.
    /// </summary>
    internal static void Draw(DrawingContext context, Rect bounds)
    {
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None }))
        {
            context.FillRectangle(s_brush.Value, bounds);
        }
    }


    // The tile has one pixel for each square, and is enlarged without smoothing, so it is sharp at any screen scaling.
    private static IBrush CreateBrush()
    {
        var tile = new WriteableBitmap(
            new PixelSize(SquaresPerTile, SquaresPerTile), new Vector(96, 96), PixelFormats.Bgra8888, AlphaFormat.Opaque);

        using (ILockedFramebuffer frame = tile.Lock())
        {
            for (int row = 0; row < SquaresPerTile; row++)
            {
                for (int column = 0; column < SquaresPerTile; column++)
                {
                    int pixel = unchecked((int)GetSquareColour(column, row).ToUInt32());
                    Marshal.WriteInt32(frame.Address, (row * frame.RowBytes) + (column * 4), pixel);
                }
            }
        }

        const double TileSize = SquaresPerTile * SquareSize;

        // Immutable, so that panels on different UI threads can share it.
        return new ImageBrush(tile)
        {
            DestinationRect = new RelativeRect(0, 0, TileSize, TileSize, RelativeUnit.Absolute),
            Stretch = Stretch.Fill,
            TileMode = TileMode.Tile,
        }.ToImmutable();
    }
}
