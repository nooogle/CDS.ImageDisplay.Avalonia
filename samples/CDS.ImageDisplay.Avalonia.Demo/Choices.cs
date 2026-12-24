using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Selection;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// One entry of a drop-down list.
/// </summary>
/// <param name="Text">What the user sees.</param>
/// <param name="Value">The value it selects.</param>
public sealed record Choice(string Text, object Value);


/// <summary>
/// The entries of the window's drop-down lists.
/// </summary>
public static class Choices
{
    /// <summary>Every display mode.</summary>
    public static IReadOnlyList<Choice> DisplayModes { get; } =
    [
        new("Fit to window", BitmapDisplayMode.FitToWindowCentred),
        new("Actual size", BitmapDisplayMode.ActualSizeCentred),
        new("Free", BitmapDisplayMode.Free),
    ];


    /// <summary>Every filter for the right panel.</summary>
    public static IReadOnlyList<Choice> Filters { get; } =
    [
        new("Distance from edges", ImageFilter.DistanceFromEdges),
        new("Edge strength", ImageFilter.EdgeStrength),
        new("Grey", ImageFilter.Grey),
        new("Canny edges", ImageFilter.CannyEdges),
    ];


    /// <summary>Every mouse mode.</summary>
    public static IReadOnlyList<Choice> MouseModes { get; } =
    [
        new("None: pan", ImageMouseMode.None),
        new("Region", ImageMouseMode.Region),
        new("Line", ImageMouseMode.Line),
        new("Points", ImageMouseMode.Points),
        new("Custom: circle", ImageMouseMode.Custom),
    ];


    /// <summary>Every built-in palette. Custom is left out because the demo does not define one.</summary>
    public static IReadOnlyList<Choice> Palettes { get; } =
    [
        new("Standard", GreyscalePaletteMode.Standard),
        new("Inverted", GreyscalePaletteMode.Inverted),
        new("Highlight saturated", GreyscalePaletteMode.HighlightSaturated),
        new("Highlight clipped", GreyscalePaletteMode.HighlightClipped),
        new("Fire", GreyscalePaletteMode.Fire),
        new("Hot", GreyscalePaletteMode.Hot),
        new("Jet", GreyscalePaletteMode.Jet),
        new("Viridis", GreyscalePaletteMode.Viridis),
        new("Inferno", GreyscalePaletteMode.Inferno),
    ];
}
