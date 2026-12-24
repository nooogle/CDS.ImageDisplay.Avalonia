using System.Drawing;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// Tests for <see cref="GreyscalePalette"/>.
/// </summary>
[TestClass]
[TestCategory("Palette")]
public sealed class GreyscalePaletteTests
{
    public static IEnumerable<object[]> BuiltInModes =>
        Enum.GetValues(typeof(GreyscalePaletteMode))
            .Cast<GreyscalePaletteMode>()
            .Where(m => m != GreyscalePaletteMode.Custom)
            .Select(m => new object[] { m });


    [TestMethod]
    [DynamicData(nameof(BuiltInModes))]
    public void ForMode_BuiltInMode_HasAnOpaqueColourForEveryGreyLevel(GreyscalePaletteMode mode)
    {
        var palette = GreyscalePalette.ForMode(mode);

        palette.Colors.Should().HaveCount(GreyscalePalette.EntryCount);
        palette.Colors.Should().OnlyContain(c => c.A == 255);
    }


    [TestMethod]
    [DynamicData(nameof(BuiltInModes))]
    public void ForMode_SameModeTwice_ReturnsTheSharedInstance(GreyscalePaletteMode mode)
    {
        GreyscalePalette.ForMode(mode).Should().BeSameAs(GreyscalePalette.ForMode(mode));
    }


    [TestMethod]
    public void ForMode_Standard_MapsEachLevelToTheSameGrey()
    {
        var palette = GreyscalePalette.ForMode(GreyscalePaletteMode.Standard);

        for (int level = 0; level < GreyscalePalette.EntryCount; level++)
        {
            palette[level].ToArgb().Should().Be(Color.FromArgb(level, level, level).ToArgb());
        }
    }


    [TestMethod]
    public void ForMode_HighlightSaturated_MarksOnly255InRed()
    {
        var palette = GreyscalePalette.ForMode(GreyscalePaletteMode.HighlightSaturated);

        palette[255].ToArgb().Should().Be(Color.Red.ToArgb());
        palette[254].ToArgb().Should().Be(Color.FromArgb(254, 254, 254).ToArgb());
        palette[0].ToArgb().Should().Be(Color.Black.ToArgb());
    }


    [TestMethod]
    public void ForMode_HighlightClipped_Marks0InBlueAnd255InRed()
    {
        var palette = GreyscalePalette.ForMode(GreyscalePaletteMode.HighlightClipped);

        palette[0].ToArgb().Should().Be(Color.Blue.ToArgb());
        palette[255].ToArgb().Should().Be(Color.Red.ToArgb());
        for (int level = 1; level < 255; level++)
        {
            palette[level].ToArgb().Should().Be(Color.FromArgb(level, level, level).ToArgb(),
                "only the two clipped levels are highlighted");
        }
    }


    [TestMethod]
    [DataRow(GreyscalePaletteMode.Fire, 0x000000, 0xFFFFFF)]
    [DataRow(GreyscalePaletteMode.Hot, 0x0B0000, 0xFFFFFF)]
    [DataRow(GreyscalePaletteMode.Jet, 0x000080, 0x800000)]
    [DataRow(GreyscalePaletteMode.Viridis, 0x440154, 0xFDE725)]
    [DataRow(GreyscalePaletteMode.Inferno, 0x000004, 0xFCFFA4)]
    public void ForMode_ColourMap_HasTheOriginalEndColours(GreyscalePaletteMode mode, int first, int last)
    {
        var palette = GreyscalePalette.ForMode(mode);

        (palette[0].ToArgb() & 0xFFFFFF).Should().Be(first);
        (palette[255].ToArgb() & 0xFFFFFF).Should().Be(last);
    }


    [TestMethod]
    public void ForMode_Custom_Throws()
    {
        var act = () => GreyscalePalette.ForMode(GreyscalePaletteMode.Custom);

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void ForMode_UndefinedMode_Throws()
    {
        var act = () => GreyscalePalette.ForMode((GreyscalePaletteMode)999);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }


    [TestMethod]
    public void FromColors_256Colours_KeepsThemInOrder()
    {
        var colors = Enumerable.Range(0, 256).Select(i => Color.FromArgb(i, 255 - i, 7)).ToArray();

        var palette = GreyscalePalette.FromColors(colors);

        palette.Colors.Should().Equal(colors);
    }


    [TestMethod]
    public void FromColors_SourceChangedAfterwards_PaletteIsUnchanged()
    {
        var colors = Enumerable.Repeat(Color.Green, 256).ToArray();
        var palette = GreyscalePalette.FromColors(colors);

        colors[0] = Color.Red;

        palette[0].ToArgb().Should().Be(Color.Green.ToArgb());
    }


    [TestMethod]
    [DataRow(0)]
    [DataRow(255)]
    [DataRow(257)]
    public void FromColors_WrongNumberOfColours_Throws(int count)
    {
        var act = () => GreyscalePalette.FromColors(Enumerable.Repeat(Color.Green, count));

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void FromColors_TranslucentColours_AreMadeOpaque()
    {
        var colors = Enumerable.Repeat(Color.FromArgb(128, 10, 20, 30), 256).ToArray();
        colors[0] = Color.Empty;

        var palette = GreyscalePalette.FromColors(colors);

        palette.Colors.Should().OnlyContain(c => c.A == 255);
        palette[1].ToArgb().Should().Be(Color.FromArgb(10, 20, 30).ToArgb());
    }


    [TestMethod]
    public void FromStops_TransparentStop_GivesOpaqueColours()
    {
        var palette = GreyscalePalette.FromStops([0, 255], [Color.Transparent, Color.FromArgb(0, 255, 0, 0)]);

        palette.Colors.Should().OnlyContain(c => c.A == 255);
        palette[255].ToArgb().Should().Be(Color.Red.ToArgb());
    }


    [TestMethod]
    [DataRow(-1)]
    [DataRow(256)]
    public void Indexer_GreyLevelOutOfRange_ThrowsArgumentOutOfRange(int greyLevel)
    {
        var palette = GreyscalePalette.ForMode(GreyscalePaletteMode.Standard);

        var act = () => palette[greyLevel];

        act.Should().Throw<ArgumentOutOfRangeException>();
    }


    [TestMethod]
    public void FromColors_EndlessSequence_ThrowsWithoutDrainingIt()
    {
        static IEnumerable<Color> Endless()
        {
            while (true) { yield return Color.Green; }
        }

        var act = () => GreyscalePalette.FromColors(Endless());

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void FromColors_Null_Throws()
    {
        var act = () => GreyscalePalette.FromColors(null!);

        act.Should().Throw<ArgumentNullException>();
    }


    [TestMethod]
    public void FromStops_TwoStops_BlendsLinearly()
    {
        var palette = GreyscalePalette.FromStops([0, 255], [Color.FromArgb(0, 0, 255), Color.FromArgb(255, 0, 0)]);

        palette[0].ToArgb().Should().Be(Color.Blue.ToArgb());
        palette[255].ToArgb().Should().Be(Color.Red.ToArgb());
        palette[51].ToArgb().Should().Be(Color.FromArgb(51, 0, 204).ToArgb());
    }


    [TestMethod]
    public void FromStops_AdjacentStops_GiveAHardEdge()
    {
        var palette = GreyscalePalette.FromStops([0, 99, 100, 255], [Color.Black, Color.Black, Color.Yellow, Color.Yellow]);

        palette[99].ToArgb().Should().Be(Color.Black.ToArgb());
        palette[100].ToArgb().Should().Be(Color.Yellow.ToArgb());
    }


    [TestMethod]
    [DataRow(new[] { 0 }, DisplayName = "one stop")]
    [DataRow(new[] { 1, 255 }, DisplayName = "not starting at 0")]
    [DataRow(new[] { 0, 254 }, DisplayName = "not ending at 255")]
    [DataRow(new[] { 0, 100, 100, 255 }, DisplayName = "repeated level")]
    [DataRow(new[] { 0, 200, 100, 255 }, DisplayName = "decreasing level")]
    public void FromStops_InvalidGreyLevels_Throws(int[] greyLevels)
    {
        var colors = Enumerable.Repeat(Color.Green, greyLevels.Length).ToArray();

        var act = () => GreyscalePalette.FromStops(greyLevels, colors);

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void FromStops_MismatchedLengths_Throws()
    {
        var act = () => GreyscalePalette.FromStops([0, 255], [Color.Black]);

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void Bgra32Entries_HighlightSaturated_IsOpaqueRedAt255()
        => GreyscalePalette.ForMode(GreyscalePaletteMode.HighlightSaturated).Bgra32Entries[255].Should().Be(0xFFFF0000u);
}
