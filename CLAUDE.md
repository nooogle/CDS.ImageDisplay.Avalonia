# CLAUDE.md

Avalonia image display panel, and a bridge for OpenCvSharp5. `README.md` covers use;
`docs/superpowers/specs/` holds the design, which is the authority on intended behaviour.

## Commands

On Jon's Mac, .NET 11 is found first and `global.json` rejects it. Every shell that runs `dotnet` needs:

```bash
export PATH="/opt/homebrew/opt/dotnet@10/bin:$PATH" DOTNET_ROOT="/opt/homebrew/opt/dotnet@10/libexec"
```

```bash
dotnet build -c Release          # Warnings are errors in Release only
dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests --filter "FullyQualifiedName~ViewTests"
dotnet run --project samples/CDS.ImageDisplay.Avalonia.Demo
```

Pack, check the packages, and use them in an app. It must print `PASS`; add `-- --stay` to keep its window open:

```bash
rm -rf artifacts tests/PackageTest/feed tests/PackageTest/packages
dotnet pack -c Release -o artifacts && pwsh eng/Test-Packages.ps1 -Folder artifacts
mkdir tests/PackageTest/feed && cp artifacts/*.nupkg tests/PackageTest/feed
dotnet run --project tests/PackageTest
```

## Layout

- `src/CDS.ImageDisplay.Avalonia/Display/`: the control. Must not reference OpenCvSharp.
  - `VirtualDisplay`: zoom and pan maths, in physical pixels. No Avalonia dependency.
  - `ImageBuffer`: the pixels, the palette and the drawable bitmap.
  - `BitmapDisplayPanel`: joins them to Avalonia. Split into properties and image, `.Input`, `.Rendering`
    (with the paint hooks), `.Overlays` (with the exported image) and `.Selection` (mouse mode, focus, keys, cursor).
- `src/CDS.ImageDisplay.Avalonia/Overlays/`: shapes and text over the image. `OverlayManager` holds them, for any
  thread. Must not reference OpenCvSharp either.
- `src/CDS.ImageDisplay.Avalonia/Selection/`: the region, line and points tools. Each owns its selection, drag and
  drawing; the panel routes input to them. UI thread only. Must not reference OpenCvSharp.
- `src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/`: the bridge. References managed `OpenCvSharp5` only; apps,
  the demo and the tests choose the native packages.
- `samples/`: the demo app. `tests/`: one project for both libraries and the demo.
- `tests/PackageTest/`: an app that uses the packed packages, as any app would. Not in the solution, and inherits nothing
  from the repo except package versions. Always delete `feed` and `packages` first, or it may test an old build.
- `eng/`: `Test-Packages.ps1`, which checks what the packages contain. CI runs it.

## Releasing

- An annotated tag, such as `v0.1.0` or `v0.1.0-rc.1`, on `master` releases both packages at that version. Only Jon
  decides to push one. `release.yml` runs all of `ci.yml`, then publishes the very files that were tested. Never publish
  from a computer.
- If publishing fails part way, re-run the failed job. It skips what is already on NuGet. A version can never be reused.
- The managed and native OpenCvSharp5 packages must be exactly the same version, so update them together in
  `Directory.Packages.props`. When a release raises that version, its notes must tell apps to update their native packages.
- Packing fails on a breaking API change since `PackageValidationBaselineVersion` in `Directory.Build.props`. After each
  release is on NuGet, raise it to that release. If Jon approves a break, record it with
  `dotnet pack -c Release -p:ApiCompatGenerateSuppressionFile=true` and commit the `CompatibilitySuppressions.xml` files.
  Delete them when raising the version.

## Rules

- No namespace may contain `Avalonia`, or a segment named exactly `OpenCvSharp`: either hides the real one.
- Package versions go in `Directory.Packages.props` only.
- The sibling repo `CDS.ImageDisplay` (WinForms) is the reference where the spec is silent. Copy from it, but
  never change it from here: commercial apps depend on it.
- Never invalidate a control during `Render`, which includes the paint hooks: Avalonia throws, and the window stops
  drawing. Overlay changes made then post their repaint (`RequestOverlayRepaint`), and selection tools
  repaint only through that.
- British English in comments, docs and UI text. XML docs on all public members.

## Coordinate spaces

| Space | Types | Notes |
|---|---|---|
| Image | `System.Drawing` | Measured from the top-left corner of the top-left pixel |
| Panel | Avalonia `Point`, `Rect` | Device-independent units |
| Physical screen pixels | `System.Drawing`, inside `VirtualDisplay` | Panel units × `RenderScaling`. `Zoom` is in these, so 1 is one screen pixel per image pixel |

Whole numbers are pixel corners here but pixel centres in OpenCV, so the bridge adds half a pixel to OpenCvSharp
positions, except rectangles and text. `OverlayManager` itself never adds it.

## Test traps

- Run UI tests through `HeadlessTestSession.RunAsync`. Passing a `Func<Task>` straight to Avalonia's
  `Dispatch` returns as soon as the test starts, so it passes without checking anything.
- One headless dispatcher serves the whole assembly, so tests must not run in parallel.
- `PanelHost` caches the captured frame. Call `Settle()` after each change, before `FramePixel`.
- The test application has no theme, so ordinary controls have no templates. `DemoWindowTests` adds the
  Fluent theme to the application, before creating the window, and removes it afterwards.
- Pass held buttons as `RawInputModifiers` to `MouseMove` and `MouseDown`, or the move looks like a lost release and
  a second button like a new press.
- To test use from another thread, start a real `Thread`: `Task.Run(…).Result` can run on the waiting UI thread.
- Never use fixed sleeps: run dispatcher jobs until a condition holds, with a time limit.
