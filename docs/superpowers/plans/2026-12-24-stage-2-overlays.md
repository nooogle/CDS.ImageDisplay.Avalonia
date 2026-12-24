# Stage 2: Overlays and Paint Hooks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Shapes, text and a caption box drawn over the image from any thread, hooks for an app's own drawing, and a way to get the image with its overlays drawn on it.

**Architecture:** Each shape is an immutable internal record that draws itself through an `OverlayMapping`, which is an origin and a scale. The panel supplies one mapping for the screen and another for the full-resolution image, so both use the same drawing code. `OverlayManager` holds the shapes under a lock and asks its panel to repaint.

**Tech Stack:** .NET 10, Avalonia 12.2.2, OpenCvSharp5 5.1.0.20261220, MSTest 4.5.3, AwesomeAssertions 9.6.0, Avalonia.Headless with Skia. No new packages.

**Spec:** `docs/superpowers/specs/2026-12-24-imagedisplay-avalonia-design.md`, sections "Overlays", "Threads", "Coordinates" and "OpenCvSharp5 bridge".

**Scope:** step 2 of the spec's order of work. Selection tools, and packaging and release, get their own plans.

## Decided by Jon on 2026-12-24

These are now in the spec.

1. `OverlayManager` measures every position from pixel corners. The bridge adds the half pixel for OpenCvSharp types.
2. The text panel is styled through simple properties. The style classes stay internal.
3. Font sizes are in Avalonia units, not points.

## Approved by Jon with this plan on 2026-12-24

Jon approved this plan, including the six points below, and chose subagent-driven development to carry it out.
The spec was silent or loose on these points, and now includes them.

1. **Thin lines are moved by up to half a screen pixel to stay sharp.** On an unscaled screen, a one-unit line at a whole coordinate otherwise covers two pixels at half strength (tested). This applies to rectangles, crosshairs, and horizontal or vertical lines.
2. **The text panel's default sizes are 13 and 21 units**, about the size of WinForms' 10 and 16 points. Ten units would be hard to read. `AddText` keeps its default of 12, now in units.
3. **There is no `LineCap` enum and no `DashStyle.Custom`**, although the spec mentions both kinds of enum. No public method takes a line cap, and none can supply a custom dash pattern.
4. **In the exported image, one unit is one image pixel, whatever the screen.** The spec's "as they would appear at zoom 1" would otherwise give thicker lines on a Retina Mac than on a PC.
5. **A shape with a position or size that is not a finite number is skipped.** OpenCV gives these for empty contours, and drawing one fills the whole panel (tested).
6. **With no image, shapes are not drawn**, because they have no position. The text panel still is.

## Global Constraints

- Target `net10.0` only. Everything must build and run on macOS, Windows and Linux.
- Never modify `CDS.ImageDisplay`, `CDS.ImageDisplay.OpenCvSharp4` or `CDS.OpenCvSharpPlayground`. Copy from them.
- No namespace may contain `Avalonia` or a segment named exactly `OpenCvSharp`. New code goes in `CDS.ImageDisplay.Overlays`, `.Display` and `.OpenCv`.
- `CDS.ImageDisplay.Avalonia` must not reference OpenCvSharp.
- Image positions use `System.Drawing` types; positions on the control use Avalonia types. Overlay colours are `System.Drawing.Color`.
- Method names, parameter names and parameter order match WinForms' `OverlayManager`.
- Shape positions and sizes follow the image. Line widths, crosshair arms and gaps, and text are in Avalonia units and do not change with zoom.
- Overlays can be changed from any thread. The paint hooks and the exported image are for the UI thread only.
- British English in comments, docs and UI text. XML docs on all public members. File-scoped namespaces. No versions in `.csproj` files. Warnings are errors in Release.
- UI tests run inside `HeadlessTestSession.RunAsync`, call `PanelHost.Settle()` after each change, and never use fixed sleeps.
- Work on branch `feat/overlays`. Do not push without Jon's approval. `master` is protected, so this lands by PR.
- Commit messages end with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. A script draws the centre of an empty contour, so its position is NaN: that shape is missing, and everything else is still drawn (Task 1).
2. An app names a font that the computer lacks, such as Arial on Linux: another font is used and nothing fails (Task 1).
3. A camera thread replaces overlays flat out: the wheel and mouse must still respond (Task 3).
4. The image is cleared while overlays remain: they must not collect in the panel's corner (Task 3).
5. An app changes overlays from inside a paint hook: the window must keep drawing. Avalonia throws if a control is invalidated while rendering, and the window then stops drawing (tested) (Task 3).

## File Structure

`REF` means `../CDS.ImageDisplay/CDS.ImageDisplay.WinForms/Overlays`, relative to the repo root.

```
src/CDS.ImageDisplay.Avalonia/Overlays/
    DashStyle.cs  FontStyle.cs  TextPanelStdMsgTypes.cs    public enums
    OverlayMapping.cs                                      image to drawing surface, and snapping
    OverlayShapes.cs                                       the nine shape records and their base
    OverlayPens.cs                                         colours, dash patterns, immutable pens and brushes
    OverlayManager.cs                                      the public API and its locking
    OverlayTextPanel.cs                                    the caption box
src/CDS.ImageDisplay.Avalonia/Display/
    PanelPaintEventArgs.cs                                 argument of both hooks
    BitmapDisplayPanel.Overlays.cs                         Overlays, repaint requests, exported image
    BitmapDisplayPanel.Rendering.cs                        modified: hooks, then overlays
src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/OverlayManagerExtensions.cs
tests/CDS.ImageDisplay.Avalonia.Tests/Overlays/            ShapeCanvas.cs and one test class per task
```

---

### Task 1: Shapes

**Files:**
- Create: `Overlays/DashStyle.cs`, `FontStyle.cs`, `OverlayMapping.cs`, `OverlayPens.cs`, `OverlayShapes.cs`
- Test: `Overlays/ShapeCanvas.cs`, `Overlays/OverlayShapeTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum DashStyle { Solid, Dash, Dot, DashDot, DashDotDot }
[Flags] public enum FontStyle { Regular = 0, Bold = 1, Italic = 2, Underline = 4, Strikeout = 8 }

// Surface position = Origin + image position × Scale. RenderScaling is physical pixels per unit.
internal readonly record struct OverlayMapping(Avalonia.Point Origin, double Scale, double RenderScaling)
{
    Avalonia.Point Map(PointF point);  Avalonia.Rect Map(RectangleF rect);  double Map(float distance);
    double Snap(double position, double thickness);   // nearest position that puts the line's edge on a physical pixel
}
internal sealed record LineStyle(Color Color, float Width, DashStyle Dash);
internal abstract record OverlayShape { internal abstract void Draw(DrawingContext context, OverlayMapping mapping); }
// Lines: LineStyle. Fill: Color?.
RectangleShape(RectangleF Rect, LineStyle Lines, Color? Fill)
CircleShape(PointF Centre, float Radius, LineStyle Lines, Color? Fill)
EllipseShape(PointF Centre, float MajorAxis, float MinorAxis, float AngleDegrees, LineStyle Lines, Color? Fill)
RotatedRectangleShape(PointF Centre, float Width, float Height, float AngleDegrees, LineStyle Lines, Color? Fill)
DonutShape(PointF Centre, float SemiMajorAxis, float SemiMinorAxis, float Thickness, float StartAngle, float SweepAngle, float MajorAxisAngleDegrees, LineStyle Lines, Color? Fill)
LineShape(PointF Start, PointF End, LineStyle Lines)
PolygonShape(PointF[] Points, LineStyle Lines, Color? Fill)
CrosshairShape(PointF Centre, float Length, float CentreGap, LineStyle Lines)
TextShape(string Text, PointF Location, Color Color, double FontSize, string FontName, FontStyle FontStyle)

// Tests only: draws shapes on a black 100×100 RenderTargetBitmap.
internal static class ShapeCanvas { static Color[,] Draw(OverlayMapping mapping, params OverlayShape[] shapes); }   // indexed [x, y]
```

- [ ] **Step 1: Write the tests.** `Identity` is `new OverlayMapping(default, 1, 1)`. Lines are red, solid and 1 wide, and fills blue, unless stated. "Drawn" means not black.

| Test | Expected |
|---|---|
| `Rectangle_WholeCoordinates_HasSharpEdges` (10, 10, 20, 20), no fill | (10, 15), (30, 15), (15, 10), (15, 30) are pure red; (9, 15), (11, 15), (29, 15), (31, 15) are black |
| `Rectangle_NegativeSize_IsNotDrawn` | nothing drawn |
| `Circle_IsCentredOnItsPosition` centre (50, 50), radius 20, width 2 | rows 49 and 50: columns 29, 30, 69 and 70 are drawn; (50, 50) is black |
| `Ellipse_Angle90_SwapsTheAxes` (50, 50), axes 60 and 20, filled | (50, 25) is blue; (25, 50) is black |
| `RotatedRectangle_PositiveAngle_TurnsClockwise` (50, 50), 60×20, 30°, filled | (71, 62) is blue; (71, 37) is black |
| `Donut_FullSweep_IsARingWithNoSeam` semi-axes 30, thickness 10, filled | (80, 50) and (50, 20) are blue; (50, 50) is black |
| `Donut_Slice_RunsClockwiseFromTheXAxis` start 0, sweep 90 | (71, 71) is blue; (28, 28) is black |
| `Donut_SliceOfAnEllipse_UsesTrueAngles` semi-axes 40 and 20, thickness 10, sweep 45 | (70, 67), at about 40°, is blue; (65, 68), at about 50°, is black |
| `Donut_ThickerThanItsRadius_IsFilledToTheCentre` semi-axes 10, thickness 30 | (50, 50) is blue |
| `Line_Horizontal_IsOneSharpRow` (10, 50) to (60, 50) | (30, 50) is pure red; (30, 49) and (30, 51) are black |
| `Line_DashStyle_MatchesWinForms`, width 2, from (10, 50), 20 columns | `Dash` `######..######..####`, `Dot` `##..##..##..##..##..`, `DashDot` `######..##..######..`, `DashDotDot` `######..##..##..####` |
| `Polygon_TwoPoints_IsNotDrawn`, `Polygon_ThreePoints_IsFilled` | nothing drawn; an interior point is blue |
| `Crosshair_LeavesAGapAtItsCentre` (50.5, 50.5), length 10, gap 2 | (43, 50), (57, 50), (50, 43), (50, 57) are red; (50, 50), (36, 50), (64, 50) are black |
| `Crosshair_ScaledMapping_KeepsItsSize` mapping scale 10, centre (5.05, 5.05) | the same pixels as the test above |
| `Mapping_MovesAndScalesPositions` origin (10, 20), scale 2, filled rectangle (5, 5, 10, 10) | (25, 35) is blue; (15, 35) and (45, 35) are black |
| `Text_StartsAtItsLocation` "H" at (20, 20), size 24 | something is drawn, and nothing left of column 20 or above row 20 |
| `Text_UnknownFont_IsStillDrawn` font "No Such Font" | something is drawn |
| `NonFinite_PositionOrSize_IsNotDrawn` each shape, with NaN and with infinity in each position and size | nothing drawn, no exception |

- [ ] **Step 2: Run `dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests --filter "FullyQualifiedName~OverlayShapeTests"`.** Expected: build fails, `OverlayMapping` not found.
- [ ] **Step 3: Implement.** Where the tests leave a choice:
  - Base each `Draw` on the file of the same name in `REF`, leaving out `PixelAlign`, `MappingMode` and `Visible`.
  - `Snap` is `(Math.Floor(position*s - thickness*s/2 + 0.501) + thickness*s/2) / s`, where `s` is `RenderScaling`. The extra 0.001 stops rounding noise from moving the two edges of a rectangle differently. Use it for rectangle edges, crosshair centres, and the constant coordinate of a horizontal or vertical line.
  - Dash patterns, in line widths: `Dash` 3,1; `Dot` 1,1; `DashDot` 3,1,1,1; `DashDotDot` 3,1,1,1,1,1. Flat caps. Avalonia's own `DashStyle.Dash` is different, so do not use it.
  - Use `ImmutablePen`, `ImmutableSolidColorBrush` and `ImmutableDashStyle`, because shapes are created on any thread.
  - Draw rotated shapes with `PushTransform`.
  - GDI+ measures arc angles as true angles, not ellipse parameters. For angle θ on radii (a, b), the point is at parameter `atan2(a·sin θ, b·cos θ)`, kept in the same turn as θ. A sweep of 360° or more is two closed ellipses with the even-odd rule, not arcs, which would leave a line across the ring.
  - A `TextShape` creates its `FormattedText` on first use and keeps it: 2,000 new ones cost about 35 ms (tested).
- [ ] **Step 4: Run the same command.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: overlay shapes`.

---

### Task 2: Paint hooks

**Files:**
- Create: `Display/PanelPaintEventArgs.cs`
- Modify: `Display/BitmapDisplayPanel.Rendering.cs`
- Test: `Display/BitmapDisplayPanelPaintHookTests.cs`

**Interfaces:**
- Produces, on `BitmapDisplayPanel`: `event EventHandler<PanelPaintEventArgs>? PaintUnder` (after the background, before the image or hatch) and `PaintOver` (last of all). `public sealed class PanelPaintEventArgs : EventArgs { public DrawingContext Context { get; } }`, with an internal constructor.

- [ ] **Step 1: Write the tests**, using a grey 100×50 image fitted in a 200×200 panel, so that it covers rows 50 to 149:
  - `PaintUnder_IsBehindTheImage`: the handler fills the bounds with red; (100, 20) is red and (100, 100) is grey.
  - `PaintOver_IsInFrontOfTheImage`: the same handler; both are red.
  - `PaintOver_MappedPosition_LandsOnTheImage` at scales 1, 1.5 and 2: fill `MapImageToDisplay(new RectangleF(10, 10, 20, 20), TopLeft)` with red; the image positions (11, 11) and (29, 29) are red, and (8, 8) and (32, 32) are grey.
  - `NoImage_BothHooksAreRaised`, once each per paint.
  - `PaintOver_OutsideThePanel_IsClipped`: with the panel in the left half of a wider window, a handler that fills twice the panel's width does not colour the right half.
- [ ] **Step 2: Run them.** Expected: build fails, `PaintUnder` not found.
- [ ] **Step 3: Implement.** The docs must say that `Context` is in panel units and valid only during the event, that `InvalidateVisual()` asks for a repaint, and that an exception from a handler stops the window drawing.
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: paint hooks`.

---

### Task 3: Overlay manager

**Files:**
- Create: `Overlays/OverlayManager.cs`, `Display/BitmapDisplayPanel.Overlays.cs`
- Modify: `Display/BitmapDisplayPanel.Rendering.cs`
- Test: `Overlays/OverlayManagerTests.cs`

**Interfaces:**
- Consumes: the shapes and `OverlayMapping`; `PaintOver`, to count paints in tests.
- Produces: `public OverlayManager Overlays { get; }` on the panel, readable from any thread, and:

```csharp
public sealed class OverlayManager
{
    internal OverlayManager(Action requestRepaint);
    public bool Enabled { get; set; }   // true
    public IDisposable BeginUpdate();
    public void AddRectangle(RectangleF rect, Color? lineColor = null, float lineWidth = 1f, Color? fillColor = null, DashStyle lineStyle = DashStyle.Solid);
    // AddCircle, AddEllipse, AddRotatedRectangle, AddDonut, AddLine, AddPolygon and AddCrosshair: signatures exactly as in REF/OverlayManager.cs.
    public void AddText(string text, PointF location, Color? color = null, double fontSize = 12, string fontName = "Arial", FontStyle fontStyle = FontStyle.Regular);
    public void Clear();  public void ClearShapes();
    internal object Gate { get; }  internal void NotifyChanged();
    internal void DrawShapes(DrawingContext context, OverlayMapping mapping);
}
```

- [ ] **Step 1: Port `../CDS.ImageDisplay/UnitTests/Overlays/OverlayManagerTests.cs`** to `PanelHost`: the two `BeginUpdate` tests, `Enabled_False…` and `Clear…` (shapes only until Task 4). Drop those about attaching, disposing and several managers. Add:
  - `AddRectangle_AtScale_HasSharpEdges` at 1, 1.5 and 2: line width 2 gives a run of exactly 2 × scale pure red physical pixels.
  - `Shapes_AfterZoomAndPan_StayOnTheImage`: a filled rectangle's corners match `MapImageToDisplay` within one physical pixel.
  - `AddCrosshair_AtAPositionFromMapDisplayToImage_IsUnderThePointer`: at zoom 20, within one physical pixel.
  - `MapImageToDisplayScaleFactor_AppliesToShapes`: with 0.5, a shape at (100, 50) is drawn over image position (50, 25).
  - `AddShapes_ManyFromWorker_RepaintOnce`: 1,000 circles before `Settle()` raise `PaintOver` once at most, and the last is drawn.
  - `ReplaceShapes_FloodFromWorker_DoesNotStarveInput`: as `SetImage_FloodFromUIQueue_DoesNotStarveInput` in `BitmapDisplayPanelThreadingTests.cs`, with `BeginUpdate`, `Clear` and `AddCircle` in the loop.
  - `AddShape_InsideAPaintHook_IsDrawnInTheNextFrame`: a `PaintOver` handler adds one shape, once; nothing throws, and after `Settle()` it is drawn.
  - `NoImage_ShapesAreNotDrawn`: add a filled circle at (0, 0), then `ClearImage()`; (0, 0) shows the hatch. A new image shows the circle again.
  - `AddPolygon_ArrayChangedAfterwards_KeepsTheOriginalPoints`.
  - `Add_InvalidArgument_ThrowsToTheCaller`: `ArgumentNullException` for null points, text or font name; `ArgumentException` for an empty font name; `ArgumentOutOfRangeException` for a line width that is negative or not finite, and for a font size that is not between 1 and 10,000.
  - `AddLine_ZeroWidth_IsOneUnitWide`, as in GDI+.
- [ ] **Step 2: Run them.** Expected: build fails, `OverlayManager` not found.
- [ ] **Step 3: Implement the manager** from `REF/OverlayManager.cs`, keeping its lock, frozen copy and nested scopes. Replace the component, dispatcher and panel members with `requestRepaint`. Line colour and text colour default to red. Copy its XML docs but correct two things: widths, arms and text are in device-independent units, not image pixels, and positions are measured from pixel corners.
- [ ] **Step 4: Implement the panel's side.**
  - Draw order: background, `PaintUnder`, image or hatch, overlays, `PaintOver`.
  - Take the mapping from `MapImageToDisplay(PointF.Empty, DisplayPixelAlign.TopLeft)` and `MapImageToDisplay(1f)`, so that it includes the rounding to whole physical pixels at zoom 1.
  - A repaint request calls `InvalidateVisual` directly on the UI thread, unless the panel is rendering. Otherwise it posts one at `DispatcherPriority.Background`, with at most one waiting. Clear the "waiting" flag before invalidating.
- [ ] **Step 5: Run the whole test project three times.** Expected: all pass each time.
- [ ] **Step 6: Commit** `feat: overlay manager, usable from any thread`.

---

### Task 4: Text panel

**Files:**
- Create: `Overlays/OverlayTextPanel.cs`, `Overlays/TextPanelStdMsgTypes.cs`
- Modify: `Overlays/OverlayManager.cs`, `Display/BitmapDisplayPanel.Rendering.cs`
- Test: `Overlays/OverlayTextPanelTests.cs`

**Interfaces:**
- Consumes: `OverlayManager.Gate`, `NotifyChanged`.
- Produces: `public OverlayTextPanel TextPanel { get; }` on `OverlayManager`; `TextPanelStdMsgTypes`, unchanged from `REF`; and:

```csharp
public sealed class OverlayTextPanel
{
    // Any thread. Defaults in brackets.
    public Color BackgroundColor { get; set; }  // [Color.FromArgb(192, Color.Navy)]
    public Color BorderColor { get; set; }      // [Black]
    public Color TitleColor { get; set; }    public double TitleFontSize { get; set; }     // [WhiteSmoke, 21]
    public Color InfoColor { get; set; }     public double InfoFontSize { get; set; }      // [WhiteSmoke, 13]
    public Color SuccessColor { get; set; }  public double SuccessFontSize { get; set; }   // [LightGreen, 13]
    public Color WarningColor { get; set; }  public double WarningFontSize { get; set; }   // [LightGoldenrodYellow, 13]
    public Color ErrorColor { get; set; }    public double ErrorFontSize { get; set; }     // [LightCoral, 13]
    // AddText, both AddPaddedMessage overloads, AddBlankLine and Clear: signatures exactly as in REF/OverlayTextPanel.cs.
    internal void Draw(DrawingContext context, double panelWidth);
}
```

- [ ] **Step 1: Write the tests**, in a 200×200 panel with an opaque blue background and border colour:
  - `AddText_DrawsABoxInTheTopLeftCorner`: (12, 25) is blue; (5, 25) and (12, 5) are not.
  - `Box_AfterZoomAndPan_DoesNotMove`.
  - `NoLines_OrOnlyBlankLines_DrawNothing`.
  - `NoImage_BoxIsStillDrawn`.
  - `LongLine_WrapsInsideThePanel`: 40 five-letter words; (195, 25) is not blue, and the box is taller than for one short line.
  - `ErrorColor_Changed_RecoloursExistingLines`: pure green, at size 40 so that strokes are solid; a pure green pixel appears inside the box.
  - `FontSize_OutOfRange_Throws`: the same limits as `AddText`.
  - `BeginUpdate_CoversLinesAndStyle`: a line and `BackgroundColor` changed in a scope appear only when it closes.
  - `Clear_OnTheManager_RemovesLinesToo`, and `ClearShapes_KeepsLines`.
  - `AddPaddedMessage_PadsTheFields`: "a" padded to 4, then "b", draws the same frame as `AddText("a   b", type)`.
- [ ] **Step 2: Run them.** Expected: build fails, `OverlayTextPanel` not found.
- [ ] **Step 3: Implement** from `OverlayTextPanel.cs` and `TextPanel.cs` in `REF`. Text starts at (15, 15) and wraps at the larger of 100 and the panel's width less 30. The box extends 6 beyond the text, with corners of radius 9 and a border 1 wide. The font is Arial. A blank line is as tall as a title, as in WinForms. Keep the style in one immutable record, so that `BeginUpdate` can freeze it with the lines. Draw it after the shapes, and skip it when `Enabled` is false.
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: text panel for captions and results`.

---

### Task 5: Image with overlays

**Files:**
- Modify: `Display/BitmapDisplayPanel.Overlays.cs`
- Test: `Overlays/RenderImageWithOverlaysTests.cs`

**Interfaces:**
- Consumes: `OverlayManager.DrawShapes`, `OverlayMapping`.
- Produces: `public Avalonia.Media.Imaging.Bitmap? RenderImageWithOverlays()` on the panel. It returns null if there is no image. The caller owns the result.

- [ ] **Step 1: Write the tests:**
  - `NoOverlays_IsPixelExact`: an opaque 7×5 `Bgra32` image of distinct colours comes back identical, with `PixelSize` 7×5 and 96 dpi.
  - `GreyImage_IncludesThePalette`: grey 255 under `HighlightSaturated` is pure red.
  - `Shapes_IgnoreZoomPanAndScreenScale`: at zoom 5, panned and at screen scale 2, a rectangle of line width 1 is one image pixel wide.
  - `ScaleFactor_AppliesToShapes`: with 0.5, a shape at (100, 50) is at (50, 25).
  - `TextPanelAndPaintHooks_AreLeftOut`, and `EnabledFalse_LeavesOutShapes`.
  - `Text_HasNoColouredFringes`: white text on a grey image gives only pixels with equal red, green and blue.
  - `Result_AfterTheNextImage_IsUnchanged`.
  - `NoImage_ReturnsNull`, and `FromWorker_Throws` with `InvalidOperationException`.
- [ ] **Step 2: Run them.** Expected: build fails, method not found.
- [ ] **Step 3: Implement** with a 96 dpi `RenderTargetBitmap`: the image with interpolation `None`, then the shapes with mapping `(default, MapImageToDisplayScaleFactor, 1)` and `TextRenderingMode.Antialias`, through `PushTextOptions`. The docs should say that, because the result is premultiplied, the colour of a partly transparent pixel is kept less precisely: it can change by one level at half transparency, and by more the more transparent it is. Opaque pixels are exact (tested). A 12,000×9,000 image takes about 0.2 s (tested).
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: full-resolution image with its overlays`.

---

### Task 6: OpenCvSharp5 overloads

**Files:**
- Create: `src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/OverlayManagerExtensions.cs`
- Test: `OpenCv/OverlayManagerExtensionsTests.cs`

**Interfaces:**
- Consumes: the public `OverlayManager`; `ToPixelCornerPointF`, `ToDrawingPointF`, `ToDrawingRectangle`, `ToDrawingRectangleF`.
- Produces, in `CDS.ImageDisplay.OpenCv`: the 14 overloads in `../CDS.ImageDisplay.OpenCvSharp4/CDS.ImageDisplay.OpenCvSharp4/OverlayManagerExtensions.cs`, with the same names and parameters, except that `fontSize` is `double`.

- [ ] **Step 1: Write the tests.** For each overload, draw it on one panel at zoom 10, draw the core call on another, and check that the frames are identical and not empty:

| Overload | Core position for input (3, 4) |
|---|---|
| `AddCircle`, `AddCrosshair`, `AddLine`, `AddPolygon` with `Point` and `Point2f` | (3.5, 4.5) |
| `AddEllipse`, `AddRotatedRectangle` with `RotatedRect` | centre (3.5, 4.5) |
| `AddRectangle` with `Rect` and `Rect2f` | (3, 4) |
| `AddText` with `Point` and `Point2f` | (3, 4) |

  Also `NullManager_Throws` and `NullPoints_Throws`, both with `ArgumentNullException`, and `FilledContour_CoversItsPixels`: `Cv2.FindContours` on a mask with one filled 5×5 square, drawn as a polygon at zoom 10, passes through the centres of the square's corner pixels.
- [ ] **Step 2: Run them.** Expected: build fails, no matching overload.
- [ ] **Step 3: Implement.** The docs of each overload must say whether half a pixel is added.
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: draw OpenCvSharp5 results as overlays`.

---

### Task 7: Demo and docs

**Files:**
- Modify: `MainWindow.axaml`, `MainWindow.axaml.cs`, `LiveFeed.cs` and `DemoImages.cs` in the demo; `README.md`; `CLAUDE.md`
- Create: `samples/CDS.ImageDisplay.Avalonia.Demo/DemoOverlays.cs`
- Test: `Demo/DemoWindowTests.cs`

**Interfaces:**
- Consumes: the public API of both libraries. `DemoImages.DrawLiveFrame` now returns the ball's centre as an OpenCvSharp `Point`, and `LiveFeed`'s `show` callback receives it as a third argument.

- [ ] **Step 1: Write the tests:**
  - `Overlays_SwitchedOff_AreNotDrawn`: `OverlaySwitch` sets `LeftPanel.Overlays.Enabled`. It starts on.
  - `Live_OverlaysFollowTheBall`: the left panel's image with overlays differs from the image alone near the ball's centre.
  - `OpenedFile_ClearsTheTestImagesOverlays`.
  - `HooksSwitch_DrawsTheGrid`: turning `HooksSwitch` on changes the left panel's frame. It starts off.
  - `SaveAsync_WritesAPngOfTheImageAndItsOverlays`: `internal Task SaveAsync(Func<Task<Stream>> openWrite)` writes a file that OpenCV reads back at the left image's size, with an overlay on it.
- [ ] **Step 2: Run them.** Expected: build fails, `OverlaySwitch` not found.
- [ ] **Step 3: Extend the demo.**
  - The test image shows one of each shape, each with a text label, and every dash style.
  - Live mode draws a circle, a crosshair and a caption with the frame number from the worker thread, inside `BeginUpdate`.
  - "Paint hooks" draws a shadow behind the image and a grid line every 100 image pixels over it.
  - "Save…" saves the left image with its overlays as a PNG. Errors go to the existing error bar.
- [ ] **Step 4: Run the whole test project, then `dotnet build -c Release`.** Expected: all pass, no warnings.
- [ ] **Step 5: Update the docs.**
  - `README.md`: an "Overlays" section with an example using `BeginUpdate` from a worker, the pixel-corner rule, the units, paint hooks and `RenderImageWithOverlays`. Note that `DashStyle` and `FontStyle` clash with `Avalonia.Media`'s if both namespaces are imported, and show the alias. Remove "Overlays" from what is planned.
  - `CLAUDE.md`: the `Overlays/` folder, the half-pixel rule, and that nothing may be invalidated during `Render`.
- [ ] **Step 6: Run the demo on this Mac**: `dotnet run --project samples/CDS.ImageDisplay.Avalonia.Demo`. Ask Jon to check:
  - lines and text look sharp and keep their size while zooming;
  - in live mode the circle stays on the ball closely enough;
  - the text panel is a comfortable size to read;
  - a saved PNG looks right in Preview.
- [ ] **Step 7: Commit** `feat: demo and docs for overlays`.

## Known limits, left on purpose

- An image set on a worker is shown when the UI thread is free, but its overlays are read at each paint. A frame can therefore briefly show new overlays on the previous image, as in WinForms. If Jon finds this distracting in live mode, raise it before changing anything.
- Circles and ellipses with a radius of about a million units on screen are drawn wrongly by Skia (tested: exact at 300,000). That takes a radius of 5,000 image pixels at a zoom of 200 on an unscaled screen.
- Overlays are anti-aliased unless the app sets `RenderOptions.EdgeMode` to `Aliased` on a parent control. The panel cannot override that (tested).

## After Stage 2

- Ask Jon to approve pushing `feat/overlays` and opening a PR. Stage 2 is not finished until CI passes on macOS, Windows and Linux.
- Write the plan for stage 3, selection tools.
