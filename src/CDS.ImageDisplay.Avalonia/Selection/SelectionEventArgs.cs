using System.Drawing;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// Data for the events of a <see cref="RegionTool"/>.
/// </summary>
public sealed class RegionEventArgs : EventArgs
{
    internal RegionEventArgs(Rectangle? region) => Region = region;


    /// <summary>
    /// The region in image pixels, or <see langword="null"/> if there is none.
    /// </summary>
    public Rectangle? Region { get; }
}


/// <summary>
/// Data for the events of a <see cref="LineTool"/>.
/// </summary>
public sealed class LineEventArgs : EventArgs
{
    internal LineEventArgs(ImageLine? line) => Line = line;


    /// <summary>
    /// The line in image coordinates, or <see langword="null"/> if there is none.
    /// </summary>
    public ImageLine? Line { get; }
}


/// <summary>
/// Data for the events of a <see cref="PointsTool"/>.
/// </summary>
public sealed class PointsEventArgs : EventArgs
{
    internal PointsEventArgs(IReadOnlyList<PointF> points, int index)
    {
        Points = points;
        Index = index;
    }


    /// <summary>
    /// All the points in image coordinates. The list never changes, so it can be kept.
    /// </summary>
    public IReadOnlyList<PointF> Points { get; }


    /// <summary>
    /// The index of the point that was added, moved or removed. One that was removed, or whose adding was
    /// interrupted, had this index but is no longer in <see cref="Points"/>.
    /// </summary>
    /// <remarks>
    /// It may not be valid in <see cref="Points"/> if a binding or a handler of the property's change altered the
    /// list before this event.
    /// </remarks>
    public int Index { get; }
}
