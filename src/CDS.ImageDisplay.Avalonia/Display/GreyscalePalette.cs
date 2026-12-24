using System.Collections.ObjectModel;
using System.Drawing;
using System.Globalization;

namespace CDS.ImageDisplay.Display;

/// <summary>
/// An immutable 256-entry palette mapping each 8-bit grey level to a colour, for displaying
/// 8-bit greyscale images.
/// </summary>
/// <remarks>
/// Use <see cref="ForMode"/> for the built-in palettes, or <see cref="FromColors"/> and
/// <see cref="FromStops"/> to make one for <see cref="BitmapDisplayPanel.CustomGreyscalePalette"/>.
/// Every entry is fully opaque: any alpha in the colours supplied is ignored, because those grey
/// levels would otherwise be drawn see-through.
/// </remarks>
public sealed class GreyscalePalette
{
    /// <summary>
    /// The number of entries in every palette: one per 8-bit grey level.
    /// </summary>
    public const int EntryCount = 256;

    private static readonly GreyscalePalette s_standard = FromStops([0, 255], [Color.Black, Color.White]);
    private static readonly GreyscalePalette s_inverted = FromStops([0, 255], [Color.White, Color.Black]);

    private static readonly GreyscalePalette s_highlightSaturated = FromStops(
        [0, 254, 255],
        [Color.Black, Color.FromArgb(254, 254, 254), Color.Red]);

    private static readonly GreyscalePalette s_highlightClipped = FromStops(
        [0, 1, 254, 255],
        [Color.Blue, Color.FromArgb(1, 1, 1), Color.FromArgb(254, 254, 254), Color.Red]);

    private static readonly GreyscalePalette s_fire = FromRgbTable(GreyscalePaletteTables.Fire);
    private static readonly GreyscalePalette s_hot = FromRgbTable(GreyscalePaletteTables.Hot);
    private static readonly GreyscalePalette s_jet = FromRgbTable(GreyscalePaletteTables.Jet);
    private static readonly GreyscalePalette s_viridis = FromRgbTable(GreyscalePaletteTables.Viridis);
    private static readonly GreyscalePalette s_inferno = FromRgbTable(GreyscalePaletteTables.Inferno);

    private readonly Color[] _colors;
    private readonly uint[] _bgra32Entries;


    private GreyscalePalette(Color[] colors)
    {
        _colors = colors;
        Colors = new ReadOnlyCollection<Color>(colors);
        _bgra32Entries = Array.ConvertAll(colors, color => unchecked((uint)color.ToArgb()));
    }


    /// <summary>
    /// The colours, indexed by grey level. Always <see cref="EntryCount"/> long.
    /// </summary>
    public IReadOnlyList<Color> Colors { get; }


    /// <summary>
    /// The colour for a grey level.
    /// </summary>
    /// <param name="greyLevel">The grey level, 0 to 255.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="greyLevel"/> is outside 0 to 255.</exception>
    public Color this[int greyLevel]
    {
        get
        {
            if (greyLevel < 0 || greyLevel >= EntryCount)
            {
                throw new ArgumentOutOfRangeException(nameof(greyLevel), greyLevel, "Grey levels run from 0 to 255.");
            }

            return _colors[greyLevel];
        }
    }


    /// <summary>
    /// Returns the built-in palette for a mode.
    /// </summary>
    /// <param name="mode">Any mode except <see cref="GreyscalePaletteMode.Custom"/>.</param>
    /// <returns>The shared palette for <paramref name="mode"/>.</returns>
    /// <remarks>
    /// To get the palette a panel is showing in any mode, including
    /// <see cref="GreyscalePaletteMode.Custom"/> (for example to draw a colour bar), use
    /// <see cref="BitmapDisplayPanel.EffectiveGreyscalePalette"/> instead.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="mode"/> is <see cref="GreyscalePaletteMode.Custom"/>, which has no built-in palette.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static GreyscalePalette ForMode(GreyscalePaletteMode mode) => mode switch
    {
        GreyscalePaletteMode.Standard => s_standard,
        GreyscalePaletteMode.Inverted => s_inverted,
        GreyscalePaletteMode.HighlightSaturated => s_highlightSaturated,
        GreyscalePaletteMode.HighlightClipped => s_highlightClipped,
        GreyscalePaletteMode.Fire => s_fire,
        GreyscalePaletteMode.Hot => s_hot,
        GreyscalePaletteMode.Jet => s_jet,
        GreyscalePaletteMode.Viridis => s_viridis,
        GreyscalePaletteMode.Inferno => s_inferno,
        GreyscalePaletteMode.Custom => throw new ArgumentException(
            "The custom mode has no built-in palette; it uses the panel's CustomGreyscalePalette.", nameof(mode)),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown palette mode."),
    };


    /// <summary>
    /// Makes a palette from one colour per grey level.
    /// </summary>
    /// <param name="colors">
    /// Exactly <see cref="EntryCount"/> colours, for grey levels 0 to 255 in order. Alpha is ignored.
    /// </param>
    /// <returns>The palette.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="colors"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="colors"/> does not hold exactly <see cref="EntryCount"/> colours.</exception>
    public static GreyscalePalette FromColors(IEnumerable<Color> colors)
    {
        if (colors is null) { throw new ArgumentNullException(nameof(colors)); }

        // Copied, so the caller can't change the palette after handing it over. One more than
        // needed is read, so too many is detected without draining an endless sequence.
        Color[] copy = colors.Take(EntryCount + 1).Select(Opaque).ToArray();
        if (copy.Length != EntryCount)
        {
            string got = copy.Length > EntryCount ? "more" : copy.Length.ToString(CultureInfo.InvariantCulture);
            throw new ArgumentException($"A palette needs exactly {EntryCount} colours; got {got}.", nameof(colors));
        }

        return new GreyscalePalette(copy);
    }


    /// <summary>
    /// Makes a palette by blending linearly between colour stops.
    /// </summary>
    /// <param name="greyLevels">
    /// The grey level of each stop, strictly increasing, starting at 0 and ending at 255.
    /// </param>
    /// <param name="colors">
    /// The colour at each stop; the same length as <paramref name="greyLevels"/>. Alpha is ignored.
    /// </param>
    /// <returns>The palette.</returns>
    /// <example>
    /// Greyscale with every level from 250 up shown in orange:
    /// <code>
    /// GreyscalePalette.FromStops([0, 249, 250, 255], [Color.Black, Color.FromArgb(249, 249, 249), Color.Orange, Color.Orange]);
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The stops are not as described.</exception>
    public static GreyscalePalette FromStops(IReadOnlyList<int> greyLevels, IReadOnlyList<Color> colors)
    {
        if (greyLevels is null) { throw new ArgumentNullException(nameof(greyLevels)); }
        if (colors is null) { throw new ArgumentNullException(nameof(colors)); }

        if (greyLevels.Count != colors.Count)
        {
            throw new ArgumentException("There must be one colour per grey level.", nameof(colors));
        }

        if (greyLevels.Count < 2 || greyLevels[0] != 0 || greyLevels[greyLevels.Count - 1] != EntryCount - 1)
        {
            throw new ArgumentException("The stops must start at grey level 0 and end at 255.", nameof(greyLevels));
        }

        for (int i = 1; i < greyLevels.Count; i++)
        {
            if (greyLevels[i] <= greyLevels[i - 1])
            {
                throw new ArgumentException("The grey levels must be strictly increasing.", nameof(greyLevels));
            }
        }

        var palette = new Color[EntryCount];

        for (int segment = 0; segment < greyLevels.Count - 1; segment++)
        {
            int startLevel = greyLevels[segment];
            int endLevel = greyLevels[segment + 1];
            double range = endLevel - startLevel;
            Color start = colors[segment];
            Color end = colors[segment + 1];

            for (int level = startLevel; level <= endLevel; level++)
            {
                double t = (level - startLevel) / range;
                palette[level] = Color.FromArgb(
                    Blend(start.R, end.R, t),
                    Blend(start.G, end.G, t),
                    Blend(start.B, end.B, t));
            }
        }

        return new GreyscalePalette(palette);

        // Truncated rather than rounded, matching the palettes of the WinForms library.
        static int Blend(byte from, byte to, double t) => (int)(from + t * (to - from));
    }


    /// <summary>
    /// The colours as 0xAARRGGBB values, indexed by grey level: the layout of a BGRA32 pixel read as
    /// a little-endian <see cref="uint"/>.
    /// </summary>
    internal ReadOnlySpan<uint> Bgra32Entries => _bgra32Entries;


    private static GreyscalePalette FromRgbTable(int[] table)
    {
        var palette = new Color[EntryCount];
        for (int i = 0; i < EntryCount; i++)
        {
            palette[i] = Opaque(Color.FromArgb(table[i]));
        }

        return new GreyscalePalette(palette);
    }


    private static Color Opaque(Color color) => Color.FromArgb(255, color);
}
