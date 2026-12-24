using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Tests.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Tests.Overlays;

/// <summary>
/// Tests of <see cref="OverlayTextPanel"/>: the caption box in the panel's top-left corner.
/// </summary>
/// <remarks>
/// Unless a test says otherwise, a black 100 × 100 image fills a 200 × 200 panel at a scale of 1, and the box
/// has an opaque blue background and border. The box starts at (9, 9) and its text at (15, 15), so (12, 25)
/// is always inside the box and never under text.
/// </remarks>
[TestClass]
[TestCategory("Overlays")]
public sealed class OverlayTextPanelTests
{
    private const int PanelSide = 200;

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);
    private static readonly RectangleF s_fullImage = new(0, 0, 100, 100);

    private static readonly Color s_black = Color.FromArgb(0, 0, 0);
    private static readonly Color s_red = Color.FromArgb(255, 0, 0);
    private static readonly Color s_green = Color.FromArgb(0, 255, 0);
    private static readonly Color s_blue = Color.FromArgb(0, 0, 255);


    [TestMethod]
    public void Style_Defaults()
    {
        OverlayTextPanel text = new OverlayManager(() => { }).TextPanel;

        text.BackgroundColor.Should().Be(Color.FromArgb(192, Color.Navy));
        text.BorderColor.Should().Be(Color.Black);
        (text.TitleColor, text.TitleFontSize).Should().Be((Color.WhiteSmoke, 21.0));
        (text.InfoColor, text.InfoFontSize).Should().Be((Color.WhiteSmoke, 13.0));
        (text.SuccessColor, text.SuccessFontSize).Should().Be((Color.LightGreen, 13.0));
        (text.WarningColor, text.WarningFontSize).Should().Be((Color.LightGoldenrodYellow, 13.0));
        (text.ErrorColor, text.ErrorFontSize).Should().Be((Color.LightCoral, 13.0));
    }


    [TestMethod]
    public Task AddText_DrawsABoxInTheTopLeftCorner() => OnPanel(host =>
    {
        host.Panel.Overlays.TextPanel.AddText("Hello");
        host.Settle();

        host.FramePixel(12, 25).Should().Be(s_blue);
        host.FramePixel(5, 25).Should().NotBe(s_blue);
        host.FramePixel(12, 5).Should().NotBe(s_blue);
    });


    [TestMethod]
    public Task Box_HasASharpBorderAndRoundedCorners() => OnPanel(host =>
    {
        host.Panel.Overlays.TextPanel.BorderColor = Color.Red;
        host.Panel.Overlays.TextPanel.AddText("Hello");
        host.Settle();

        Color[] row = [.. Enumerable.Range(8, 3).Select(x => host.FramePixel(x, 20))];
        row.Should().Equal(s_black, s_red, s_blue);
        host.FramePixel(9, 9).Should().Be(s_black);
    });


    [TestMethod]
    public Task Box_AfterZoomAndPan_DoesNotMove() => OnPanel(host =>
    {
        host.Panel.Overlays.TextPanel.AddText("Hello");
        Color[] before = Frame(host);
        Rect imageBefore = host.Panel.MapImageToDisplay(s_fullImage, DisplayPixelAlign.TopLeft);

        host.Panel.Zoom = 3.3;
        host.Window.MouseDown(new Point(100, 100), MouseButton.Left);
        host.Window.MouseMove(new Point(83, 125));
        host.Window.MouseUp(new Point(83, 125), MouseButton.Left);

        // The image is plain and still covers the panel, so the whole frame must be the same.
        ShouldBeSame(Frame(host), before);
        host.Panel.MapImageToDisplay(s_fullImage, DisplayPixelAlign.TopLeft).Should().NotBe(imageBefore);
    });


    [TestMethod]
    public Task NoLines_OrOnlyBlankLines_DrawNothing() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        Frame(host).Should().OnlyContain(c => c == s_black);

        text.AddBlankLine();
        text.AddText("");
        text.AddText("  \t", TextPanelStdMsgTypes.Error);
        Frame(host).Should().OnlyContain(c => c == s_black);

        text.AddText("a");
        host.Settle();
        host.FramePixel(12, 25).Should().Be(s_blue);
    });


    [TestMethod]
    public Task AddBlankLine_IsAsTallAsATitle() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        text.AddText("a");
        int oneLine = BoxHeight(host);

        text.AddBlankLine();
        int withBlank = BoxHeight(host);

        text.Clear();
        text.AddText("a");
        text.AddText("a", TextPanelStdMsgTypes.Title);

        withBlank.Should().BeGreaterThan(oneLine + 21);
        BoxHeight(host).Should().Be(withBlank);
    });


    [TestMethod]
    public Task AddText_EmptyText_TakesNoRoom() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        text.AddText("a");
        int oneLine = BoxHeight(host);

        text.AddText("");

        BoxHeight(host).Should().Be(oneLine);
    });


    [TestMethod]
    public Task NoImage_BoxIsStillDrawn() => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, 1);
        UseBlueBox(host);
        host.Panel.Overlays.TextPanel.AddText("Hello");
        host.Settle();

        host.FramePixel(12, 25).Should().Be(s_blue);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task LongLine_WrapsInsideThePanel() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        text.AddText("Hello");
        int shortHeight = BoxHeight(host);

        text.Clear();
        text.AddText(string.Join(' ', Enumerable.Repeat("Hello", 40)));

        BoxHeight(host).Should().BeGreaterThan(shortHeight * 2);
        host.FramePixel(195, 25).Should().NotBe(s_blue);
    });


    [TestMethod]
    public Task PanelResized_WrapsAgain() => OnPanel(host =>
    {
        host.Panel.Overlays.TextPanel.AddText(string.Join(' ', Enumerable.Repeat("Hello", 10)));
        int narrow = BoxHeight(host);

        host.Resize(600, PanelSide);

        BoxHeight(host).Should().BeLessThan(narrow);
    });


    [TestMethod]
    public Task ErrorColor_Changed_RecoloursExistingLines() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        text.ErrorFontSize = 40;
        text.AddText("HHH", TextPanelStdMsgTypes.Error);
        Frame(host).Should().NotContain(s_green);

        text.ErrorColor = s_green;

        Frame(host).Should().Contain(s_green);
    });


    [TestMethod]
    [DataRow(TextPanelStdMsgTypes.Title)]
    [DataRow(TextPanelStdMsgTypes.Info)]
    [DataRow(TextPanelStdMsgTypes.Success)]
    [DataRow(TextPanelStdMsgTypes.Warning)]
    [DataRow(TextPanelStdMsgTypes.Error)]
    public Task ColorAndFontSize_ApplyToTheirOwnTypeOnly(TextPanelStdMsgTypes type) => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        Action<Color, double> setStyle = type switch
        {
            TextPanelStdMsgTypes.Title => (c, s) => (text.TitleColor, text.TitleFontSize) = (c, s),
            TextPanelStdMsgTypes.Info => (c, s) => (text.InfoColor, text.InfoFontSize) = (c, s),
            TextPanelStdMsgTypes.Success => (c, s) => (text.SuccessColor, text.SuccessFontSize) = (c, s),
            TextPanelStdMsgTypes.Warning => (c, s) => (text.WarningColor, text.WarningFontSize) = (c, s),
            _ => (c, s) => (text.ErrorColor, text.ErrorFontSize) = (c, s),
        };
        setStyle(s_green, 40);

        foreach (TextPanelStdMsgTypes other in Enum.GetValues<TextPanelStdMsgTypes>().Where(t => t != type))
        {
            text.AddText("H", other);
        }

        Frame(host).Should().NotContain(s_green);

        text.Clear();
        text.AddText("HHH", type);
        Frame(host).Should().Contain(s_green);
        BoxHeight(host).Should().BeGreaterThan(40);
    });


    [TestMethod]
    public void FontSize_OutOfRange_Throws()
    {
        int repaints = 0;
        OverlayTextPanel text = new OverlayManager(() => repaints++).TextPanel;
        Action<double>[] setters =
        [
            size => text.TitleFontSize = size,
            size => text.InfoFontSize = size,
            size => text.SuccessFontSize = size,
            size => text.WarningFontSize = size,
            size => text.ErrorFontSize = size,
        ];

        foreach (Action<double> set in setters)
        {
            foreach (double size in new[] { -12, 0, 0.99, 10_000.1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                Action act = () => set(size);
                act.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("value");
            }
        }

        repaints.Should().Be(0);

        foreach (Action<double> set in setters)
        {
            set(1);
            set(10_000);
        }

        repaints.Should().Be(10);
        text.ErrorFontSize.Should().Be(10_000);
    }


    [TestMethod]
    public void Add_InvalidArgument_ThrowsToTheCaller()
    {
        int repaints = 0;
        OverlayTextPanel text = new OverlayManager(() => repaints++).TextPanel;
        const TextPanelStdMsgTypes Info = TextPanelStdMsgTypes.Info;
        const TextPanelStdMsgTypes Unknown = (TextPanelStdMsgTypes)5;

        ShouldThrow<ArgumentNullException>("text", () => text.AddText(null!));
        ShouldThrow<ArgumentNullException>("text1", () => text.AddPaddedMessage(Info, null!, 4, "b"));
        ShouldThrow<ArgumentNullException>("text2", () => text.AddPaddedMessage(Info, "a", 4, null!));
        ShouldThrow<ArgumentNullException>("text1", () => text.AddPaddedMessage(Info, null!, 4, "b", 4, "c"));
        ShouldThrow<ArgumentNullException>("text2", () => text.AddPaddedMessage(Info, "a", 4, null!, 4, "c"));
        ShouldThrow<ArgumentNullException>("text3", () => text.AddPaddedMessage(Info, "a", 4, "b", 4, null!));
        ShouldThrow<ArgumentOutOfRangeException>("type", () => text.AddText("a", Unknown));
        ShouldThrow<ArgumentOutOfRangeException>("type", () => text.AddPaddedMessage(Unknown, "a", 4, "b"));

        repaints.Should().Be(0);

        static void ShouldThrow<T>(string parameter, Action add)
            where T : ArgumentException => add.Should().ThrowExactly<T>().WithParameterName(parameter);
    }


    [TestMethod]
    public Task BeginUpdate_CoversLinesAndStyle() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        text.AddText("a");
        Color[] before = Frame(host);

        using (host.Panel.Overlays.BeginUpdate())
        {
            text.AddText("b");
            text.BackgroundColor = s_red;
            text.BackgroundColor.Should().Be(s_red, "reading gives the new value at once");

            host.Panel.InvalidateVisual();
            ShouldBeSame(Frame(host), before);
        }

        host.Settle();
        host.FramePixel(12, 25).Should().Be(s_red);
        Color[] after = Frame(host);

        text.Clear();
        text.AddText("a");
        text.AddText("b");
        ShouldBeSame(Frame(host), after);
    });


    // The shapes and the caption must come from the same update, even if one closes while they are being drawn.
    [TestMethod]
    public Task BeginUpdate_ClosedWhileDrawing_NeverMixesShapesAndText() => HeadlessTestSession.RunAsync(async () =>
    {
        var overlays = new OverlayManager(() => { });
        Replace(s_red);
        using var stop = new CancellationTokenSource();

        Task worker = Task.Run(() =>
        {
            while (!stop.IsCancellationRequested)
            {
                Replace(s_blue);
                Replace(s_red);
            }
        });

        var mapping = new OverlayMapping(default, 1, 1);
        var mixed = new List<string>();
        try
        {
            for (int i = 0; i < 50; i++)
            {
                Color[,] frame = ShapeCanvas.Draw(mapping, context => overlays.Draw(context, mapping, PanelSide));
                (Color shape, Color box) = (frame[80, 80], frame[12, 25]);
                if (shape != box) { mixed.Add($"{shape} and {box}"); }
            }
        }
        finally
        {
            await stop.CancelAsync();
            await worker;
        }

        mixed.Should().BeEmpty();

        void Replace(Color color)
        {
            using (overlays.BeginUpdate())
            {
                overlays.Clear();

                // Many shapes, so that drawing them takes longer than an update.
                for (int i = 0; i < 300; i++) { overlays.AddRectangle(s_fullImage, color, fillColor: color); }
                overlays.TextPanel.BackgroundColor = color;
                overlays.TextPanel.AddText("a");
            }
        }
    });


    [TestMethod]
    public Task Clear_OnTheManager_RemovesLinesToo() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.TextPanel.AddText("Hello");
        host.Settle();
        host.FramePixel(12, 25).Should().Be(s_blue);

        overlays.Clear();

        Frame(host).Should().OnlyContain(c => c == s_black);
        overlays.TextPanel.BackgroundColor.Should().Be(s_blue, "the style is kept");
    });


    [TestMethod]
    public Task ClearShapes_KeepsLines() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.TextPanel.AddText("Hello");
        Color[] before = Frame(host);
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);

        overlays.ClearShapes();

        ShouldBeSame(Frame(host), before);
    });


    [TestMethod]
    public Task Clear_KeepsShapes() => OnPanel(host =>
    {
        host.Panel.Overlays.AddRectangle(s_fullImage, fillColor: Color.Red);
        host.Panel.Overlays.TextPanel.AddText("Hello");

        host.Panel.Overlays.TextPanel.Clear();

        host.Settle();
        host.FramePixel(12, 25).Should().Be(s_red);
    });


    [TestMethod]
    public Task AddPaddedMessage_PadsTheFields() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        const TextPanelStdMsgTypes Type = TextPanelStdMsgTypes.Success;

        ShouldLookTheSame(() => text.AddPaddedMessage(Type, "a", 4, "b"), "a   b");
        ShouldLookTheSame(() => text.AddPaddedMessage(Type, "a", 4, "b", 3, "c"), "a   b  c");

        void ShouldLookTheSame(Action add, string expected)
        {
            text.Clear();
            add();
            Color[] actual = Frame(host);

            text.Clear();
            text.AddText(expected, Type);
            ShouldBeSame(actual, Frame(host));
        }
    });


    [TestMethod]
    public Task Enabled_False_HidesTheBoxAndKeepsLines() => OnPanel(host =>
    {
        host.Panel.Overlays.TextPanel.AddText("Hello");

        host.Panel.Overlays.Enabled = false;
        Frame(host).Should().OnlyContain(c => c == s_black);

        host.Panel.Overlays.Enabled = true;
        host.Settle();
        host.FramePixel(12, 25).Should().Be(s_blue);
    });


    [TestMethod]
    public Task Box_IsOverShapesAndUnderPaintOver() => OnPanel(host =>
    {
        host.Panel.Overlays.TextPanel.AddText("Hello");
        host.Panel.Overlays.AddRectangle(s_fullImage, fillColor: Color.Red);
        host.Panel.PaintOver += (_, e) => e.Context.FillRectangle(Brushes.Lime, new Rect(0, 22, 200, 100));
        host.Settle();

        host.FramePixel(5, 20).Should().Be(s_red);
        host.FramePixel(12, 20).Should().Be(s_blue);
        host.FramePixel(12, 25).Should().Be(s_green);
    });


    [TestMethod]
    public Task DrawShapes_LeavesOutTheBox() => HeadlessTestSession.RunAsync(() =>
    {
        var mapping = new OverlayMapping(default, 1, 1);
        var overlays = new OverlayManager(() => { });
        overlays.TextPanel.AddText("Hello");

        ShapeCanvas.Draw(mapping, context => overlays.DrawShapes(context, mapping))
            .Cast<Color>().Should().OnlyContain(c => c == s_black);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task EveryMember_FromWorker_DoesNotWaitAndRepaints() => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;

        Task.Run(() =>
        {
            text.AddText("a");
            text.Clear();
            text.AddBlankLine();
            text.AddPaddedMessage(TextPanelStdMsgTypes.Title, "a", 4, "b");
            text.TitleFontSize += 1;
            text.BackgroundColor = text.BackgroundColor == s_blue ? s_red : s_black;
        }).Wait(s_timeout).Should().BeTrue("a worker must not wait for the UI thread");

        host.Settle();
        host.FramePixel(12, 25).Should().Be(s_red);
    });


    [TestMethod]
    public Task Layout_IsReusedUntilLinesStyleOrWidthChange() => HeadlessTestSession.RunAsync(() =>
    {
        OverlayTextPanel text = new OverlayManager(() => { }).TextPanel;
        text.AddText("a");
        TextPanelLayout first = text.GetLayout(text.GetContent(), PanelSide);

        text.Clear();
        text.AddText("a");
        text.GetLayout(text.GetContent(), PanelSide).Should().BeSameAs(first, "the lines are equal");

        TextPanelLayout wider = text.GetLayout(text.GetContent(), PanelSide + 1);
        wider.Should().NotBeSameAs(first);

        text.InfoColor = s_green;
        TextPanelLayout recoloured = text.GetLayout(text.GetContent(), PanelSide + 1);
        recoloured.Should().NotBeSameAs(wider);

        text.AddText("b");
        text.GetLayout(text.GetContent(), PanelSide + 1).Should().NotBeSameAs(recoloured);
        return Task.CompletedTask;
    });


    // An exception while drawing would stop the window from drawing at all.
    [TestMethod]
    [DataRow(1.0)]
    [DataRow(10_000.0)]
    public Task AddText_UnusualTextAndSizes_DoNotStopThePanel(double fontSize) => OnPanel(host =>
    {
        OverlayTextPanel text = host.Panel.Overlays.TextPanel;
        text.InfoFontSize = fontSize;
        string[] lines =
        [
            "a", "Hello world", "a\nb\r\nc\n", "\t", "a\tb", "\0", "a\0b", "\ud800", "a\udc00b", "\u200b", "\u0301",
            "\u05d0\u05d1 abc", "\U0001F600", "\u2028", "\u202e abc", new string('W', 300), new string(' ', 300) + "a",
        ];

        foreach (string line in lines)
        {
            text.Clear();
            text.AddText(line);
            Frame(host);
        }

        host.Resize(1, 1);
        host.Resize(PanelSide, PanelSide);
        text.Clear();
        text.InfoFontSize = 13;
        text.AddText("a");
        host.Settle();
        host.FramePixel(12, 25).Should().Be(s_blue);
    });


    private static Task OnPanel(Action<PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, 1);
        using (var source = new BufferImageSource(new byte[100 * 100], 0, 100, 100, 100, PixelFormat.Gray8))
        {
            host.Panel.SetImage(source);
        }

        UseBlueBox(host);
        test(host);
        return Task.CompletedTask;
    });


    private static void UseBlueBox(PanelHost host)
    {
        host.Panel.Overlays.TextPanel.BackgroundColor = s_blue;
        host.Panel.Overlays.TextPanel.BorderColor = s_blue;
    }


    /// <summary>Every pixel of the panel's top-left 200 × 200 units, after running everything that is waiting.</summary>
    private static Color[] Frame(PanelHost host)
    {
        host.Settle();
        return
        [
            .. from y in Enumerable.Range(0, PanelSide)
               from x in Enumerable.Range(0, PanelSide)
               select host.FramePixel(x, y),
        ];
    }


    /// <summary>The height of the box in whole pixels, measured left of the text.</summary>
    private static int BoxHeight(PanelHost host)
    {
        host.Settle();
        return Enumerable.Range(0, PanelSide).Count(y => host.FramePixel(12, y) == s_blue);
    }


    // Not Should().Equal, which is slow for a whole frame.
    private static void ShouldBeSame(Color[] actual, Color[] expected) =>
        actual.AsSpan().SequenceEqual(expected).Should().BeTrue("the frames should be the same");
}
