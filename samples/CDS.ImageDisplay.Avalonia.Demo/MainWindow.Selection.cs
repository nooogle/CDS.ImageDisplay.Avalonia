using System.Drawing;
using System.Globalization;
using Avalonia;
using Avalonia.Input;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Selection;

namespace CDS.ImageDisplay.Demo;

/// <content>
/// The left panel's selection tools, and the circle that the user draws in <see cref="ImageMouseMode.Custom"/>.
/// </content>
public partial class MainWindow
{
    // What the tools last reported during a drag, for the status line, or null to show the tool's own property, which
    // keeps the old selection until the drag ends. After Escape this holds that old selection, until the next drag or
    // change.
    private string? _draggedSelection;

    // The custom mode's circle, in image coordinates: its centre and a place on its edge. Null unless one is being
    // drawn.
    private (PointF Centre, PointF Edge)? _circle;


    private SelectionTool[] SelectionTools => [LeftPanel.RegionTool, LeftPanel.LineTool, LeftPanel.PointsTool];


    private SelectionTool? ActiveTool => LeftPanel.MouseMode switch
    {
        ImageMouseMode.Region => LeftPanel.RegionTool,
        ImageMouseMode.Line => LeftPanel.LineTool,
        ImageMouseMode.Points => LeftPanel.PointsTool,
        _ => null,
    };


    /// <summary>
    /// Connects the selection controls, the status line and the custom mode to the left panel.
    /// </summary>
    private void SetUpSelection()
    {
        // Otherwise the list keeps the keyboard focus, and the spacebar opens it again instead of panning.
        MouseModeChoice.DropDownClosed += (_, _) => LeftPanel.Focus();

        LockSelectionSwitch.IsCheckedChanged += (_, _) =>
        {
            foreach (SelectionTool tool in SelectionTools) { tool.IsLocked = LockSelectionSwitch.IsChecked == true; }
        };

        ShowSelectionSwitch.IsCheckedChanged += (_, _) =>
        {
            foreach (SelectionTool tool in SelectionTools) { tool.IsVisible = ShowSelectionSwitch.IsChecked == true; }
        };

        ClearSelectionButton.Click += (_, _) => ActiveTool?.Clear();

        LeftPanel.RegionTool.RegionDragging += (_, e) => ShowDragged(Describe(e.Region));
        LeftPanel.LineTool.LineDragging += (_, e) => ShowDragged(Describe(e.Line));
        LeftPanel.PointsTool.PointsDragging += (_, e) => ShowDragged(Describe(e.Points));

        // Not only the tools' Changed events, which leave out changes made in code.
        foreach (SelectionTool tool in SelectionTools) { tool.PropertyChanged += (_, _) => ShowDragged(null); }

        LeftPanel.PropertyChanged += OnLeftPanelPropertyChanged;

        LeftPanel.ImagePointerPressed += OnCustomPressed;
        LeftPanel.ImagePointerMoved += OnCustomMoved;
        LeftPanel.ImagePointerReleased += OnCustomReleased;
        LeftPanel.PaintOver += PaintCircle;

        // The end of every drag, even one with no release.
        LeftPanel.PointerCaptureLost += (_, _) =>
        {
            SetCircle(null);
            ShowDragged(null);
        };
    }


    private void OnLeftPanelPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BitmapDisplayPanel.MouseModeProperty)
        {
            ClearSelectionButton.IsEnabled = ActiveTool is not null;
            ShowDragged(null);
        }
    }


    private void OnCustomPressed(object? sender, ImagePointerEventArgs e)
    {
        if (LeftPanel.MouseMode == ImageMouseMode.Custom && !e.IsPanning && e.Button == MouseButton.Left)
        {
            SetCircle((e.ImagePosition, e.ImagePosition));
        }
    }


    private void OnCustomMoved(object? sender, ImagePointerEventArgs e)
    {
        if (!e.IsPanning && _circle is { } circle)
        {
            SetCircle((circle.Centre, e.ImagePosition));
        }
    }


    private void OnCustomReleased(object? sender, ImagePointerEventArgs e)
    {
        // Here too, because the capture is kept while another button is still held.
        if (!e.IsPanning && e.Button == MouseButton.Left)
        {
            SetCircle(null);
        }
    }


    /// <summary>
    /// Changes the circle and repaints it. Never call this from a paint hook.
    /// </summary>
    private void SetCircle((PointF Centre, PointF Edge)? circle)
    {
        if (_circle != circle)
        {
            _circle = circle;
            LeftPanel.InvalidateVisual();
        }
    }


    private void PaintCircle(object? sender, PanelPaintEventArgs e)
    {
        if (_circle is { } circle)
        {
            DemoOverlays.DrawCircle(LeftPanel, e.Context, circle.Centre, circle.Edge);
        }
    }


    private void ShowDragged(string? selection)
    {
        _draggedSelection = selection;
        UpdateStatus();
    }


    /// <summary>
    /// What the active tool has selected, or would if the drag in progress ended now. Empty if there is no tool or
    /// no selection.
    /// </summary>
    private string DescribeSelection() => _draggedSelection ?? LeftPanel.MouseMode switch
    {
        ImageMouseMode.Region => Describe(LeftPanel.RegionTool.Region),
        ImageMouseMode.Line => Describe(LeftPanel.LineTool.Line),
        ImageMouseMode.Points => Describe(LeftPanel.PointsTool.Points),
        _ => "",
    };


    private static string Describe(Rectangle? region) => region is { } r
        ? $"Region X {r.X}, Y {r.Y}, {r.Width} × {r.Height}"
        : "";


    private static string Describe(ImageLine? line) => line is { } l
        ? $"Line {Distance(l.Start, l.End).ToString("0.#", CultureInfo.CurrentCulture)} px"
        : "";


    private static string Describe(IReadOnlyList<PointF> points) => points.Count switch
    {
        0 => "",
        1 => "1 point",
        _ => $"{points.Count} points",
    };


    private static double Distance(PointF from, PointF to) => Math.Sqrt(
        Math.Pow((double)to.X - from.X, 2) + Math.Pow((double)to.Y - from.Y, 2));
}
