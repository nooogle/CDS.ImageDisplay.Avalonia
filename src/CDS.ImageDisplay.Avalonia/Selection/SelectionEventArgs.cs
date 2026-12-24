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
