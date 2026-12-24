using Avalonia;
using Avalonia.Media;
using Color = System.Drawing.Color;

namespace CDS.ImageDisplay.Overlays;

/// <summary>
/// A caption box drawn in the top-left corner of the panel, for results, timings and other readouts. Use the
/// one at <see cref="OverlayManager.TextPanel"/>. Each line is styled by its <see cref="TextPanelStdMsgTypes"/>.
/// </summary>
/// <remarks>
/// <para>
/// The box does not move or change size with zoom and pan, and is drawn over the shapes, even while there is no
/// image. Lines too long for the panel are wrapped. Nothing is drawn while there are no lines, or only blank ones.
/// </para>
/// <para>
/// Every member can be used from any thread and never waits for the UI thread. Changing a colour or font size
/// also changes the lines already added. <see cref="OverlayManager.BeginUpdate"/> covers the lines and the
/// style: a property read during an update gives its new value, though the panel still shows the old one.
/// </para>
/// </remarks>
public sealed class OverlayTextPanel
{
    private readonly OverlayManager _owner;

    // These three are guarded by the owner's gate.
    private readonly List<TextPanelLine> _lines = [];
    private TextPanelStyle _style = new();
    private TextPanelContent? _frozen; // Set while an update is open, so that painting sees the previous frame.

    // UI thread only.
    private TextPanelLayout? _layout;


    internal OverlayTextPanel(OverlayManager owner) => _owner = owner;


    /// <summary>
    /// The colour of the box. Defaults to partly transparent navy.
    /// </summary>
    public Color BackgroundColor
    {
        get => GetStyle().Background;
        set => ChangeStyle(style => style with { Background = value });
    }


    /// <summary>
    /// The colour of the line around the box. Defaults to black.
    /// </summary>
    public Color BorderColor
    {
        get => GetStyle().Border;
        set => ChangeStyle(style => style with { Border = value });
    }


    /// <summary>
    /// The colour of title lines. Defaults to white smoke.
    /// </summary>
    public Color TitleColor
    {
        get => GetStyle().Title.Color;
        set => ChangeStyle(style => style with { Title = style.Title with { Color = value } });
    }


    /// <summary>
    /// The font size of title lines and the height of blank lines, in device-independent units rather than
    /// points: from 1 to 10,000. Defaults to 21.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between 1 and 10,000.</exception>
    public double TitleFontSize
    {
        get => GetStyle().Title.FontSize;

        set
        {
            OverlayManager.CheckFontSize(value, nameof(value));
            ChangeStyle(style => style with { Title = style.Title with { FontSize = value } });
        }
    }


    /// <summary>
    /// The colour of information lines. Defaults to white smoke.
    /// </summary>
    public Color InfoColor
    {
        get => GetStyle().Info.Color;
        set => ChangeStyle(style => style with { Info = style.Info with { Color = value } });
    }


    /// <summary>
    /// The font size of information lines, in device-independent units rather than points: from 1 to 10,000.
    /// Defaults to 13.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between 1 and 10,000.</exception>
    public double InfoFontSize
    {
        get => GetStyle().Info.FontSize;

        set
        {
            OverlayManager.CheckFontSize(value, nameof(value));
            ChangeStyle(style => style with { Info = style.Info with { FontSize = value } });
        }
    }


    /// <summary>
    /// The colour of success lines. Defaults to light green.
    /// </summary>
    public Color SuccessColor
    {
        get => GetStyle().Success.Color;
        set => ChangeStyle(style => style with { Success = style.Success with { Color = value } });
    }


    /// <summary>
    /// The font size of success lines, in device-independent units rather than points: from 1 to 10,000.
    /// Defaults to 13.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between 1 and 10,000.</exception>
    public double SuccessFontSize
    {
        get => GetStyle().Success.FontSize;

        set
        {
            OverlayManager.CheckFontSize(value, nameof(value));
            ChangeStyle(style => style with { Success = style.Success with { FontSize = value } });
        }
    }


    /// <summary>
    /// The colour of warning lines. Defaults to light goldenrod yellow.
    /// </summary>
    public Color WarningColor
    {
        get => GetStyle().Warning.Color;
        set => ChangeStyle(style => style with { Warning = style.Warning with { Color = value } });
    }


    /// <summary>
    /// The font size of warning lines, in device-independent units rather than points: from 1 to 10,000.
    /// Defaults to 13.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between 1 and 10,000.</exception>
    public double WarningFontSize
    {
        get => GetStyle().Warning.FontSize;

        set
        {
            OverlayManager.CheckFontSize(value, nameof(value));
            ChangeStyle(style => style with { Warning = style.Warning with { FontSize = value } });
        }
    }


    /// <summary>
    /// The colour of error lines. Defaults to light coral.
    /// </summary>
    public Color ErrorColor
    {
        get => GetStyle().Error.Color;
        set => ChangeStyle(style => style with { Error = style.Error with { Color = value } });
    }


    /// <summary>
    /// The font size of error lines, in device-independent units rather than points: from 1 to 10,000.
    /// Defaults to 13.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not between 1 and 10,000.</exception>
    public double ErrorFontSize
    {
        get => GetStyle().Error.FontSize;

        set
        {
            OverlayManager.CheckFontSize(value, nameof(value));
            ChangeStyle(style => style with { Error = style.Error with { FontSize = value } });
        }
    }


    /// <summary>
    /// Adds a line of text.
    /// </summary>
    /// <param name="text">The text to display. Empty text takes no room: use <see cref="AddBlankLine"/> for a gap.</param>
    /// <param name="type">The message type, which sets the style. Defaults to <see cref="TextPanelStdMsgTypes.Info"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> is not a known message type.</exception>
    public void AddText(string text, TextPanelStdMsgTypes type = TextPanelStdMsgTypes.Info)
    {
        ArgumentNullException.ThrowIfNull(text);
        CheckType(type);

        Add(new TextPanelLine(type, text));
    }


    /// <summary>
    /// Adds a line made of two fields, the first padded with spaces to a fixed number of characters.
    /// </summary>
    /// <param name="type">The message type, which sets the style.</param>
    /// <param name="text1">The first field.</param>
    /// <param name="text1PaddedLength">The number of characters the first field is padded to.</param>
    /// <param name="text2">The second field.</param>
    /// <exception cref="ArgumentNullException">A field is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="type"/> is not a known message type, or the padded length is negative.
    /// </exception>
    public void AddPaddedMessage(TextPanelStdMsgTypes type, string text1, int text1PaddedLength, string text2)
    {
        ArgumentNullException.ThrowIfNull(text1);
        ArgumentOutOfRangeException.ThrowIfNegative(text1PaddedLength);
        ArgumentNullException.ThrowIfNull(text2);

        AddText(text1.PadRight(text1PaddedLength) + text2, type);
    }


    /// <summary>
    /// Adds a line made of three fields, the first two padded with spaces to fixed numbers of characters.
    /// </summary>
    /// <param name="type">The message type, which sets the style.</param>
    /// <param name="text1">The first field.</param>
    /// <param name="text1PaddedLength">The number of characters the first field is padded to.</param>
    /// <param name="text2">The second field.</param>
    /// <param name="text2PaddedLength">The number of characters the second field is padded to.</param>
    /// <param name="text3">The third field.</param>
    /// <exception cref="ArgumentNullException">A field is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="type"/> is not a known message type, or a padded length is negative.
    /// </exception>
    public void AddPaddedMessage(TextPanelStdMsgTypes type, string text1, int text1PaddedLength, string text2, int text2PaddedLength, string text3)
    {
        ArgumentNullException.ThrowIfNull(text1);
        ArgumentOutOfRangeException.ThrowIfNegative(text1PaddedLength);
        ArgumentNullException.ThrowIfNull(text2);
        ArgumentOutOfRangeException.ThrowIfNegative(text2PaddedLength);
        ArgumentNullException.ThrowIfNull(text3);

        AddText(text1.PadRight(text1PaddedLength) + text2.PadRight(text2PaddedLength) + text3, type);
    }


    /// <summary>
    /// Adds a blank separator line, as tall as a title.
    /// </summary>
    public void AddBlankLine() => Add(new TextPanelLine(TextPanelStdMsgTypes.Title, " "));


    /// <summary>
    /// Removes all lines. The colours and font sizes are kept.
    /// </summary>
    public void Clear()
    {
        ClearWithoutNotifying();
        _owner.NotifyChanged();
    }


    /// <summary>Removes all lines, but leaves the caller to ask for the repaint.</summary>
    internal void ClearWithoutNotifying()
    {
        lock (_owner.Gate) { _lines.Clear(); }
    }


    /// <summary>Keeps what is drawn now, until <see cref="Unfreeze"/>. Call when an update opens.</summary>
    internal void Freeze()
    {
        lock (_owner.Gate) { _frozen = new TextPanelContent([.. _lines], _style); }
    }


    /// <summary>Draws the current lines again. Call when the last update closes.</summary>
    internal void Unfreeze()
    {
        lock (_owner.Gate) { _frozen = null; }
    }


    /// <summary>What to draw: while an update is open, the lines and style from before it.</summary>
    internal TextPanelContent GetContent()
    {
        lock (_owner.Gate) { return _frozen ?? new TextPanelContent([.. _lines], _style); }
    }


    /// <summary>
    /// Draws the box and its lines, unless every line is blank. Call on the UI thread only, without holding
    /// the gate.
    /// </summary>
    internal void Draw(DrawingContext context, double panelWidth, TextPanelContent content)
    {
        if (Array.TrueForAll(content.Lines, line => string.IsNullOrWhiteSpace(line.Text))) { return; }

        GetLayout(content, panelWidth).Draw(context);
    }


    /// <summary>
    /// The laid-out text. Laying out is slow and the panel repaints often, so the last layout is used again
    /// if nothing that affects it has changed. Call on the UI thread only.
    /// </summary>
    internal TextPanelLayout GetLayout(TextPanelContent content, double panelWidth)
    {
        double wrapWidth = TextPanelLayout.GetWrapWidth(panelWidth);

        if (_layout is null || !_layout.IsFor(content, wrapWidth))
        {
            _layout = new TextPanelLayout(content, wrapWidth);
        }

        return _layout;
    }


    private void Add(TextPanelLine line)
    {
        lock (_owner.Gate) { _lines.Add(line); }
        _owner.NotifyChanged();
    }


    private TextPanelStyle GetStyle()
    {
        lock (_owner.Gate) { return _style; }
    }


    private void ChangeStyle(Func<TextPanelStyle, TextPanelStyle> change)
    {
        lock (_owner.Gate) { _style = change(_style); }
        _owner.NotifyChanged();
    }


    // Checked here, on the caller's thread, because an exception while rendering stops the window drawing.
    private static void CheckType(TextPanelStdMsgTypes type)
    {
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "The message type is not recognised.");
        }
    }
}


/// <summary>One line, which may wrap.</summary>
internal readonly record struct TextPanelLine(TextPanelStdMsgTypes Type, string Text);


/// <summary>How the lines of one type are drawn.</summary>
internal readonly record struct TextPanelLineStyle(Color Color, double FontSize);


/// <summary>Everything about the box except its lines.</summary>
internal sealed record TextPanelStyle
{
    public Color Background { get; init; } = Color.FromArgb(192, Color.Navy);

    public Color Border { get; init; } = Color.Black;

    public TextPanelLineStyle Title { get; init; } = new(Color.WhiteSmoke, 21);

    public TextPanelLineStyle Info { get; init; } = new(Color.WhiteSmoke, 13);

    public TextPanelLineStyle Success { get; init; } = new(Color.LightGreen, 13);

    public TextPanelLineStyle Warning { get; init; } = new(Color.LightGoldenrodYellow, 13);

    public TextPanelLineStyle Error { get; init; } = new(Color.LightCoral, 13);

    public TextPanelLineStyle ForType(TextPanelStdMsgTypes type) => type switch
    {
        TextPanelStdMsgTypes.Title => Title,
        TextPanelStdMsgTypes.Success => Success,
        TextPanelStdMsgTypes.Warning => Warning,
        TextPanelStdMsgTypes.Error => Error,
        _ => Info,
    };
}


/// <summary>An unchanging copy of the lines and their style.</summary>
internal sealed class TextPanelContent(TextPanelLine[] lines, TextPanelStyle style)
{
    public TextPanelLine[] Lines { get; } = lines;

    public TextPanelStyle Style { get; } = style;

    public bool IsSameAs(TextPanelContent other) =>
        Style == other.Style && Lines.AsSpan().SequenceEqual(other.Lines);
}


/// <summary>
/// The box and its text, ready to draw. Use on the UI thread only.
/// </summary>
internal sealed class TextPanelLayout
{
    // All in device-independent units.
    private const double TextOrigin = 15;
    private const double MinWrapWidth = 100;
    private const double Padding = 6;
    private const double CornerRadius = 9;
    private const float BorderWidth = 1;

    private readonly TextPanelContent _content;
    private readonly double _wrapWidth;
    private readonly List<(FormattedText Text, Point Location)> _texts = [];
    private readonly Rect _box;


    public TextPanelLayout(TextPanelContent content, double wrapWidth)
    {
        _content = content;
        _wrapWidth = wrapWidth;

        double width = 0;
        double y = TextOrigin;

        foreach (TextPanelLine line in content.Lines)
        {
            // GDI+ gives empty text no height, unlike Avalonia.
            if (line.Text.Length == 0) { continue; }

            TextPanelLineStyle style = content.Style.ForType(line.Type);
            FormattedText text = TextShape.CreateFormattedText(
                line.Text, style.Color, style.FontSize, "Arial", FontStyle.Regular);
            text.MaxTextWidth = wrapWidth;
            _texts.Add((text, new Point(TextOrigin, y)));

            // Whole units keep the edges of the box sharp.
            width = Math.Max(width, Math.Ceiling(text.Width));
            y += Math.Ceiling(text.Height);
        }

        _box = new Rect(TextOrigin, TextOrigin, Math.Min(width, wrapWidth), y - TextOrigin).Inflate(Padding);
    }


    /// <summary>The width at which lines wrap in a panel of the given width.</summary>
    public static double GetWrapWidth(double panelWidth) => Math.Max(panelWidth - (2 * TextOrigin), MinWrapWidth);


    /// <summary>Whether laying out this content at this width would give the same result.</summary>
    public bool IsFor(TextPanelContent content, double wrapWidth) =>
        wrapWidth == _wrapWidth && content.IsSameAs(_content);


    /// <summary>Draws the box and then the text on top.</summary>
    public void Draw(DrawingContext context)
    {
        // The border is centred on the rectangle it is given, so this puts all of it inside the box.
        context.DrawRectangle(
            OverlayPens.CreateBrush(_content.Style.Background),
            OverlayPens.CreatePen(new LineStyle(_content.Style.Border, BorderWidth, DashStyle.Solid)),
            _box.Deflate(BorderWidth / 2),
            CornerRadius,
            CornerRadius);

        foreach ((FormattedText text, Point location) in _texts)
        {
            context.DrawText(text, location);
        }
    }
}
