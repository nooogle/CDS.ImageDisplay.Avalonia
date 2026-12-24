using System.Drawing;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// The two ends of a straight line on an image.
/// </summary>
/// <remarks>
/// Positions are measured from the top-left corner of the top-left pixel, so a whole number is a pixel corner and
/// (0.5, 0.5) is the centre of the first pixel.
/// </remarks>
/// <param name="Start">One end.</param>
/// <param name="End">The other end.</param>
public readonly record struct ImageLine(PointF Start, PointF End);
