# CLAUDE.md

Avalonia image display panel, and a bridge for OpenCvSharp5. `README.md` covers use;
`docs/superpowers/specs/` holds the design, which is the authority on intended behaviour.
Read `docs/releasing.md` before packing, releasing or changing the public API or the OpenCvSharp5 version.

## Commands

On Jon's Mac, .NET 11 is found first and `global.json` rejects it. Every shell that runs `dotnet` there needs:

```bash
export PATH="/opt/homebrew/opt/dotnet@10/bin:$PATH" DOTNET_ROOT="/opt/homebrew/opt/dotnet@10/libexec"
```

```bash
dotnet build -c Release          # Warnings are errors in Release only
dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests --filter "FullyQualifiedName~ViewTests"
dotnet run --project samples/CDS.ImageDisplay.Avalonia.Demo
```

## Rules

- The control library must not reference OpenCvSharp. The bridge references the managed `OpenCvSharp5` package only; apps,
  the demo and the tests choose the native packages.
- No namespace may contain `Avalonia`, or a segment named exactly `OpenCvSharp`: either hides the real one.
- Package versions go in `Directory.Packages.props` only.
- The sibling repo `CDS.ImageDisplay` (WinForms) is the reference where the spec is silent. Copy from it, but
  never change it from here: commercial apps depend on it.
- Never invalidate a control during `Render`, which includes the paint hooks: Avalonia throws, and the window stops
  drawing. Repaint after overlay or selection changes only through `RequestOverlayRepaint`, which posts it.
- `VirtualDisplay` works in physical screen pixels (panel units × `RenderScaling`) and must not depend on Avalonia.
- Whole numbers are pixel corners here but pixel centres in OpenCV. The bridge adds the half pixel, except for
  rectangles and text; `OverlayManager` never does.
- British English in comments, docs and UI text. XML docs on all public members.
