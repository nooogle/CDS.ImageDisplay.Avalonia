using Avalonia;
using Avalonia.Media;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// The settings that the selection tools of a <see cref="BitmapDisplayPanel"/> share. The panel creates its
/// own tools.
/// </summary>
/// <remarks>
/// For the UI thread only: using a tool from another thread throws <see cref="InvalidOperationException"/>.
/// </remarks>
public abstract class SelectionTool : AvaloniaObject
{
    /// <summary>
    /// Defines the <see cref="IsLocked"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsLockedProperty =
        AvaloniaProperty.Register<SelectionTool, bool>(nameof(IsLocked));


    /// <summary>
    /// Defines the <see cref="IsVisible"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> IsVisibleProperty =
        AvaloniaProperty.Register<SelectionTool, bool>(nameof(IsVisible), defaultValue: true);


    /// <summary>
    /// Defines the <see cref="LineColor"/> property.
    /// </summary>
    public static readonly StyledProperty<Color> LineColorProperty =
        AvaloniaProperty.Register<SelectionTool, Color>(nameof(LineColor), defaultValue: Color.DeepSkyBlue);


    /// <summary>
    /// Defines the <see cref="GrabDistance"/> property.
    /// </summary>
    public static readonly StyledProperty<double> GrabDistanceProperty =
        AvaloniaProperty.Register<SelectionTool, double>(
            nameof(GrabDistance),
            defaultValue: 10,
            validate: distance => distance is >= 0 and <= 100);


    private readonly Action _requestRepaint;


    /// <param name="requestRepaint">Repaints the panel. It must be safe to call while the panel is rendering.</param>
    private protected SelectionTool(Action requestRepaint) => _requestRepaint = requestRepaint;


    /// <summary>
    /// Whether the user is prevented from changing the selection. It is then drawn without handles. The
    /// default is <see langword="false"/>. The selection can still be set in code.
    /// </summary>
    public bool IsLocked
    {
        get => GetValue(IsLockedProperty);
        set => SetValue(IsLockedProperty, value);
    }


    /// <summary>
    /// Whether the selection is drawn. The default is <see langword="true"/>. The user cannot change a
    /// hidden selection.
    /// </summary>
    public bool IsVisible
    {
        get => GetValue(IsVisibleProperty);
        set => SetValue(IsVisibleProperty, value);
    }


    /// <summary>
    /// The colour of the lines and handles, which always have a black edge. The default is
    /// <see cref="Color.DeepSkyBlue"/>.
    /// </summary>
    public Color LineColor
    {
        get => GetValue(LineColorProperty);
        set => SetValue(LineColorProperty, value);
    }


    /// <summary>
    /// How near the pointer must be to part of the selection to grab it, in device-independent units, from
    /// 0 to 100. The default is 10.
    /// </summary>
    /// <exception cref="ArgumentException">The value is out of range.</exception>
    public double GrabDistance
    {
        get => GetValue(GrabDistanceProperty);
        set => SetValue(GrabDistanceProperty, value);
    }


    /// <summary>
    /// The size of the image as the panel's mapping methods see it, which includes
    /// <see cref="BitmapDisplayPanel.MapImageToDisplayScaleFactor"/>. Empty if there is no image.
    /// </summary>
    internal Size ImageSize { get; private set; }


    /// <summary>
    /// Whether the user can change the selection while the tool is in use.
    /// </summary>
    internal bool CanEdit => IsVisible && !IsLocked && !ImageSize.IsEmpty;


    /// <summary>
    /// Removes the selection.
    /// </summary>
    public abstract void Clear();


    /// <summary>
    /// Tells the tool the size of the image, or that there is none. The selection is kept while there is no
    /// image.
    /// </summary>
    internal void SetImageSize(Size size)
    {
        if (ImageSize == size) { return; }

        ImageSize = size;

        if (!size.IsEmpty) { FitSelectionToImage(); }
    }


    /// <summary>
    /// Draws the selection. The panel calls this only when it should be seen.
    /// </summary>
    /// <param name="context">What to draw on. It is clipped to the panel.</param>
    /// <param name="mapping">Where the image is.</param>
    /// <param name="panelSize">The size of the panel, in device-independent units.</param>
    internal abstract void Draw(DrawingContext context, OverlayMapping mapping, Avalonia.Size panelSize);


    /// <summary>
    /// Changes the selection as needed for an image of a new size, which <see cref="ImageSize"/> now has.
    /// </summary>
    private protected abstract void FitSelectionToImage();


    /// <summary>
    /// Asks for the panel to be repainted. Can be called while it is rendering.
    /// </summary>
    private protected void RequestRepaint() => _requestRepaint();


    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IsLockedProperty
            || change.Property == IsVisibleProperty
            || change.Property == LineColorProperty)
        {
            RequestRepaint();
        }
    }
}
