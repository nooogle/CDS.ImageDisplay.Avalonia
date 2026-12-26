# CDS.ImageDisplay.Avalonia: design

Status: reviewed, awaiting Jon's final approval, 2026-12-24.

Items marked **[call]** are the author's proposals. Everything else was decided with Jon.

## Intent

Jon wants to build image, image-processing and graphics apps on the Mac that also run elsewhere, on .NET 10.
The existing `CDS.ImageDisplay.WinForms` package does the display side of this well, but only on Windows.
This repo is a new set of Avalonia libraries that does the same job across platforms.

The first app to use it will be a new Avalonia version of the OpenCvSharp Playground, on OpenCvSharp5.

## Goals

1. A reusable Avalonia control that shows an image with zoom, pan, overlays and selection tools.
2. A bridge package that makes the control easy to use with OpenCvSharp5.
3. Runs on macOS, Windows and Linux.
4. Familiar to anyone who knows the WinForms library.

## Non-goals

- Changing `CDS.ImageDisplay.WinForms` or `CDS.ImageDisplay.OpenCvSharp4`. Commercial apps depend on them.
- Sharing code with those packages. Logic is copied and then owned here.
- Being a general Avalonia toolkit. A settings grid, docking and so on belong elsewhere.
- .NET Framework, .NET 8, mobile or browser support.

## This would be a failure if

- anything here altered, or risked releasing, the WinForms packages;
- the control only worked well inside the Playground;
- it built on the Mac but behaved differently on Windows.

## Constraints

- `Docs/project-standards.md` in the `dev-central` root applies: MinVer, lowercase `v` tags, central package
  management, `net10.0`, `global.json`, Dependabot and NuGet audit.
- Avalonia 12.2.x and OpenCvSharp5 5.1.x are the starting versions.
- British English in comments, docs and UI text; standard .NET naming for identifiers.

## Approaches considered

**How to obtain the logic shared with WinForms**

| Approach | Trade-off |
|---|---|
| **Port into new libraries (chosen)** | WinForms is untouched and the new API is clean. Some bugs may need fixing twice. |
| Shared core package | One copy of the logic, but a published API used by commercial apps must be reworked first. |

**Where it lives**

| Approach | Trade-off |
|---|---|
| Inside the `CDS.ImageDisplay` repo | Needs a second tag scheme to stop its releases publishing the WinForms package. |
| **New repo, control and bridge together (chosen)** | One tag scheme. An OpenCvSharp5 update also gives the control a new version. |
| New repo for each package | Independent versions, but many changes need two releases. |

## Repo contents

| Project | Purpose | Published |
|---|---|---|
| `CDS.ImageDisplay.Avalonia` | Control, overlays, selection tools. No OpenCV dependency. | Yes |
| `CDS.ImageDisplay.Avalonia.OpenCvSharp5` | `Mat` display and conversion helpers | Yes |
| Demo app | Shows every feature; the place to check behaviour by hand | No |
| Tests | Unit tests plus headless Avalonia UI tests | No |

- One tag, such as `v0.1.0`, releases both packages at the same version.
- The bridge depends on the managed `OpenCvSharp5` package only. Apps choose their own native runtime package. **[call]**
- The bridge accepts its own version of the control or later, not that version exactly. The README tells apps to keep both
  at the same version. (Decided 2026-12-26.)
- Avalonia and OpenCvSharp5 are minimum versions with no upper limit, and are the versions we test. (Decided 2026-12-26.)
- The packages have no icon. (Decided 2026-12-26.)
- `PixelValue` has no public constructor, so that 16-bit values can be added. Conversions that copy a position between
  OpenCvSharp and `System.Drawing` without the half-pixel shift are not public. `MapImageToDisplay` aligns to the top left
  unless told otherwise. WinForms names are kept even where they are not ideal. (Decided 2026-12-26.)
- The first version is `v0.1.0-rc.1`, then `v0.1.0` on the same commit. (Decided 2026-12-26.)
- Namespaces leave out "Avalonia", for example `CDS.ImageDisplay.Display`, `CDS.ImageDisplay.Overlays` and
  `CDS.ImageDisplay.Selection`. With it, `Avalonia.Rect` fails to compile inside the library (tested).

## The control

`BitmapDisplayPanel` is an Avalonia control. The name is kept from WinForms. **[call]**

### Images

- The main input is `SetImage(IImageSource?)`: width, height, stride, pixel format and a pointer to the first row.
  Negative and unpadded strides and views into larger buffers are supported, as in WinForms.
- `PixelFormat` is the library's own enum. The first release has 8-bit grey, 24-bit BGR and 32-bit BGRA.
- `SetImage(Avalonia.Media.Imaging.Bitmap?)` is a convenience, and `ClearImage()` removes the image.
- Pixels are copied before `SetImage` returns, so the caller can reuse or dispose its buffer at once.
- `SetImage` can be called from any thread. If several images arrive before a repaint, only the latest is shown.
- Internally, pixels are held in a `WriteableBitmap` in BGRA, reused while the size is unchanged.
- Greyscale palettes are applied during the copy. Every existing `GreyscalePaletteMode` is ported. Changing palette
  must update the displayed image without another `SetImage`, so the 8-bit source is kept. **[call]**

### View

- **By default, an image starts fitted to the panel and refits when the panel is resized, until the user zooms or pans.**
  After that the view stays where the user put it. A new image of the same size keeps the view; a different size refits.
  This is how the Playground's `ImagePanel` behaves, and it differs from WinForms' `BitmapDisplayPanel`.
- A setting locks the view, so that the wheel, trackpad and dragging do nothing.
- Display modes are `FitToWindowCentred`, `ActualSizeCentred` and `Free`, with the WinForms zoom limits and snap to 1.
  Zooming or panning by hand in either centred mode switches to `Free`; setting the mode again restores it. **[call]**
- **Zoom is measured in physical screen pixels.** At zoom 1, one image pixel covers one screen pixel, including on a
  Retina display. **[call]**
- Enlarged images are drawn with hard pixel edges. Reduced images are smoothed, with an option to turn that off. The
  WinForms "smooth when idle" timer is only ported if smoothing proves too slow while panning. **[call]**
- The mouse wheel zooms about the pointer. On a trackpad, two-finger scrolling and pinching also zoom, in proportion to
  the gesture. **[call]**
- Dragging with the left button pans when no selection tool is active. Holding the spacebar makes a drag pan even when
  one is. Neither pans a locked view.
- The spacebar works wherever the keyboard focus is in the window, by watching the window's keys. It is read when the
  button goes down; pressing or releasing it later in the drag changes nothing. (Decided 2026-12-24.)
- The panel can take the keyboard focus only while a mouse mode other than `None` is on, and takes it only on a left press
  or by Tab. If the app sets `Focusable`, that wins. (Decided 2026-12-24.)
- One panel can follow another's pan and zoom, as the Playground's four slots need.
- Zoom, display mode, palette and smoothing are Avalonia properties, so they can be bound and styled in XAML.

### Coordinates

- Image positions use `System.Drawing` types (`PointF`, `Rectangle`), which are cross-platform. Positions on the control
  use Avalonia types (`Point`, `Rect`). The type therefore shows which space a value is in. **[call]**
- Fractional image positions are always measured from the top-left corner of the top-left pixel, in every tool and event.
  The Playground's points tool instead treats whole numbers as pixel centres, as OpenCV does. The bridge provides that
  conversion under an explicit name, so the half-pixel shift is never silent. **[call]**
- Mapping methods convert both ways and keep the WinForms `DisplayPixelAlign` option.
- `MapImageToDisplayScaleFactor` is ported.

## Threads

- Any thread may set or clear the image, and add or clear overlays.
- Everything else, including view settings and selection tools, is for the UI thread only, as is normal in Avalonia.
  Using it from another thread throws. The Playground lets any thread set a selection; here none but the UI thread can.
  (Decided 2026-12-24.)

## Overlays

- `OverlayManager` keeps its WinForms method names and parameter order: rectangle, circle, ellipse, rotated rectangle,
  donut, line, polygon, crosshair, text and the text panel.
- Colours are `System.Drawing.Color`. `DashStyle` and `FontStyle` are Windows-only, so they become the library's own
  enums with the same member names. Playground scripts should then need little more than a changed `using` line. **[call]**
  There is no `LineCap`, because no public method takes a line cap, and no `DashStyle.Custom`, because none can supply a
  custom dash pattern. (Decided 2026-12-24.)
- Every shape position is measured from pixel corners, like all others. In WinForms, whole numbers mean pixel centres for
  every shape except rectangles and text. The bridge adds that half pixel instead, so OpenCV results look the same.
  (Decided 2026-12-24.)
- Font sizes are in Avalonia units, not points, so the same number gives text 25% smaller than in WinForms.
  `AddText` keeps its default of 12, now in units. The text panel's defaults are 21 for titles and 13 for other lines,
  about the size of WinForms' 16 and 10 points. (Decided 2026-12-24.)
- Shapes can be added from any thread. `BeginUpdate` groups changes so a half-built set is never painted.
- Shape positions follow the image. Line widths, crosshair arms, text, selection handles and grab distances keep a
  constant size on screen, as the WinForms code does. (Some of its comments wrongly say "in image pixels".)
- Those on-screen sizes are in Avalonia units, so they look the same size at any screen scale, and overlays are always
  anti-aliased. The three WinForms options for this are not ported. **[call]**
- Rectangles, crosshairs, and horizontal or vertical lines are moved by up to half a screen pixel, so that thin lines
  stay sharp. (Decided 2026-12-24.)
- A shape with a position or size that is not a finite number is skipped. OpenCV gives these for empty contours.
  (Decided 2026-12-24.)
- With no image, shapes are not drawn, because they have no position. The text panel still is. (Decided 2026-12-24.)
- `OverlayManager.Opacity` fades the shapes and the text panel together, so that a user can tell them from the image. Like
  `Enabled`, it also applies to the exported image. WinForms has no such setting. (Added 2026-12-24.)
- Each panel owns its overlays through an `Overlays` property, rather than a separate component being attached. **[call]**
- The individual shape and style classes stay internal in the first release, so there are no user-defined shapes and
  no shapes fixed to the screen. The text panel, which is fixed to the screen, is included.
  Its colours and font sizes are simple properties, in place of WinForms' `DrawingSpecs`. (Decided 2026-12-24.)
- Paint-over and paint-under hooks give apps an Avalonia `DrawingContext` for anything else they need to draw.
- One method on the panel returns the image with its overlays drawn on it, at the image's full resolution. It includes
  overlay shapes and the greyscale palette, but not the text panel, selection tools or paint hooks. **[call: what it
  includes]** In it, one unit of line width or text size is one image pixel, whatever the screen, so that every computer
  gives the same image. (Decided 2026-12-24.)

## Selection tools

One tool is active at a time, chosen by the panel's `MouseMode` property, an `ImageMouseMode`: `None`, `Region`, `Line`,
`Points` or `Custom`. This moves the Playground's `ImagePanel` design into the library, since every app needs it. **[call]**
`Region` was `SingleRoi` there, and `MultiRoi` is dropped. (Decided 2026-12-24.)

- **Region:** draw, move and resize one rectangle. Arrow keys nudge it; Shift with arrows resizes it.
- **Line:** draw, move and re-end one line.
- **Points:** add, move and remove numbered points.
- **Custom:** the app receives pointer events already mapped to image coordinates.

Each tool raises one event during a drag and another when it finishes. Each can be locked, hidden, cleared and set from
code. For points, the during-drag event, locking and hiding are new. Wheel zoom and spacebar panning work whichever tool
is active.

**API**

- The tools are `panel.RegionTool`, `panel.LineTool` and `panel.PointsTool`, holding `Region`, `Line` and `Points`. Their
  events are `RegionDragging` and `RegionChanged`, and likewise for the others. (Decided 2026-12-24.)
- `MouseMode`, each tool's selection, and `IsLocked`, `IsVisible`, `LineColor` and `GrabDistance` are Avalonia properties,
  so they can be bound. (Decided 2026-12-24.)

**Positions**

- Regions are whole pixels, because they are for cropping. A point or line end that the user places goes to the centre of
  the pixel, such as (20.5, 30.5), which is a whole number in OpenCV. A whole line moves by whole pixels. Positions set from
  code stay exact. In the Playground, points do not snap. A setting to turn snapping off can be added later. (Decided
  2026-12-24.)
- Points and line ends are measured from pixel corners, like everything else here. The bridge converts them to pixel
  centres under explicit names. (Decided 2026-12-24.)
- Nothing leaves the image. Points and line ends stay within 0 ≤ x < width, and likewise for height, so the pixel under one
  always exists. Moving a region or line stops at the edge and keeps its size; WinForms cuts or bends it.
  (Decided 2026-12-24.)
- A new image of another size clips the region and line, with no `Changed` event. Points outside it are kept but not
  drawn, and a point's number is always its place in the list, not its place among the visible ones. All selections survive
  `ClearImage`. (Decided 2026-12-24.)

**Mouse and keyboard**

- A press becomes a drag after 3 units of movement, so a shaky click changes nothing. Clicking away from a region or line
  clears it. WinForms has no threshold, and a click there left a zero-length line. (Decided 2026-12-24.)
- A press takes the nearest point, or the nearer end of a line. The middle third of a line always moves all of it, so
  that a short line can be moved. WinForms always prefers the start. (Decided 2026-12-24.)
- A drag that stays beside the image draws nothing and keeps the old selection. (Decided 2026-12-24.)
- The selection changes only when the drag ends. Until then the property keeps its old value, the `Dragging` events carry
  the new one, and only the new shape is drawn. (Decided 2026-12-24.)
- Escape, lost capture, a new image size, or a change of mode, lock, visibility or selection from code cancels a drag and
  keeps the old selection. A new image of the same size does not, so live video works. The Playground keeps the changed
  points when a drag is interrupted. (Decided 2026-12-24.)
- Hidden tools cannot be edited, and locked ones lose their handles. In both cases the left button pans. WinForms edits a
  hidden region. (Decided 2026-12-24.)
- Arrow keys move or resize a region by 1 pixel, or 10 with Ctrl or ⌘ (macOS uses Ctrl with arrows itself). They stop at
  the image's edge and at a size of 1 pixel. Only regions use them. (Decided 2026-12-24.)

**Drawing**

- The order is image, overlays and text panel, selections, then the paint-over hook. Neither `Overlays.Opacity` nor
  `Overlays.Enabled` affects selections. (Decided 2026-12-24.)
- All tools share one look: a solid blue line, 2 units wide, with a black edge, as the Playground's points have.
  `LineColor` changes the blue. WinForms' translucent green is hard to see on many photos. (Decided 2026-12-24.)
- The region and line show only in their own mode; points show in every mode. (Decided 2026-12-24.)

**Events**

- Pointer events in image coordinates are raised in every mode, but only `Custom` gives the app the left button.
  (Decided 2026-12-24.)
- Handlers may change anything, including the selection, mode and image. Changing the selection inside a `Dragging` handler
  cancels the drag, so an app cannot constrain a drag in progress; it can adjust the result in `Changed`.
  (Decided 2026-12-24.)

## Pixel readout

The library provides a way to read the original value of the pixel under the pointer, before any palette is applied.
Status bars, titles and image-format text stay in the app. **[call]**

## OpenCvSharp5 bridge

- `SetImage(Mat)` for `CV_8UC1`, `CV_8UC3` and `CV_8UC4`. Other types throw `NotSupportedException`, as they do now.
- Overlay methods that take OpenCvSharp points, rectangles and rotated rectangles, matching the current bridge. All but
  those for rectangles and text add half a pixel, because OpenCV's whole numbers are pixel centres.
- Conversions between OpenCvSharp and `System.Drawing` geometry types.
- The `mat.Show()` and `mat.ShowWithHistogram()` viewer windows are left for later. **[call]**

## Reference behaviour

Where this document is silent, the WinForms code decides:

- `CDS.ImageDisplay`: `BitmapDisplay/`, `Overlays/`, `RegionOfInterest/SingleROIManager.cs`, `LineSelection/`
- `CDS.ImageDisplay.OpenCvSharp4`: the bridge
- `CDS.OpenCvSharpPlayground`: `src/CDS.OpenCvSharpPlayground.Controls/`, for mouse modes and points

## Testing

- Port the existing tests along with the logic they cover.
- Drive the real control through Avalonia's headless mode with Skia, checking rendered pixels and simulated input.
  `CDS.CSharpScript2.Avalonia.UITests` is the working example, including its two documented traps. It is on
  `origin/master`; pull the local checkout first, as it is well behind.
- Cover screen scales of 1, 1.5 and 2.
- CI builds and tests on macOS, Windows and Linux. **[call]**
- CI also packs both libraries on every PR, and an app that installs those packages shows an image and checks the result on
  all three platforms. It must pass before a PR can be merged, and a release publishes the same files that it tested.
  (Decided 2026-12-26.)
- Check by hand on a real Mac and a real Windows PC before 1.0.

## Order of work

1. Repo setup, then the control showing an image with zoom, pan, palettes and the `Mat` bridge.
2. Overlays and paint hooks.
3. Selection tools.
4. Release `0.x` packages for the Playground to use.
5. Release 1.0 once the Playground has proved the API.

## Later, not in the first release

- Public shape and style classes, and shapes fixed to the screen.
- Freehand annotations, multiple regions of interest, image list panel, histogram.
- 16-bit and floating-point images. Avalonia draws these with its own brightness scaling (float 0.5 appeared as 186, not
  128), so the library must define the range itself.

- A setting for the size of the full image when `MapImageToDisplayScaleFactor` is used. For now the tools work it out by
  division, which can be a few pixels too large, so apps must clip a selection before reading pixels. (Decided
  2026-12-24. Left out of 0.1 on 2026-12-26: adding it later breaks nothing.)
- A setting to turn off snapping to pixel centres in the line and points tools. (Left out of 0.1 on 2026-12-26: adding it
  later breaks nothing.)

## Related work, designed separately

- **`CDS.OpenCvSharp5Playground`:** new repo; the four-slot Playground app. It includes the settings grid.
- **`CDS.CSharpScript2.AvaloniaEditor`:** must be published to NuGet before the Playground can use it as a package.

## Needs Jon

- Create the GitHub repo and approve its first push.
- Add a NuGet trusted publishing policy for the new repo before the first release.

## Left to the builder

Internal structure, file layout, drawing caches, test organisation, and the demo app's appearance.
