namespace CDS.ImageDisplay.Display;

/// <summary>
/// Palette modes for 8-bit greyscale images.
/// </summary>
/// <remarks>
/// New values are only ever added at the end, so a mode stored as a number keeps its meaning.
/// </remarks>
public enum GreyscalePaletteMode
{
    /// <summary>
    /// Standard greyscale: 0 maps to black, 255 maps to white.
    /// </summary>
    Standard,

    /// <summary>
    /// Inverted greyscale: 0 maps to white, 255 maps to black.
    /// </summary>
    Inverted,

    /// <summary>
    /// Greyscale with saturated pixels (value 255) highlighted in red.
    /// </summary>
    HighlightSaturated,

    /// <summary>
    /// Greyscale with both clipped ends highlighted: saturated pixels (255) in red and
    /// zero-level pixels (0) in blue.
    /// </summary>
    HighlightClipped,

    /// <summary>
    /// ImageJ's "Fire": black through blue, red and orange to white.
    /// </summary>
    Fire,

    /// <summary>
    /// Black through red and yellow to white.
    /// </summary>
    Hot,

    /// <summary>
    /// Blue through cyan and yellow to red. High contrast, but not perceptually uniform, so it
    /// can suggest edges that are not there.
    /// </summary>
    Jet,

    /// <summary>
    /// Matplotlib's "viridis": dark blue through green to yellow. Perceptually uniform and
    /// readable by colour-blind viewers.
    /// </summary>
    Viridis,

    /// <summary>
    /// Matplotlib's "inferno": black through purple and orange to pale yellow. Perceptually
    /// uniform.
    /// </summary>
    Inferno,

    /// <summary>
    /// The palette in <see cref="BitmapDisplayPanel.CustomGreyscalePalette"/>, or
    /// <see cref="Standard"/> while that is <see langword="null"/>.
    /// </summary>
    Custom,
}
