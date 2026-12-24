# Stage 1: Image Panel and OpenCvSharp5 Bridge Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An Avalonia panel that shows an image, or an OpenCvSharp5 `Mat`, with zoom, pan, fitting and greyscale palettes.

**Architecture:** `VirtualDisplay` does the zoom and pan maths in physical screen pixels, with no Avalonia dependency. `ImageBuffer` owns the pixels and the drawable `WriteableBitmap`. `BitmapDisplayPanel` joins them to Avalonia's properties, input and rendering. The bridge only adapts `Mat` to `IImageSource`.

**Tech Stack:** .NET 10, Avalonia 12.2.2, OpenCvSharp5 5.1.0.20261220, MSTest 4.5.3 on Microsoft.Testing.Platform, AwesomeAssertions 9.6.0, Avalonia.Headless with Skia, MinVer 8.0.0.

**Spec:** `docs/superpowers/specs/2026-12-24-imagedisplay-avalonia-design.md`

**Execution:** Jon chose subagent-driven development on 2026-12-24.

**Scope:** step 1 of the spec's order of work. Overlays and paint hooks, selection tools (with spacebar panning), and packaging and release each get their own plan.

## Global Constraints

- Target `net10.0` only. Everything must build and run on macOS, Windows and Linux.
- Never modify `CDS.ImageDisplay`, `CDS.ImageDisplay.OpenCvSharp4` or `CDS.OpenCvSharpPlayground`. Copy from them.
- No namespace may contain `Avalonia` or a segment named exactly `OpenCvSharp`: either hides the real one.
- `CDS.ImageDisplay.Avalonia` must not reference OpenCvSharp. The bridge references managed `OpenCvSharp5` only.
- Image positions use `System.Drawing` types; positions on the control use Avalonia types.
- Zoom is in physical screen pixels: at zoom 1, one image pixel covers one screen pixel at any screen scale.
- Zoom limits are 0.01 and 200; a zoom within 0.01 of 1 snaps to 1.
- Central package management; no versions in `.csproj` files. MinVer tag prefix `v`. `TreatWarningsAsErrors` in Release.
- British English in comments, docs and UI text. XML docs on all public members. File-scoped namespaces.
- Tests run sequentially (`[assembly: DoNotParallelize]`) and never use fixed sleeps.
- Work on branch `feat/image-panel`. Do not push, or create a GitHub repo, without Jon's approval.
- Commit messages end with `Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>`.

## Review Focus

1. A camera thread calls `SetImage` flat out: the wheel and mouse must still respond (Task 5).
2. The user pans, then resizes the window: the view must not jump back to the image centre (Tasks 2 and 4).
3. The window moves between a Retina and a normal screen: a fitted image stays fitted; otherwise zoom is unchanged (Task 4).
4. A trackpad sends many tiny or one huge scroll delta: zoom changes smoothly and stays within limits (Task 6).
5. The panel is in a tab that is hidden and shown again: the image and view survive, including an image set while hidden (Task 5).

## File Structure

`REF` below means `../CDS.ImageDisplay`, relative to the repo root.

```
CDS.ImageDisplay.Avalonia.slnx, global.json, nuget.config, Directory.Build.props, Directory.Packages.props
.gitignore, .gitattributes, LICENSE, README.md, .github/dependabot.yml, .github/workflows/ci.yml
src/CDS.ImageDisplay.Avalonia/Display/
    PixelFormat.cs  IImageSource.cs  PixelValue.cs            image input and readout types
    GreyscalePalette.cs  GreyscalePaletteMode.cs  GreyscalePaletteTables.cs
    BitmapDisplayMode.cs  DisplayPixelAlign.cs  ZoomLimits.cs
    VirtualDisplay.cs                                          zoom and pan maths
    ImageBuffer.cs                                             pixel copy, palette, WriteableBitmap
    BitmapDisplayPanel.cs                                      properties, image, view, mapping
    BitmapDisplayPanel.Rendering.cs  BitmapDisplayPanel.Input.cs
src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/
    MatImageSource.cs  BitmapDisplayPanelExtensions.cs  DrawingConversionExtensions.cs
samples/CDS.ImageDisplay.Avalonia.Demo/
tests/CDS.ImageDisplay.Avalonia.Tests/                         both libraries
```

## Before Task 1

The .NET 10 SDK (10.0.405) is installed through Homebrew as `dotnet@10`, beside .NET 11. `dotnet test --project` and `--filter` were checked with it on 2026-12-24. Every shell that runs `dotnet` in this repo needs:

```bash
export PATH="/opt/homebrew/opt/dotnet@10/bin:$PATH" DOTNET_ROOT="/opt/homebrew/opt/dotnet@10/libexec"
```

Without it, .NET 11 is found first and `global.json` rejects it with "A compatible .NET SDK was not found".

---

### Task 1: Repo setup and greyscale palettes

**Files:**
- Create: the root files above except `ci.yml`, both `src` projects, the test project
- Create: `src/CDS.ImageDisplay.Avalonia/Display/GreyscalePalette.cs`, `GreyscalePaletteMode.cs`, `GreyscalePaletteTables.cs`
- Test: `tests/CDS.ImageDisplay.Avalonia.Tests/HeadlessTestSession.cs`, `Display/GreyscalePaletteTests.cs`

**Interfaces:**
- Produces: `GreyscalePalette` with the public members of the original (`EntryCount`, `Colors`, indexer, `ForMode`, `FromColors`, `FromStops`) plus `internal ReadOnlySpan<uint> Bgra32Entries`; `GreyscalePaletteMode` with the same members in the same order; `HeadlessTestSession.RunAsync(Func<Task> test)`.

- [ ] **Step 1: Create the repo files.** `git switch -c feat/image-panel`. Then:
  - `global.json`: exactly as in `../Docs/project-standards.md`. `nuget.config`: copy from `../CDS.OpenCvSharpPlayground`.
  - `Directory.Build.props`: copy from `../CDS.OpenCvSharpPlayground`. Remove the WinForms properties and `MinVerMinimumMajorMinor`, and keep `IsPackable` false.
  - `Directory.Packages.props`: central management and transitive pinning on; MinVer as a `GlobalPackageReference`; the versions in Tech Stack.
  - `.github/dependabot.yml`, `.gitattributes`, `.gitignore`, `LICENSE`: copy from `REF`.
- [ ] **Step 2: Create the projects.**
  - Library: references `Avalonia`; `AllowUnsafeBlocks`, `GenerateDocumentationFile` and `IsPackable` true; `RootNamespace` `CDS.ImageDisplay`; `InternalsVisibleTo` the tests.
  - Bridge: references the library and `OpenCvSharp5`; `RootNamespace` `CDS.ImageDisplay.OpenCv`; also packable, documented and visible to the tests.
  - Tests: executable with `EnableMSTestRunner`; references `MSTest`, `AwesomeAssertions`, `Avalonia.Headless`, `Avalonia.Skia`, and the native runtimes `OpenCvSharp5.runtime.osx.arm64`, `.runtime.osx.x64`, `.runtime.win`, `.runtime.win-arm64` and `.official.runtime.linux-x64.slim`. Root namespace `CDS.ImageDisplay.Tests`.
- [ ] **Step 3: Add the headless session.** Port `HeadlessTestSession.cs` from `git -C ../CDS.CSharpScripting2 show origin/master:CDS.CSharpScript2.Avalonia.UITests/HeadlessTestSession.cs`, using a plain `Application`. Keep the `Func<Task<TResult>>` overload and `DisposeAsync`; the comments there explain why. Add one test proving that a failed assertion inside `RunAsync` reaches the caller:

```csharp
[TestMethod]
public async Task RunAsync_BodyThrowsAfterAwait_Propagates()
{
    Func<Task> act = () => HeadlessTestSession.RunAsync(async () => { await Task.Yield(); throw new InvalidOperationException("seen"); });
    await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("seen");
}
```

- [ ] **Step 4: Port the palette tests.** Copy `REF/UnitTests/BitmapDisplay/GreyscalePaletteTests.cs`, changing namespaces only, and add:

```csharp
[TestMethod]
public void Bgra32Entries_HighlightSaturated_IsOpaqueRedAt255()
    => GreyscalePalette.ForMode(GreyscalePaletteMode.HighlightSaturated).Bgra32Entries[255].Should().Be(0xFFFF0000u);
```

- [ ] **Step 5: Run `dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests`.** Expected: build fails, `GreyscalePalette` not found.
- [ ] **Step 6: Port the three palette files** from `REF/CDS.ImageDisplay.WinForms/BitmapDisplay/` to namespace `CDS.ImageDisplay.Display`. Drop `CopyTo(ColorPalette)` and add `Bgra32Entries` (each entry is `0xAARRGGBB`).
- [ ] **Step 7: Run the tests again.** Expected: all pass. Also run `dotnet build -c Release`: no warnings.
- [ ] **Step 8: Commit** `feat: repo setup and greyscale palettes`.

---

### Task 2: Zoom and pan maths

**Files:**
- Create: `Display/VirtualDisplay.cs`, `BitmapDisplayMode.cs`, `DisplayPixelAlign.cs`, `ZoomLimits.cs`
- Test: `Display/VirtualDisplayTests.cs`, `Display/FitToWindowSampleData.cs`

**Interfaces:**
- Produces: `internal sealed class VirtualDisplay` with the original's members and signatures, in physical pixels; `public static class ZoomLimits { const float MinZoom, MaxZoom, SnapToZoom1Tolerance }`, replacing `Consts`; public enums `BitmapDisplayMode` and `DisplayPixelAlign`, unchanged.

- [ ] **Step 1: Port `VirtualDisplayTests.cs` and `FitToWindowSampleData.cs`** from `REF/UnitTests/BitmapDisplay/`, changing only namespaces and `Consts` to `ZoomLimits`. Add the one deliberate change in behaviour:

```csharp
[TestMethod]
public void DisplaySize_ChangedInFreeModeAfterPan_KeepsTheCentredImagePointCentred()
{
    var display = new VirtualDisplay((_, _) => { }) { ImageSize = new Size(1000, 1000), DisplaySize = new Size(400, 400), Mode = BitmapDisplayMode.Free };
    display.Zoom = 2f;
    display.TargetDisplayCentre = new PointF(50, 120);
    PointF before = display.MapDisplayToImage(new PointF(200, 200));

    display.DisplaySize = new Size(600, 300);

    PointF after = display.MapDisplayToImage(new PointF(300, 150));
    after.X.Should().BeApproximately(before.X, 0.01f);
    after.Y.Should().BeApproximately(before.Y, 0.01f);
}
```

- [ ] **Step 2: Run them.** Expected: build fails, `VirtualDisplay` not found.
- [ ] **Step 3: Port the class.** In the `DisplaySize` setter, in `Free` mode, move `targetDisplayCentre` by half the change in size. The original resets it to the new centre, which loses the user's pan. Say so in a comment.
- [ ] **Step 4: Run with `--filter "FullyQualifiedName~VirtualDisplayTests"`.** Expected: all pass, with no ported assertion edited.
- [ ] **Step 5: Commit** `feat: zoom and pan maths, keeping the view when resized`.

---

### Task 3: Image buffer

**Files:**
- Create: `Display/PixelFormat.cs`, `IImageSource.cs`, `PixelValue.cs`, `ImageBuffer.cs`
- Test: `Display/ImageBufferTests.cs`, `Display/BufferImageSource.cs`

**Interfaces:**
- Consumes: `GreyscalePalette.Bgra32Entries`.
- Produces:

```csharp
public enum PixelFormat { Gray8, Bgr24, Bgra32 }
public interface IImageSource { int Width { get; } int Height { get; } int Stride { get; } IntPtr Scan0 { get; } PixelFormat PixelFormat { get; } }
public readonly record struct PixelValue(PixelFormat Format, byte Blue, byte Green, byte Red, byte Alpha);

internal sealed class ImageBuffer
{
    WriteableBitmap? Bitmap { get; }          // Bgra8888, AlphaFormat.Unpremul, 96 dpi
    System.Drawing.Size Size { get; }         // Size.Empty when there is no image
    GreyscalePalette Palette { get; set; }    // setting it redraws a Gray8 image from the kept source
    void SetImage(IImageSource? source);      // null, or zero width or height, clears
    static void Validate(IImageSource source);
    bool TryGetPixel(int x, int y, out PixelValue value);
}
```

- [ ] **Step 1: Write the tests.** Port `BufferImageSource.cs` and all seven `ImageWrapperCopyTests` from `REF/UnitTests/BitmapDisplay/`, reading results from the locked `Bitmap`. Add:
  - `SetImage_Bgr24_IsOpaque`: source bytes `10,20,200` give bitmap bytes `10,20,200,255`.
  - `Palette_ChangedAfterSetImage_RedrawsWithoutTheSource`: a `Gray8` value 255, the source buffer then overwritten with 0, palette set to `HighlightSaturated`: bitmap bytes are `0,0,255,255`.
  - `TryGetPixel_Gray8WithPalette_ReturnsTheOriginalValue`: value 77 under `Fire` gives `new PixelValue(PixelFormat.Gray8, 77, 77, 77, 255)`.
  - `TryGetPixel_OutsideImage_ReturnsFalse`: for `(-1,0)`, `(0,-1)`, `(Width,0)` and `(0,Height)`, and with no image.
  - `Validate_StrideShorterThanARow_ThrowsArgumentException` and `Validate_UndefinedPixelFormat_ThrowsArgumentException`.
- [ ] **Step 2: Run them.** Expected: build fails, `ImageBuffer` not found.
- [ ] **Step 3: Implement `ImageBuffer`.** Convert row by row, reading nothing past the last pixel of the last row. Keep a packed `byte[]` for `Gray8` only; reuse it and the bitmap while the size is unchanged. `TryGetPixel` reads the packed copy for `Gray8` and the bitmap otherwise. Creating and writing a `WriteableBitmap` off the UI thread is safe (tested).
- [ ] **Step 4: Run with `--filter "FullyQualifiedName~ImageBufferTests"`.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: image buffer with palettes and pixel readout`.

---

### Task 4: The panel

**Files:**
- Create: `Display/BitmapDisplayPanel.cs`, `Display/BitmapDisplayPanel.Rendering.cs`
- Test: `Display/PanelHost.cs`, `Display/BitmapDisplayPanelViewTests.cs`, `Display/BitmapDisplayPanelRenderingTests.cs`

**Interfaces:**
- Consumes: `VirtualDisplay`, `ImageBuffer`.
- Produces:

```csharp
public partial class BitmapDisplayPanel : Control
{
    // Styled properties. Zoom and DisplayMode bind two-way by default.
    double Zoom; BitmapDisplayMode DisplayMode; GreyscalePaletteMode GreyscalePaletteMode;
    GreyscalePalette? CustomGreyscalePalette; bool SmoothWhenReduced /* true */; IBrush? Background /* Transparent */;

    void SetImage(IImageSource? source); void SetImage(Avalonia.Media.Imaging.Bitmap? image); void ClearImage();
    System.Drawing.Size ImageSize { get; }  Avalonia.Rect PaintRect { get; }  GreyscalePalette EffectiveGreyscalePalette { get; }
    event EventHandler? ImageSizeChanged; event EventHandler? PaintRectChanged;
    float MapImageToDisplayScaleFactor { get; set; }
    Avalonia.Point MapImageToDisplay(PointF imagePoint, DisplayPixelAlign align);
    Avalonia.Rect MapImageToDisplay(RectangleF imageRect, DisplayPixelAlign align);
    double MapImageToDisplay(float imageDistance);
    PointF MapDisplayToImage(Avalonia.Point displayPoint);
    RectangleF MapDisplayToImage(Avalonia.Rect displayRect);
    bool TryGetPixel(int x, int y, out PixelValue value);
    void CentreImage();
}
// Tests only: a shown headless window holding one panel.
internal sealed class PanelHost : IDisposable
{
    PanelHost(double width, double height, double scale);
    BitmapDisplayPanel Panel { get; } Window Window { get; }
    void SetScale(double scale); void Resize(double width, double height); void Settle();   // Settle runs dispatcher jobs
    System.Drawing.Color FramePixel(int x, int y);                                          // physical pixels
}
```

- [ ] **Step 1: Write the view tests**, each inside `HeadlessTestSession.RunAsync`. All use a 100×50 image in a 200×200 panel unless stated:

| Test | Expected |
|---|---|
| `NewImage_ByDefault_IsFitted` at scale 1, 1.5, 2 | `PaintRect` = (0, 50, 200, 100); `Zoom` = 2 × scale |
| `ActualSize_AtScale_CoversOnePhysicalPixelPerImagePixel` at 1, 1.5, 2 | `Zoom` = 1; `PaintRect.Width` = 100 / scale |
| `Resize_WhileFitted_Refits` to 400×400 | `PaintRect` = (0, 100, 400, 200) |
| `ScaleChanged_WhileFitted_StaysFitted` 1 to 2 | `PaintRect` unchanged, `Zoom` 2 then 4 |
| `ScaleChanged_WhileFree_KeepsZoom` 1 to 2 with `Zoom` 3 | `Zoom` stays 3 |
| `ZoomSetInCode_WhileFitted_SwitchesToFree` | `DisplayMode` = `Free`, `Zoom` as set |
| `SameSizeImage_AfterZoom_KeepsTheView` | `PaintRect` unchanged |
| `DifferentSizeImage_AfterZoomFromFit_Refits` 50×50 | `DisplayMode` = `FitToWindowCentred`, `PaintRect` = (0, 0, 200, 200) |
| `DifferentSizeImage_WhenAppChoseFree_KeepsZoom` | `DisplayMode` = `Free`, `Zoom` unchanged |
| `SettingFitMode_AfterZoom_RestoresTheFit` | `PaintRect` = (0, 50, 200, 100) |
| `Zoom_BeyondLimits_IsClamped` 500 and 0.0001 | 200 and 0.01 |
| `Zoom_NotFinite_Throws` NaN | `ArgumentException` |
| `MapThereAndBack_AtScale2_ReturnsTheSamePoint` (12.5, 7.25) | equal within 0.001 |
| `MapImageToDisplay_Centre_IsHalfAPixelIn` at zoom 4, scale 1 | `TopLeft` result plus (2, 2) |

- [ ] **Step 2: Write the rendering tests:**
  - `ActualSize_Checkerboard_IsPixelExact` at scales 1, 1.5 and 2: every physical pixel inside `PaintRect` equals the image pixel. Size the panel so that `PaintRect` starts on a whole physical pixel.
  - `Reduced_Checkerboard_IsSmoothed`: a one-pixel checkerboard at zoom 0.5 gives greys from 64 to 191; with `SmoothWhenReduced` false, only 0 or 255.
  - `PaletteChanged_RepaintsTheSameImage`: grey 255 turns from white to red under `HighlightSaturated`.
  - `CustomPalette_NotSet_ShowsStandard`.
  - `NoImage_ShowsTheHatch`: the frame contains `#303030`, and `#585858` lines.
  - `SetImage_AvaloniaBitmap_ShowsItsColours`: an `Rgba8888` red bitmap appears red.
- [ ] **Step 3: Run them.** Expected: build fails, `BitmapDisplayPanel` not found.
- [ ] **Step 4: Implement the panel.** Decisions the tests do not fix:
  - `VirtualDisplay.DisplaySize` is `Bounds.Size` × `RenderScaling`, rounded. Refresh it when bounds change, on `TopLevel.ScalingChanged`, and on attaching to the visual tree.
  - When a gesture or `Zoom` leaves a centred mode, remember that mode and return to it when an image of a different size arrives. Setting `DisplayMode` in code forgets it.
  - Update `Zoom` and `DisplayMode` from inside with `SetCurrentValue`, so that app bindings survive, with a guard against re-entry.
  - Interpolation is `None` at zoom 1 and above, and when `SmoothWhenReduced` is false; otherwise `MediumQuality`.
  - `ClipToBounds` is true. Always fill the bounds with `Background`, or the empty area receives no pointer input.
  - `SetImage(Bitmap)` copies with `Bitmap.CopyPixels(ILockedFramebuffer)` into a temporary `Bgra8888` bitmap, which also converts the format.
- [ ] **Step 5: Run the whole test project.** Expected: all pass.
- [ ] **Step 6: Commit** `feat: image panel with fitting, zoom, palettes and coordinate mapping`.

---

### Task 5: Images from any thread

**Files:**
- Modify: `Display/BitmapDisplayPanel.cs`
- Test: `Display/BitmapDisplayPanelThreadingTests.cs`

**Interfaces:**
- Consumes: `ImageBuffer`, `PanelHost`.
- Produces: `SetImage` and `ClearImage` callable from any thread. Signatures are unchanged.

- [ ] **Step 1: Write the tests:**
  - `SetImage_FromWorker_CopiesBeforeReturning`: the worker sets grey 200, overwrites its buffer with 0, then ends; after `Settle()` the panel shows 200.
  - `SetImage_ManyFromWorker_ShowsOnlyTheLatest`: 50 images before `Settle()`; the last is shown and `PaintRectChanged` fires at most once.
  - `SetImage_FromUIThreadAfterWorker_IsNotReplacedByTheOlderImage`.
  - `ClearImage_FromWorker_RemovesTheImage`: `ImageSize` is `Size.Empty`.
  - `SetImage_InvalidStrideFromWorker_ThrowsToTheCaller`, and the previous image is still shown.
  - `SetImage_FloodFromUIQueue_DoesNotStarveInput`: a worker sets images in a loop until a wheel event sent through the headless window reaches a `PointerWheelChanged` handler; fail after 10 seconds.
  - `SetImage_WhileDetached_AppearsWhenReattached`: remove the panel from the window, set an image from a worker, add it back; the image is shown and fitted.
  - `DetachAndReattach_KeepsImageAndView` with `Zoom` 3.
  - `Zoom_SetFromWorker_Throws`: `InvalidOperationException`.
- [ ] **Step 2: Run them.** Expected: the worker tests fail with a wrong-thread exception.
- [ ] **Step 3: Implement.** Follow `SetImageIndirectlyFromNonUIThread` and `ApplyPendingImage` in `REF/CDS.ImageDisplay.WinForms/BitmapDisplay/BitmapDisplayPanel.cs`: a second `ImageBuffer` filled under a lock, swapped in on the UI thread, with at most one post outstanding. Post with `DispatcherPriority.Background`. At `Default`, a fast producer blocks all input (tested), so record that in a comment. Raise events outside the lock.
- [ ] **Step 4: Run the whole test project three times.** Expected: all pass each time.
- [ ] **Step 5: Commit** `feat: set images from any thread`.

---

### Task 6: Zooming and panning by hand

**Files:**
- Create: `Display/BitmapDisplayPanel.Input.cs`
- Test: `Display/BitmapDisplayPanelInputTests.cs`

**Interfaces:**
- Produces: styled properties `bool IsViewLocked` (false) and `BitmapDisplayPanel? ViewSource` (null); `internal void ZoomAbout(Avalonia.Point position, double factor)`.

- [ ] **Step 1: Write the tests**, sending real input through the headless window:
  - `Wheel_OneNotch_ZoomsBy1Point24AboutThePointer`: `Zoom` is multiplied by 1.24, the image point under the pointer moves by less than 0.01 image pixels, and `DisplayMode` becomes `Free`.
  - `Wheel_UpThenDown_ReturnsToTheSameZoom`, starting from zoom 2 at scale 1.
  - `Wheel_TenTenthsOfANotch_EqualsOneNotch`, within 0.001, starting from zoom 2.
  - `Wheel_HugeDelta_StaysWithinLimits`: deltas of 10000 and -10000 give 200 and 0.01.
  - `Drag_LeftButton_PansByTheDistanceDragged` at scales 1 and 2: `PaintRect` moves by exactly the pointer movement.
  - `Drag_RightButton_DoesNothing`.
  - `Drag_CaptureLost_StopsPanning`: later moves without a press do not pan.
  - `Locked_WheelAndDrag_DoNothing`, while setting `Zoom` in code still works.
  - `NoImage_WheelAndDrag_KeepTheMode`.
  - `ViewSource_SourceZoomedOrPanned_FollowerMatches`: `Zoom` and `PaintRect` equal for panels of equal size.
  - `ViewSource_SetToNull_StopsFollowing`; `ViewSource_SetToItself_Throws` with `ArgumentException`.
  - `ViewSource_FollowerGetsNewImageSize_StillMatches`, and the same after the follower is resized.
- [ ] **Step 2: Run them.** Expected: `Wheel_OneNotch…` fails because the zoom is unchanged.
- [ ] **Step 3: Implement.** The wheel factor is `Math.Pow(1.24, e.Delta.Y)`, which matches WinForms for one notch. A tiny delta near zoom 1 must not be swallowed by the snap: accumulate gesture zoom unsnapped and apply the snap only to the displayed value. Handle `PointerTouchPadGestureMagnify` with factor `1 + e.Delta.X`. Mark handled events as handled. Capture the pointer while dragging. A follower copies the source's zoom and both target centres, as `SyncPaintRectFromOther` does.
- [ ] **Step 4: Add `Wheel_ManyTinyDeltasFromZoom1_StillZooms`**: 100 deltas of 0.01 from zoom 1 give 1.24, within 0.001. Run the whole test project. Expected: all pass.
- [ ] **Step 5: Commit** `feat: wheel, trackpad and drag gestures, view lock and following`.

---

### Task 7: OpenCvSharp5 bridge

**Files:**
- Create: `src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/MatImageSource.cs`, `BitmapDisplayPanelExtensions.cs`, `DrawingConversionExtensions.cs`
- Test: `tests/CDS.ImageDisplay.Avalonia.Tests/OpenCv/MatDisplayTests.cs`, `DrawingConversionExtensionsTests.cs`

**Interfaces:**
- Consumes: `IImageSource`, `BitmapDisplayPanel.SetImage`.
- Produces, in namespace `CDS.ImageDisplay.OpenCv`: `static void SetImage(this BitmapDisplayPanel panel, Mat? image)`; the ten conversions in `../CDS.ImageDisplay.OpenCvSharp4/CDS.ImageDisplay.OpenCvSharp4/DrawingConversionExtensions.cs` with the same names; and the half-pixel pair `PointF ToPixelCornerPointF(this Point2f)` (adds 0.5) and `Point2f ToPixelCentrePoint2f(this PointF)` (subtracts 0.5).

- [ ] **Step 1: Write the tests.** Port `DrawingConversionExtensionsTests.cs`, and add:
  - `SetImage_SupportedType_ShowsItsColour` for `CV_8UC1` (77), `CV_8UC3` and `CV_8UC4` (B 10, G 20, R 200).
  - `SetImage_SubMat_ShowsOnlyTheRegion`: a region of a wider `Mat`, whose stride exceeds its row length.
  - `SetImage_MatDisposedStraightAfter_StillShows`, from a worker thread.
  - `SetImage_UnsupportedType_Throws`: `CV_16UC1` and `CV_32FC1` give `NotSupportedException`, and the previous image stays.
  - `SetImage_NullOrEmpty_ClearsTheImage`.
  - `PixelCentreConversion_RoundTrips`: `Point2f(3, 4)` gives `PointF(3.5, 4.5)` and back.
- [ ] **Step 2: Run them.** Expected: build fails, `SetImage(Mat)` not found.
- [ ] **Step 3: Implement**, adapting `MatImageSource` from the same reference project. Check for an empty `Mat` before its type. The exception message lists the three supported types and the type received. Call `GC.KeepAlive(image)` after the copy.
- [ ] **Step 4: Run the whole test project.** Expected: all pass.
- [ ] **Step 5: Commit** `feat: show OpenCvSharp5 images`.

---

### Task 8: Demo app, README and CI

**Files:**
- Create: `samples/CDS.ImageDisplay.Avalonia.Demo/` (`Program.cs`, `App.axaml`, `MainWindow.axaml`, `.cs` files), `.github/workflows/ci.yml`, `README.md`, `CLAUDE.md`
- Test: `tests/CDS.ImageDisplay.Avalonia.Tests/Demo/DemoWindowTests.cs`

**Interfaces:**
- Consumes: the public API of both libraries.

- [ ] **Step 1: Write `MainWindow_Opens_WithAnImageInBothPanels`**: show the demo's `MainWindow` headlessly; both panels, named `LeftPanel` and `RightPanel`, have a non-empty `ImageSize`. Run it; expected: build fails.
- [ ] **Step 2: Build the demo** with the Fluent theme and compiled bindings:
  - Two panels side by side: the original, and a Canny edge image made with OpenCvSharp5.
  - A generated test image at start-up (gradient, one-pixel checkerboard and text), plus Open for a file.
  - Controls for display mode, palette, smoothing, view lock and "right follows left", all bound in XAML.
  - A "live" switch that feeds frames from a worker thread.
  - A status line with image position, original pixel value and zoom.
- [ ] **Step 3: Run the whole test project.** Expected: all pass.
- [ ] **Step 4: Write `ci.yml`**: a matrix of `macos-latest`, `windows-latest` and `ubuntu-latest`; `fetch-depth: 0`; Release build, then the tests. Copy the pinned action versions and the dependency-review job from `REF/.github/workflows/ci.yml`.
- [ ] **Step 5: Write `README.md`** (what it is, both packages, a XAML and a `Mat` example, the choice of native runtime package) and a short `CLAUDE.md` (layout, coordinate spaces, test traps, the `dotnet@10` path).
- [ ] **Step 6: Run the demo on this Mac**: `dotnet run --project samples/CDS.ImageDisplay.Avalonia.Demo`. Ask Jon to check:
  - at actual size the checkerboard is crisp;
  - two-finger scrolling and pinching feel right, and pinching out enlarges the image;
  - panning a reduced 12-megapixel image is smooth;
  - in live mode the window still responds.

  Headless tests cannot cover these. If panning a reduced image is not smooth, raise it with Jon: the spec allows for porting "smooth when idle".
- [ ] **Step 7: Commit** `feat: demo app, README and CI`.

## After Stage 1

- Ask Jon to approve creating the GitHub repo and the first push. Only then does CI run on Windows and Linux. Stage 1 is not finished until all three pass.
- Then add the repo to `repos.json` and to `Docs/repo-compliance-checklist.md` in the parent folder.
- Write the plan for stage 2, overlays and paint hooks.
