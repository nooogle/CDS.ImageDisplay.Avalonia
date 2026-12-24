using System.Globalization;
using Avalonia.Data.Converters;
using CDS.ImageDisplay.Display;

namespace CDS.ImageDisplay.Demo;

/// <summary>
/// Combines a switch and a panel: gives the panel while the switch is on, otherwise
/// <see langword="null"/>. Used to turn following on and off in XAML.
/// </summary>
public sealed class PanelWhenTrueConverter : IMultiValueConverter
{
    /// <summary>The only instance needed.</summary>
    public static PanelWhenTrueConverter Instance { get; } = new();


    /// <inheritdoc/>
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [true, BitmapDisplayPanel panel] ? panel : null;
}
