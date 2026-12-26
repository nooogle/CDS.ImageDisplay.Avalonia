# Stage 3: Selection Tools Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** The user can select a region, a line or numbered points on the image, and an app can handle the pointer itself in image coordinates.

**Architecture:** `BitmapDisplayPanel.MouseMode` chooses who gets a left drag: the view, one of three tools, or the app. Each tool is an `AvaloniaObject` that owns its selection, its drag and its drawing, and works in image coordinates through `OverlayMapping`. The panel only routes input, supplies the mapping and image size, and draws.

**Tech Stack:** .NET 10, Avalonia 12.2.2, OpenCvSharp5 5.1.0.20261220, MSTest 4.5.3, AwesomeAssertions 9.6.0, Avalonia.Headless with Skia. No new packages.

**Spec:** `docs/superpowers/specs/2026-12-24-imagedisplay-avalonia-design.md`, sections "Selection tools", "View", "Coordinates", "Threads" and "Testing".

**Scope:** step 3 of the spec's order of work. Not included: multiple regions, freehand annotations, packaging.

"(tested)" marks Avalonia or .NET behaviour checked by experiment on this Mac, headless, on 2026-12-24.

## Approved by Jon with this plan on 2026-12-24

Jon approved this plan, including the 18 points below, to be carried out with subagent-driven development.
The spec was silent or loose on these points; Task 1 adds them to it. **[differs]** marks a change from the Playground or WinForms.

**API**

1. **Names.** The tools are `panel.RegionTool`, `panel.LineTool` and `panel.PointsTool`, holding `Region`, `Line` and `Points`. Their events are `RegionDragging` and `RegionChanged`, and likewise for the others. The enum stays `ImageMouseMode`, with `SingleRoi` renamed `Region` and `MultiRoi` dropped. **[differs]**
2. **Avalonia properties.** `MouseMode`, each tool's selection, and `IsLocked`, `IsVisible`, `LineColor` and `GrabDistance`. All can be bound, so a check box can lock a tool in XAML.
3. **UI thread only.** The Playground lets any thread set a selection. The spec's "Threads" section already rules that out here. **[differs]**

**Positions**

4. **Regions are whole pixels; lines and points are fractional.** A region is for cropping. A whole-numbered line end would always be a pixel corner, so it could never be at a pixel's centre. **[differs: lines were whole]**
5. **Points and line ends are measured from pixel corners**, like everything else here. The bridge converts them under explicit names. **[differs: the Playground's points use pixel centres]**
6. **Nothing leaves the image.** Points and line ends stay within 0 ≤ x < width, so the pixel under one always exists. Moving a region or line stops at the edge and keeps its size; in WinForms it is cut or bent. **[differs]**
7. **A new image of another size clips the region and line**, with no `Changed` event. Points outside it are kept but not drawn. All survive `ClearImage`. As in the Playground, except that **a point's number is always its place in the list**, not its place among the visible ones. **[differs]**

**Mouse and keyboard**

8. **A press becomes a drag after 3 units of movement**, so a shaky click changes nothing. Clicking away from a region or line clears it, as WinForms does for regions. **[differs: WinForms has no threshold, and a click there left a zero-length line]**
9. **The selection changes only when the drag ends.** Until then the property keeps its old value and `Dragging` events carry the new one. Only the new shape is drawn, not both. **[differs]**
10. **What stops a drag.** Escape, lost capture, a new image size, or a change of mode, lock, visibility or selection from code all cancel it and keep the old selection. A new image of the same size does not, so live video works. The Playground keeps the changed points when a drag is interrupted. **[differs]**
11. **Keyboard focus.** The panel can take focus only while a mode other than `None` is on, and takes it only on a left press or by Tab. The spacebar works without focus, by watching the window's keys.
12. **Hidden tools cannot be edited**, and locked ones lose their handles. In both cases the left button pans. **[differs: WinForms edits a hidden region]**
13. **Arrow keys** move a region by 1 pixel, or 10 with Ctrl or ⌘ (macOS uses Ctrl+arrows itself). Shift resizes instead. They stop at the image's edge and at 1 pixel. Only regions use them, as in the spec.

**Drawing**

14. **Order:** image, overlays and text panel, selections, then `PaintOver`. Selections stay out of `RenderImageWithOverlays`, and neither `Overlays.Opacity` nor `Overlays.Enabled` affects them.
15. **One look for all tools:** a solid blue line, 2 wide, with a black edge, as the Playground's points have. WinForms' translucent green is hard to see on many photos. `LineColor` changes the blue. **[differs]**
16. **The region and line show only in their own mode; points show in every mode**, as in the Playground.

**Events**

17. **Pointer events are raised in every mode**, as in the Playground, but only `Custom` gives the app the left button.
18. **Handlers may change anything**, including the selection, mode and image. Changing the selection inside a `Dragging` handler cancels the drag, so an app cannot constrain a drag in progress; it can adjust the result in `Changed`.

**Pixel readout:** `TryGetPixel` is enough. One trap needs a line in its docs: it takes real image pixels, so when `MapImageToDisplayScaleFactor` is not 1, a position from `MapDisplayToImage` must be multiplied by that factor first.

**Changed after the review of PR #3**, with Jon's approval. Where the tasks below differ, these win:

- A press takes the nearest point; the last one wins only a tie. It takes the nearer end of a line, and the middle third
  of a line always moves all of it.
- Point 4: a point or line end that the user places snaps to the centre of the pixel, and a whole line moves by whole
  pixels. Positions set from code stay exact.
- A drag that stays beside the image draws nothing and keeps the old selection.
- `PublishView` gives the tools the image size before it sets the properties, not after.
- When the app takes its `Focusable` value away, the mode decides again.
- With a scale factor, a selection can reach a few pixels past the full-size image. This is documented, not fixed; a
  setting for the full size is in the spec's "Later" list.

## Who gets each gesture

| Gesture | None | Region | Line | Points | Custom |
|---|---|---|---|---|---|
| Left drag | pan | draw, move or resize | draw, move or move one end | add or move a point | app |
| Left click | – | clears, if off the region | clears, if off the line | adds, if on the image and off a point | app |
| Right click | – | – | – | removes a point | app is told |
| Space + left drag | pan | pan | pan | pan | pan |
| Wheel, two-finger scroll, pinch | zoom | zoom | zoom | zoom | zoom |
| Arrows | – | nudge or resize | – | – | – |
| Escape | – | cancels a drag | cancels a drag | cancels a drag | – |

- On a trackpad, press-drag or three-finger drag is a left drag, and a two-finger click is a right click.
- `IsViewLocked` stops panning and zooming only. Space + drag on a locked view does nothing.
- Left drag also pans if the tool is locked or hidden, and in Points when the press is beside the image.
- A right click that removes a point does not open the panel's context menu. Any other right click does.
- The spacebar is read when the button goes down. Pressing or releasing it later in the drag changes nothing.

## Global Constraints

- Target `net10.0` only. Everything must build and run on macOS, Windows and Linux.
- Never modify `CDS.ImageDisplay`, `CDS.ImageDisplay.OpenCvSharp4` or `CDS.OpenCvSharpPlayground`. Copy from them.
- No namespace may contain `Avalonia` or a segment named exactly `OpenCvSharp`. New code goes in `CDS.ImageDisplay.Selection`, `.Display` and `.OpenCv`.
- `CDS.ImageDisplay.Avalonia` must not reference OpenCvSharp.
- Image positions use `System.Drawing` types; positions on the control use Avalonia types. Selection colours are `System.Drawing.Color`.
- Line widths, handles, markers, numbers, the grab distance and the drag threshold are in Avalonia units and do not change with zoom.
- Selection tools are for the UI thread only. Using one from another thread throws `InvalidOperationException`.
- Never invalidate during `Render`. Tools ask for a repaint only through the panel's `RequestOverlayRepaint`.
- British English in comments, docs and UI text. XML docs on all public members. File-scoped namespaces. No versions in `.csproj` files. Warnings are errors in Release.
- UI tests run inside `HeadlessTestSession.RunAsync`, call `PanelHost.Settle()` after each change, and never use fixed sleeps.
- Every shell that runs `dotnet` first needs `export PATH="/opt/homebrew/opt/dotnet@10/bin:$PATH" DOTNET_ROOT="/opt/homebrew/opt/dotnet@10/libexec"`.
- Work on branch `feat/selection-tools`, created from `docs/stage-3-plan` so that it includes this plan. Do not push without Jon's approval. `master` is protected, so this lands by PR.
- Commit messages end with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. The keyboard focus is on a toolbar button or text box when the user holds Space and drags on the image: it pans, and the button is not clicked (Task 1).
2. An app sets `new Rectangle(10, 10, int.MaxValue, int.MaxValue)`, meaning "to the edge": it is clipped, not lost. `Rectangle.Intersect` overflows and returns empty (tested) (Task 2).
3. Positions come from a full-size image shown at half size, with `MapImageToDisplayScaleFactor` 0.5: the tools reach the whole image, not a quarter of it (Task 2).
4. Live frames of one size keep arriving while the user drags: the drag carries on (Task 3).
5. A handler clears the image, changes the mode or sets the selection in the middle of a drag: nothing throws, and the panel can still be used (Task 3).

## File Structure

`PG` means `../CDS.OpenCvSharpPlayground/src/CDS.OpenCvSharpPlayground.Controls`, `PGT` its tests in `../CDS.OpenCvSharpPlayground/tests/CDS.OpenCvSharpPlayground.Controls.Tests`, and `REF` means `../CDS.ImageDisplay/CDS.ImageDisplay.WinForms`, all relative to the repo root.

```
src/CDS.ImageDisplay.Avalonia/Selection/
    ImageMouseMode.cs                       public enum
    ImagePointerEventArgs.cs                pointer events in image coordinates
    SelectionTool.cs                        base: settings, one drag's life, repaint requests
    SelectionDrawing.cs                     edged lines, handles and markers
    RegionTool.cs  LineTool.cs  PointsTool.cs
    ImageLine.cs                            a line's two ends
    SelectionEventArgs.cs                   the three tools' event arguments
src/CDS.ImageDisplay.Avalonia/Display/
    BitmapDisplayPanel.Selection.cs         MouseMode, the tools, focus, spacebar, keys, cursor, drawing
    BitmapDisplayPanel.Input.cs             modified: who gets a press
    BitmapDisplayPanel.Rendering.cs         modified: selections after overlays
    BitmapDisplayPanel.cs                   modified: tells the tools the image size; TryGetPixel docs
src/CDS.ImageDisplay.Avalonia/Overlays/OverlayMapping.cs         modified: the inverse mapping
src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/DrawingConversionExtensions.cs   modified
tests/CDS.ImageDisplay.Avalonia.Tests/Selection/   MouseModeTests, RegionToolTests, RegionToolInputTests,
                                                   LineToolTests, PointsToolTests
```

Unless a test says otherwise, tests use a black 100×100 image filling a 200×200 panel, so one image pixel is two units. "Drag a → b" means press at a, move to b in two steps, and release, in panel units. `PanelHost`'s window needs the held buttons passed as `RawInputModifiers`, or a second button looks like a new press (tested).

---

### Task 1: Mouse mode, pointer events and the spacebar

**Files:**
- Create: `Selection/ImageMouseMode.cs`, `Selection/ImagePointerEventArgs.cs`, `Display/BitmapDisplayPanel.Selection.cs`
- Modify: `Display/BitmapDisplayPanel.Input.cs`, `Display/BitmapDisplayPanel.cs` (attach and detach), the spec
- Test: `Selection/MouseModeTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum ImageMouseMode { None, Region, Line, Points, Custom }

public sealed class ImagePointerEventArgs : EventArgs   // internal constructor
{
    public PointF ImagePosition { get; }       // as MapDisplayToImage; may be outside the image
    public Point Pixel { get; }                // System.Drawing; ImagePosition rounded down
    public bool IsOverImage { get; }           // false when there is no image
    public MouseButton Button { get; }         // None for a move
    public bool IsPanning { get; }             // this drag is for the view: a Custom handler should ignore it
    public PointerEventArgs PointerEvent { get; }
}

// On BitmapDisplayPanel
public static readonly StyledProperty<ImageMouseMode> MouseModeProperty;   // None; validate: Enum.IsDefined
public ImageMouseMode MouseMode { get; set; }
public event EventHandler<ImagePointerEventArgs>? ImagePointerPressed, ImagePointerMoved, ImagePointerReleased;

// Private, for Tasks 3 to 5
enum DragKind { None, Pan, Tool, Custom }
```

- [ ] **Step 1: Add the approved points above to the spec**, under "Selection tools", "View" and "Threads", each marked "(Decided 2026-12-24.)".
- [ ] **Step 2: Write the tests.**

| Test | Expected |
|---|---|
| `MouseMode_DefaultsToNone`, `MouseMode_Undefined_Throws` | `None`; `ArgumentException` for `(ImageMouseMode)99` |
| `Custom_LeftDrag_BelongsToTheApp` | `PaintRect` unchanged; pressed, moved and released are raised, `IsPanning` false |
| `Custom_DragBeyondThePanel_KeepsReporting` | moves to (−50, 100) arrive with `IsOverImage` false |
| `Custom_AnotherButtonDuringTheDrag_IsReportedAsItself`: left down, right down, right up, left up | Pressed(Left), Pressed(Right), Released(Right), Released(Left); the view does not move |
| `Custom_ReleaseWasLost_IsReportedAtTheNextMove`: left down, then a move with no button held | Released(Left) before Moved |
| `LeavingCustomDuringADrag_GivesTheButtonBack` | `PointerCaptureLost` is raised; the next left drag pans |
| `Events_CarryImagePositions` at scales 1, 1.5 and 2: pointer at (61, 81) | `ImagePosition` within 0.01 of (30.5, 40.5); `Pixel` (30, 40) |
| `Events_BesideTheImage`: 4×80 image, pointer at (1, 1) | `IsOverImage` false |
| `Events_NoImage_AreStillRaised` | `IsOverImage` false |
| `Events_InNoneMode_AreRaised_AndTheDragPans` | `IsPanning` true from press to release |
| `Space_MakesACustomDragPan` | the image moves by the drag; `IsPanning` true |
| `Space_LockedView_DoesNothing` | the view does not move; `IsPanning` true |
| `Space_ReleasedDuringTheDrag_KeepsPanning`, `Space_PressedDuringTheDrag_ChangesNothing` | as named |
| `Space_WithFocusOnAButton_PansAndDoesNotClickIt`, also for `ToggleButton` and `TextBox` | pans; `Click` count 0 after Space is released; the panel has focus |
| `Space_WindowDeactivated_IsForgotten` | after raising `Deactivated`, a Custom drag belongs to the app |
| `Focus_NoneMode_ClickLeavesItAlone` | the text box keeps focus |
| `Focus_OtherModes_OnlyALeftPressTakesIt` | mode change, hover, wheel, right click and `SetImage` leave the text box focused; a left press does not |
| `Focusable_SetByTheApp_IsRespected`: true with `None`, false with `Custom`, false from a style | the app's value each time |
| `ViewLockedDuringACustomDrag_DoesNotEndIt` | moves are still reported to the app |
| `ClosedPanel_CanBeCollected` | as `ViewSource_ClosedFollower_CanBeCollected`; the window's key handlers must not keep the panel alive |

- [ ] **Step 3: Run `dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests --filter "FullyQualifiedName~MouseModeTests"`.** Expected: build fails, `ImageMouseMode` not found.
- [ ] **Step 4: Implement.** Where the tests leave a choice:
  - **Who gets a left press:** Space held → `Pan`; `Custom` → `Custom`; otherwise the active tool if it wants it (Tasks 3 to 5) → `Tool`; otherwise `Pan`. A `Pan` still needs an image and an unlocked view. Until Task 3, `Region`, `Line` and `Points` pan.
  - A left press that starts a drag captures the pointer and sets `Handled`. `IsViewLocked` now ends only a `Pan`; a mode change ends only `Tool` and `Custom`.
  - **Focus:** override `FocusableProperty`'s metadata for the panel with a coerce function that returns the app's value if `IsSet(FocusableProperty)`, otherwise `MouseMode != None`. Call `CoerceValue` when the mode changes. Avalonia then moves the focus on a left press by itself, even a handled one, and never on a right press (tested).
  - **Spacebar:** while attached, listen for `KeyDown` and `KeyUp` on the `TopLevel` with `RoutingStrategies.Tunnel` and `handledEventsToo`. This sees Space wherever the focus is (tested). Forget it on detach and on `WindowBase.Deactivated`. Never mark it handled there. In the panel's own `OnKeyDown`, which runs only with focus, mark it handled in every mode but `None`.
  - The press moves the focus to the panel, so a focused button is not clicked when Space comes up (tested). That is why Space needs no other protection.
  - **Second buttons:** Avalonia reports a button pressed or released while another is held as a move, with the change in `PointerUpdateKind` (tested). Turn it back into the right event.
  - Raise the image pointer events last, after the panel has done its own work.
  - The docs of `ImagePointerPressed` must say that a drag can also end without a release, with `PointerCaptureLost`.
- [ ] **Step 5: Run the whole test project.** Expected: all pass.
- [ ] **Step 6: Commit** `feat: mouse modes and pointer events in image coordinates`.

---

### Task 2: Region, set from code

**Files:**
- Create: `Selection/SelectionTool.cs`, `SelectionDrawing.cs`, `RegionTool.cs`, `SelectionEventArgs.cs`
- Modify: `Display/BitmapDisplayPanel.Selection.cs`, `BitmapDisplayPanel.Rendering.cs`, `BitmapDisplayPanel.cs`
- Test: `Selection/RegionToolTests.cs`

**Interfaces:**
- Consumes: `OverlayMapping`, `RequestOverlayRepaint`.
- Produces: `public RegionTool RegionTool { get; }` on the panel, and:

```csharp
public abstract class SelectionTool : AvaloniaObject   // private protected constructor (Action requestRepaint)
{
    public bool IsLocked { get; set; }         // styled, false
    public bool IsVisible { get; set; }        // styled, true
    public Color LineColor { get; set; }       // styled, System.Drawing.Color.DeepSkyBlue
    public double GrabDistance { get; set; }   // styled, 10; validate: 0 to 100
    public abstract void Clear();

    internal Size ImageSize { get; }           // as the mapping methods see it; empty without an image
    internal void SetImageSize(Size size);     // cancels a drag and clips the selection, if the size differs
    internal bool CanEdit { get; }             // visible, unlocked, and there is an image
    internal abstract void Draw(DrawingContext context, OverlayMapping mapping, Avalonia.Size panelSize);
}

public sealed class RegionTool : SelectionTool
{
    public static readonly DirectProperty<RegionTool, Rectangle?> RegionProperty;   // two-way by default
    public Rectangle? Region { get; set; }     // null for none
    public event EventHandler<RegionEventArgs>? RegionDragging, RegionChanged;
}
public sealed class RegionEventArgs : EventArgs { public Rectangle? Region { get; } }   // internal constructor

internal static class SelectionDrawing
{
    static void DrawRectangle(DrawingContext context, OverlayMapping mapping, RectangleF rect, Color color);
    static void DrawLine(DrawingContext context, OverlayMapping mapping, PointF start, PointF end, Color color);
    static void DrawHandle(DrawingContext context, Avalonia.Point centre, Color color);
}
```

- [ ] **Step 1: Port the `SingleRoi_` tests from `PGT/ImagePanelSelectionTests.cs`** that set the region from code, except `…ReadsBackThroughEitherTypeSystem`. Add:
  - `Region_LargerThanInt_IsClippedNotLost`: `(10, 10, int.MaxValue, int.MaxValue)` → `(10, 10, 90, 90)`.
  - `Region_EmptyNegativeOrOutside_IsNone`: `Rectangle.Empty`, `(10, 10, -5, 5)` and `(200, 0, 10, 10)` → null.
  - `Region_ScaleFactor_UsesTheMappedImageSize`: factor 0.5, `(0, 0, 500, 500)` → `(0, 0, 200, 200)`. Changing the factor to 1 → `(0, 0, 100, 100)`.
  - `Region_SmallerImage_IsClippedBeforeImageSizeChanged`: a handler of `ImageSizeChanged` already sees the clipped value, and `RegionChanged` is not raised.
  - `Region_BoundTwoWay_ReturnsTheClippedValue`: the view model has 500 wide, then 100. (Tested, but only when the clipped value differs from the tool's last one. Say so in the docs, as `Zoom` does.)
  - `Region_AtScale_HasSharpEdges` at 1, 1.5 and 2: region (20, 20, 60, 60), sampled clear of the handles, crosses exactly 2 × scale pure `DeepSkyBlue` physical pixels, with darker pixels on both sides.
  - `Region_AfterZoomAndPan_StaysOnTheImage`: edges match `MapImageToDisplay` within one physical pixel.
  - `Locked_HasNoHandles`; `Hidden_OtherModesAndNoImage_DrawNothing`.
  - `DrawOrder_IsOverlaysThenSelectionThenPaintOver`: a red filled overlay covers the image and the region is visible on it; a `PaintOver` fill hides the region.
  - `OverlayOpacityAndEnabled_DoNotAffectTheRegion`: with `Opacity` 0, then `Enabled` false, the line is still pure `DeepSkyBlue`.
  - `RenderImageWithOverlays_LeavesOutTheRegion`.
  - `Set_InsideAPaintHook_IsDrawnInTheNextFrame`, as the overlay test of that kind.
  - `Zoom200_LargeImage_IsDrawnQuickly` at scales 1, 1.5 and 2: in a `PanelHost`, a 12,000×9,000 grey image, dashed overlay rectangle and circle, and a region over all but the outer pixel. Centred on a region edge, three repaints with `FramePixel` take under 2 s and the edge is drawn.
  - `FromWorker_Throws`: `InvalidOperationException` from getting and setting `Region` and `IsLocked`. Use a real `Thread`: `Task.Run(…).Result` can run on the waiting UI thread and pass wrongly (tested).
- [ ] **Step 2: Run them.** Expected: build fails, `RegionTool` not found.
- [ ] **Step 3: Implement.** Where the tests leave a choice:
  - Clip with `long` arithmetic. Without an image, keep the value as given, and clip it when an image arrives.
  - `ImageSize` for tools is the panel's `ImageSize` divided by `MapImageToDisplayScaleFactor`, rounded. Pass it on in `PublishView`, after the properties and before `ImageSizeChanged`, and when the factor changes.
  - A direct property's getter does not check the thread (tested), so call `VerifyAccess()` in it.
  - Snap once, for the 2-unit coloured line, and draw the 4-unit black line at the same place. Its edge may be soft at scale 1.5.
  - Handles are filled circles 8 across with a black edge 1 wide, at the corners and the middles of the sides. Leave out the middle ones on a side shorter than 32 units.
  - No dashes, and no curves that grow with zoom: those froze stage 2.
  - Clip drawing to the panel, as `DrawOverlays` does.
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: region tool, set from code`.

---

### Task 3: Region, by hand

**Files:**
- Modify: `Selection/SelectionTool.cs`, `Selection/RegionTool.cs`, `Overlays/OverlayMapping.cs`, `Display/BitmapDisplayPanel.Input.cs`, `Display/BitmapDisplayPanel.Selection.cs`
- Test: `Selection/RegionToolInputTests.cs`

**Interfaces:**
- Consumes: `DragKind`, `SelectionTool`, `RegionTool`.
- Produces, for Tasks 4 and 5:

```csharp
// OverlayMapping
PointF MapBack(Avalonia.Point point);

// SelectionTool. Positions are on the panel.
internal bool BeginDrag(Avalonia.Point position, OverlayMapping mapping);   // false: the press is not for this tool
internal void ContinueDrag(Avalonia.Point position, OverlayMapping mapping);
internal void EndDrag();                       // keeps the result and raises Changed if it differs
internal void CancelDrag(bool notify);         // keeps the old selection; notify raises Dragging with it
internal virtual bool HandleKey(Key key, KeyModifiers modifiers);
internal virtual bool HandleRightPress(Avalonia.Point position, OverlayMapping mapping);
internal abstract StandardCursorType? CursorAt(Avalonia.Point position, OverlayMapping mapping);   // null: the app's own
```

- [ ] **Step 1: Write the tests.** "The region" is (10, 20, 30, 40), which covers (20, 40) to (80, 120) on the panel.

| Test | Expected |
|---|---|
| `Drag_OffTheRegion_DrawsANewOne` (120, 40) → (180, 100) | (60, 20, 30, 30); `RegionDragging` with intermediate values, then `RegionChanged` once |
| `Drag_UpAndLeft_DrawsTheSameRegion` | reversed drag, same result |
| `Drag_FromBesideTheImage_StartsAtItsEdge`: 100×50 image, (20, 10) → (80, 100) | (10, 0, 30, 25) |
| `Drag_Inside_MovesIt` by (20, 10) | (20, 25, 30, 40) |
| `Drag_InsidePastTheEdge_KeepsItsSize` by (400, 0) | (70, 20, 30, 40) |
| `Drag_EachEdgeAndCorner_ResizesIt` from 3 units outside, by (20, 20) | only the grabbed edges move, by 10; no jump on grabbing |
| `Drag_EdgePastItsOpposite_Flips` right edge (80, 80) → (10, 80) | (5, 20, 5, 40) |
| `Drag_EdgeOntoItsOpposite_KeepsOnePixel` right edge → (20, 80) | (10, 20, 1, 40) |
| `Drag_InsideASmallRegion_MovesIt` region (10, 10, 5, 5), from (25, 25) by (20, 0) | (20, 10, 5, 5) |
| `Click_MovingTwoUnits_IsNotADrag` on the region; off it | unchanged with no events; cleared with one `RegionChanged` (null) |
| `Drag_AtScale_…` at 1, 1.5 and 2; `Drag_AtZoom200_…` | the first test's result; a one-pixel region at zoom 200 |
| `Drag_WheelInTheMiddle_FollowsThePointer` | the corner is at the pixel edge nearest the pointer after the next move |
| `Drag_DoesNotChangeTheProperty_UntilItEnds` | `Region` keeps the old value during the drag |
| `Drag_WhileFramesArrive_CarriesOn`: `SetImage`, same size, between moves | as without them |
| `Drag_ReleaseWasLost_EndsAtTheNextMove` | kept at the last position seen with the button held; one `RegionChanged` |
| `Drag_LeftReleasedWhileRightIsHeld_Ends` | as an ordinary release |
| `Drag_Interrupted_KeepsTheOldRegion` by: Escape; capture lost; `ClearImage`; another image size; mode; `IsLocked`; `IsVisible`; panel disabled; panel's parent hidden | old region (clipped to a new image); no `RegionChanged`; later moves do nothing; the next drag works |
| `Drag_Interrupted_ReportsTheOldRegion` | one last `RegionDragging` with the old region for Escape, capture lost, disabled and hidden; none for the others |
| `Drag_RegionSetFromCode_TheNewOneWins` | the set value stays; no `RegionChanged` |
| `Escape_DuringADrag_DoesNotCloseADialog`, `Escape_Otherwise_ReachesTheDialog` | a `Button` with `IsCancel` is clicked 0 times, then once |
| `Handler_MayChangeAnything`: each of `Region = …`, `MouseMode = None`, `ClearImage()` and removing the panel from the window, in `RegionDragging` and in `RegionChanged` | nothing throws; the panel ends in the state the handler asked for; the next drag works |
| `Handler_OfRegionChanged_SeesTheDragFinished` | `Region` is the new value and the pointer is not captured |
| `LockedOrHidden_LeftDragPans`; `ViewLocked_RegionCanStillBeDrawn` | as named |
| `Arrows_MoveOrResize` plain, Shift, Ctrl, Meta, and Shift+Ctrl | by 1 or 10 as approved; one `RegionChanged` each |
| `Arrows_AtALimit_StopThere` | position kept inside; size at least 1; handled but no event |
| `Arrows_NoRegionLockedOrHidden_AreNotHandled`; `Arrows_DuringADrag_DoNothing` | as named |
| `Cursor_ShowsWhatAPressWouldDo` | `SizeAll` inside; `SizeWestEast` and `SizeNorthSouth` on edges; the four corner cursors; `Cross` elsewhere |
| `Cursor_SetByTheApp_ComesBack` in mode `None`, when locked, and while Space is held | the app's cursor |

- [ ] **Step 2: Run them.** Expected: build fails, `CursorAt` not found, or tests fail.
- [ ] **Step 3: Implement the drag in the base class.** One drag is one object, holding the start position, the original selection and the current one.
  - Before 3 units of movement on the panel, nothing changes. After that, follow the pointer by its movement in image coordinates since the press, not since the threshold.
  - After raising any event, check that the drag is still the current one before touching it.
  - `EndDrag` first forgets the drag, then releases the capture, sets the property and raises `Changed`, in that order.
  - Avalonia does not end capture when a panel is disabled or hidden, and still sends it moves (tested). So on each move and release, cancel if `IsEffectivelyEnabled` or `IsEffectivelyVisible` is false.
  - After a cancel, ignore the pointer until the button is pressed again.
- [ ] **Step 4: Implement the region** from `REF/RegionOfInterest/SingleROIManager.cs`, with these differences:
  - Limit positions to the image before rounding to the nearest pixel edge.
  - One routine for all eight handles: move the grabbed edges, then swap any that crossed.
  - `GrabDistance` reaches fully outwards, but inwards at most a third of the side, so that a small region can still be moved.
- [ ] **Step 5: Implement keys and cursor in the panel.** Set the cursor with `SetValue(CursorProperty, …, BindingPriority.Animation)` and dispose the result to give the app's own back (tested). Update it on pointer moves, and when Space, the mode, or the tool's settings change.
- [ ] **Step 6: Run the whole test project three times.** Expected: all pass each time.
- [ ] **Step 7: Commit** `feat: draw, move and resize a region by hand`.

---

### Task 4: Line tool

**Files:**
- Create: `Selection/ImageLine.cs`, `Selection/LineTool.cs`
- Modify: `Selection/SelectionEventArgs.cs`, `Display/BitmapDisplayPanel.Selection.cs`
- Test: `Selection/LineToolTests.cs`

**Interfaces:**
- Consumes: `SelectionTool`, `SelectionDrawing.DrawLine`, `DrawHandle`.
- Produces: `public LineTool LineTool { get; }` on the panel, and:

```csharp
public readonly record struct ImageLine(PointF Start, PointF End);   // from pixel corners
public sealed class LineTool : SelectionTool
{
    public static readonly DirectProperty<LineTool, ImageLine?> LineProperty;   // two-way by default
    public ImageLine? Line { get; set; }
    public event EventHandler<LineEventArgs>? LineDragging, LineChanged;
}
public sealed class LineEventArgs : EventArgs { public ImageLine? Line { get; } }
```

- [ ] **Step 1: Port the `Line_` tests from `PGT/ImagePanelSelectionTests.cs`**, except `…ReadsBackThroughEitherTypeSystem`. A smaller 50×40 image now clips the end (90, 70) to just inside (50, 40), not to (49, 39). Add, with "the line" from (10, 20) to (60, 70), which is (20, 40) to (120, 140) on the panel:
  - `Drag_OffTheLine_DrawsANewOne`: (141, 21) → (181, 61) gives (70.5, 10.5) to (90.5, 30.5) within 0.01.
  - `Drag_AnEnd_MovesOnlyThatEnd`, for each end, grabbed 5 units away without a jump.
  - `Drag_TheMiddle_MovesBothEnds`; `Drag_TheMiddlePastTheEdge_KeepsLengthAndAngle`.
  - `Drag_AnEndPastTheEdge_StaysInside`: x is `MathF.BitDecrement(100)`, so `(int)x` is 99.
  - `Click_OffTheLine_ClearsIt`; `Drag_BackToItsStart_LeavesNoLine`.
  - `Drag_Interrupted_KeepsTheOldLine` by Escape and by a mode change.
  - `Line_NotFinite_Throws`: `ArgumentException` for NaN and infinity in each coordinate.
  - `Line_Horizontal_IsSharp` at scales 1, 1.5 and 2: 2 × scale pure physical rows.
  - `Arrows_AreNotHandled`; `Cursor_…`: `SizeAll` on the line and its ends, `Cross` elsewhere.
  - `Zoom200_LargeImage_IsDrawnQuickly`: a diagonal across 12,000×9,000, as in Task 2.
- [ ] **Step 2: Run them.** Expected: build fails, `LineTool` not found.
- [ ] **Step 3: Implement** the hit test from `REF/LineSelection/SingleLineSelectionManager.cs`: the start wins, then the end, then the line within `GrabDistance`. Positions are not rounded. From code, limit each end to the image separately.
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: line tool`.

---

### Task 5: Points tool

**Files:**
- Create: `Selection/PointsTool.cs`
- Modify: `Selection/SelectionEventArgs.cs`, `Selection/SelectionDrawing.cs`, `Display/BitmapDisplayPanel.Selection.cs`, `Display/BitmapDisplayPanel.Input.cs`
- Test: `Selection/PointsToolTests.cs`

**Interfaces:**
- Consumes: `SelectionTool`, `TextShape.CreateFormattedText`.
- Produces: `public PointsTool PointsTool { get; }` on the panel, and:

```csharp
public sealed class PointsTool : SelectionTool
{
    public static readonly DirectProperty<PointsTool, IReadOnlyList<PointF>> PointsProperty;   // two-way; unset value: empty
    public IReadOnlyList<PointF> Points { get; set; }   // from pixel corners; copied when set; never null
    public event EventHandler<PointsEventArgs>? PointsDragging, PointsChanged;
}
public sealed class PointsEventArgs : EventArgs
{
    public IReadOnlyList<PointF> Points { get; }
    public int Index { get; }   // the point added, moved or removed; a removed one had this index
}
```

- [ ] **Step 1: Port `PGT/ImagePanelPointsTests.cs`**, clicking at pixel centres: pixel (20, 30) is clicked at (41, 61) on the panel and gives **(20.5, 30.5)**. Changes to the ported tests:
  - `Drag_WhileAnotherThreadReplacesThePoints…` becomes `Drag_PointsSetFromCode_TheNewOnesWin`, on the UI thread.
  - `Drag_PastTheEdge…` gives `(0, MathF.BitDecrement(height))`.
  - The checks of the suppression count become checks of whether the next left drag pans.

  Add:
  - `Press_ShowsTheNewPointAtOnce`: drawn, and reported by `PointsDragging`, before the release; `Points` changes only on release.
  - `Escape_WhileAddingAPoint_RemovesIt`.
  - `Click_InTheOuterHalfOfAnEdgePixel_IsKeptThere`: at (199, 101) → (99.5, 50.5) is not moved, nor is (199.5, 101) → (99.75, 50.5).
  - `Press_BesideTheImage_Pans`.
  - `RightClick_OnAPoint_OpensNoMenu`, `RightClick_Elsewhere_OpensTheMenu`, with a `ContextMenu` on the panel.
  - `RightClick_LockedOrHidden_RemovesNothing`.
  - `Points_OutsideASmallerImage_AreKeptButNotDrawn`, and a larger image shows them again.
  - `Numbers_AreThePlaceInTheList`: with the first of two points outside the image, the frame near the second matches one where both are inside.
  - `Points_AreDrawnInEveryMode`, but not when hidden.
  - `Points_OverlappingOnes_TheLastIsGrabbed`.
  - `Points_ArrayChangedAfterwards_KeepsTheOriginal`; null throws `ArgumentNullException`; NaN throws `ArgumentException`.
  - `Marker_IsCentredOnThePoint` at scales 1, 1.5 and 2, within one physical pixel, and at zoom 200.
  - `ManyPoints_PaintQuickly`: 2,000 points in a `PanelHost` at zoom 200, over a dashed overlay circle, of which few are in view; three repaints take under 2 s.
- [ ] **Step 2: Run them.** Expected: build fails, `PointsTool` not found.
- [ ] **Step 3: Implement** from `PG/ImagePanelPoints.cs`. Where the tests leave a choice:
  - A marker is a circle of radius 6 with a 3×3 dot, and a bold number of size 11 at its lower right with a black shadow one unit away.
  - Keep the `FormattedText` of each number until the colour changes, and skip markers wholly outside the panel. 2,000 markers all drawn cost 45 to 110 ms in a Debug build (tested).
  - Setting `Handled` on the right press does not stop the context menu. Setting it on the release **before** `base.OnPointerReleased` does (tested). Do that only when the press removed a point.
  - Draw points first, then the active region or line.
- [ ] **Step 4: Run the whole test project three times.** Expected: all pass each time.
- [ ] **Step 5: Commit** `feat: points tool`.

---

### Task 6: OpenCvSharp5 conversions

**Files:**
- Modify: `src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/DrawingConversionExtensions.cs`
- Test: `OpenCv/DrawingConversionExtensionsTests.cs`

**Interfaces:**
- Produces, beside the existing methods:

```csharp
public static Point ToOpenCvPixel(this System.Drawing.PointF point);                        // rounds down: the pixel holding the position
public static System.Drawing.PointF ToPixelCornerPointF(this Point pixel);                  // adds half a pixel: the pixel's centre
public static Point2f[] ToPixelCentrePoint2fArray(this IEnumerable<System.Drawing.PointF> points);   // subtracts half a pixel
public static System.Drawing.PointF[] ToPixelCornerPointFArray(this IEnumerable<Point2f> points);    // adds half a pixel
```

Nothing else is needed. A region is a `Rectangle`, so `RegionTool.Region?.ToOpenCvRect()` already works, with no shift. A line's ends are two `PointF`s. There are no shortcuts such as `LineOpenCv`, because their names would hide the shift.

- [ ] **Step 1: Write the tests:**
  - `ToOpenCvPixel_IsThePixelUnderThePosition`: (10.0, 10.99) → (10, 10); (−0.1, 0) → (−1, 0); `MathF.BitDecrement(100)` → 99.
  - `Pixel_ToCornerAndBack_IsUnchanged`: (3, 4) → (3.5, 4.5) → (3, 4).
  - `Arrays_ShiftByHalfAPixel_BothWays`; `Arrays_Null_Throw`.
  - `RegionTool_Region_CropsAMat`: a region over a white block of a black `Mat`; the crop's mean is 255.
  - `LineTool_Line_DrawnByOpenCv_CoversItsEnds`: `Cv2.Line` between the ends' `ToOpenCvPixel()` sets the pixels that were clicked.
  - `PointsTool_ClickedPixelCentres_AreWholeForOpenCv`: clicks on the centres of pixels (20, 30) and (70, 10) give those numbers within 0.01.
- [ ] **Step 2: Run them.** Expected: build fails, `ToOpenCvPixel` not found.
- [ ] **Step 3: Implement.** The docs of each method must state its shift. `ToOpenCvPixel`'s must warn that OpenCvSharp's own `Point2f.ToPoint()` drops the fraction: 9.6, whose nearest pixel centre is 10, becomes 9 (tested).
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: convert selections for OpenCvSharp5`.

---

### Task 7: Demo and docs

**Files:**
- Modify: `MainWindow.axaml`, `MainWindow.axaml.cs`, `Choices.cs` and `DemoOverlays.cs` in the demo; `README.md`; `CLAUDE.md`; the docs of `TryGetPixel` in `BitmapDisplayPanel.cs`
- Test: `Demo/DemoWindowTests.cs`

**Interfaces:**
- Consumes: the public API of both libraries.

- [ ] **Step 1: Write the tests:**
  - `MouseModeChoice_SetsTheLeftPanelsMode`, both ways. It starts on `None`.
  - `MouseModeChoice_ChosenFromTheList_FocusesThePanel`: after opening the list and choosing `Region` with the mouse, the panel has focus.
  - `LockSelectionSwitch_AndShowSelectionSwitch_ApplyToEveryTool`.
  - `ClearSelectionButton_ClearsTheActiveTool`, and is disabled in `None` and `Custom`.
  - `StatusLine_DescribesTheSelection`: "Region X 10, Y 20, 30 × 40", "Line 50 px", "3 points", updated during a drag.
  - `CustomMode_DragDrawsACircle`: from the press to the pointer, drawn by a `PaintOver` handler.
- [ ] **Step 2: Run them.** Expected: build fails, `MouseModeChoice` not found.
- [ ] **Step 3: Extend the demo.** Focus the panel when the mode list closes. With the focus left on a `ComboBox`, Space opens its list instead of panning (tested).
- [ ] **Step 4: Run the whole test project, then `dotnet build -c Release`.** Expected: all pass, no warnings.
- [ ] **Step 5: Update the docs.**
  - `README.md`: a "Selecting" section with a XAML example (`MouseMode="Region"`), a crop in `RegionChanged` using `ToOpenCvRect`, the gesture table in short form, the corner and centre rule with the four conversions, and custom mode, ignoring `IsPanning`. Say to focus the panel after choosing a mode from a list. Remove "Selection tools are planned".
  - `CLAUDE.md`: the `Selection/` folder and `.Selection.cs`; tools repaint only through `RequestOverlayRepaint`; and two test traps, held buttons in `RawInputModifiers` and `Task.Run(…).Result` running on the UI thread.
  - `TryGetPixel`: the scale factor, as described under "Pixel readout" above.
- [ ] **Step 6: Run the demo on this Mac**: `dotnet run --project samples/CDS.ImageDisplay.Avalonia.Demo`. Headless tests cannot show these, so ask Jon to check:
  - drawing, moving and resizing with a mouse and with a trackpad, including three-finger drag;
  - a two-finger click removes a point, and what Ctrl+click does;
  - Space + drag, also after switching to another app and back;
  - switching app with ⌘Tab during a drag leaves the panel usable;
  - handles and numbers are easy to see and grab, and a 3-unit threshold feels right;
  - drawing over live frames.
- [ ] **Step 7: Commit** `feat: demo and docs for selection tools`.

## Known limits, left on purpose

- Space is only watched, never taken from the focused control. Held over the image with the focus elsewhere, it still types into a text box until the left press moves the focus to the panel. With the focus on a `ComboBox` it opens the list, and the press then only closes it (tested).
- Space pressed while another app is active is not seen until it is pressed again.
- Touch works like the left button. There is no touch gesture for removing a point.
- Selections are not copied between panels that follow each other with `ViewSource`.

## After Stage 3

- Ask Jon to approve pushing `feat/selection-tools` and opening a PR. Stage 3 is not finished until CI passes on macOS, Windows and Linux.
- Write the plan for stage 4, the first `0.x` packages.
