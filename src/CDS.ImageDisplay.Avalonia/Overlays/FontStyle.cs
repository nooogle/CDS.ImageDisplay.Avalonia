namespace CDS.ImageDisplay.Overlays;

/// <summary>
/// The style of an overlay's text. Values can be combined.
/// </summary>
[Flags]
public enum FontStyle
{
    /// <summary>Plain text.</summary>
    Regular = 0,

    /// <summary>Bold text.</summary>
    Bold = 1,

    /// <summary>Italic text.</summary>
    Italic = 2,

    /// <summary>Text with a line under it.</summary>
    Underline = 4,

    /// <summary>Text with a line through it.</summary>
    Strikeout = 8,
}
