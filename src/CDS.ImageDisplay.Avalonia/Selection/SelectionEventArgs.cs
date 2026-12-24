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
