using System.Drawing;
using Avalonia.Input;
using CDS.ImageDisplay.Display;
using Point = System.Drawing.Point;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// Data for the pointer events of a <see cref="BitmapDisplayPanel"/>, with the pointer's position on
/// the image.
/// </summary>
public sealed class ImagePointerEventArgs : EventArgs
{
    internal ImagePointerEventArgs(
        PointF imagePosition,
        bool isOverImage,
        MouseButton button,
        bool isPanning,
        PointerEventArgs pointerEvent)
    {
        ImagePosition = imagePosition;
        IsOverImage = isOverImage;
        Button = button;
        IsPanning = isPanning;
        PointerEvent = pointerEvent;
    }


    /// <summary>
    /// The pointer's position, as <see cref="BitmapDisplayPanel.MapDisplayToImage(Avalonia.Point)"/>
    /// gives it. It may be outside the image, and is empty if there is nothing to display.
    /// </summary>
    public PointF ImagePosition { get; }


    /// <summary>
    /// The pixel under the pointer: <see cref="ImagePosition"/> rounded down. It is outside the image
    /// if the pointer is.
    /// </summary>
    /// <remarks>
    /// When <see cref="BitmapDisplayPanel.MapImageToDisplayScaleFactor"/> is not 1, this is not one of the image's
    /// own pixels. For <see cref="BitmapDisplayPanel.TryGetPixel"/>, multiply <see cref="ImagePosition"/> by that
    /// factor and round down instead.
    /// </remarks>
    public Point Pixel => new((int)MathF.Floor(ImagePosition.X), (int)MathF.Floor(ImagePosition.Y));


    /// <summary>
    /// Whether the pointer is over the image, including any part of it that extends beyond the panel.
    /// <see langword="false"/> if there is no image.
    /// </summary>
    public bool IsOverImage { get; }


    /// <summary>
    /// The button that was pressed or released, or <see cref="MouseButton.None"/> for a move.
    /// </summary>
    public MouseButton Button { get; }


    /// <summary>
    /// Whether this belongs to a drag that is for the view, which it is from press to release. A
    /// handler for <see cref="ImageMouseMode.Custom"/> should ignore such events.
    /// </summary>
    /// <remarks>
    /// It is <see langword="true"/> even if the view cannot move, because it is locked or there is no
    /// image.
    /// </remarks>
    public bool IsPanning { get; }


    /// <summary>
    /// The Avalonia event that caused this one, for the position on the panel, the modifier keys and
    /// the type of pointer.
    /// </summary>
    /// <remarks>
    /// Avalonia reports a button pressed or released while another is held as a move, so this may be a
    /// move when <see cref="Button"/> is not <see cref="MouseButton.None"/>.
    /// </remarks>
    public PointerEventArgs PointerEvent { get; }
}
