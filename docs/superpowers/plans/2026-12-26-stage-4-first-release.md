# Stage 4: First NuGet Release Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Publish `CDS.ImageDisplay.Avalonia` and `CDS.ImageDisplay.Avalonia.OpenCvSharp5` to NuGet at one 0.x version, proven by an app that installs the packages themselves on macOS, Windows and Linux.

**Architecture:** `ci.yml` gains a job that packs both libraries and one that runs a small app against those packages on each platform. `release.yml` runs the whole of `ci.yml` for a `v` tag, then publishes the very files that were tested. Only that last job can publish, and it builds nothing.

**Tech Stack:** .NET 10, MinVer 8.0.0, GitHub Actions, NuGet trusted publishing, CycloneDX 6.3.2, PowerShell 7 for the package check. No new dependency for either library.

**Spec:** `docs/superpowers/specs/2026-12-24-imagedisplay-avalonia-design.md`, sections "Repo contents", "Order of work", "Later" and "Needs Jon".

**Scope:** step 4 of the spec's order of work. Not included: the Playground, new features, 1.0.

"(tested)" marks behaviour checked by experiment on this Mac on 2026-12-26, in scratch clones with .NET SDK 10.0.405.

## Progress

Tasks 1 to 6 were done on 2026-12-26, on `feat/first-release` and PR #4. Differences from the plan:

- **Task 2:** `/artifacts/` was not added to `.gitignore`, because `artifacts/` was already there.
- **Task 4:** a real window opened on all three of GitHub's platforms, so the headless fallback was not needed.
- **Task 5:** the two `.nupkg` pushes have `--no-symbols`. Without it, `dotnet` also pushes the `.snupkg` beside each one.
- **Task 3:** after the review, the package test also fails if its window closes before the checks have finished.
- **J1 and J5** were applied with `gh` on 2026-12-26.

## Where things stand (checked 2026-12-26)

- Stages 1 to 3 are on `master` at 8c17950, and CI passed there on all three platforms. All 889 tests pass locally in Release.
- Jon has done the stage 3 hand checks in the demo.
- There are no tags, and neither package ID exists on nuget.org.
- The packages build today, but with the description "Package Description", no licence or README, and version `0.0.0-alpha.0.24` (tested).

## Approved by Jon with this plan on 2026-12-26

Jon accepted every recommendation below, so each one is now the decision. The plan is to be carried out natively, with one review at the end.

1. **First version.** Recommend `v0.1.0-rc.1`, then `v0.1.0` on the same commit once the Playground has restored it. A version can never be reused on NuGet, and first releases of other repos have failed on publishing setup. Both tags on one commit give `0.1.0` (tested).
2. **How the bridge depends on the control.** Recommend a plain minimum, `>=` its own version, and a README line saying to update both together. The alternative is an exact `[0.1.0]`. Mixing versions is then a restore warning, NU1608, instead of silent (tested), but it needs a target that hooks into a private part of the .NET SDK.
3. **Avalonia and OpenCvSharp5 ranges.** Recommend minimums only: `Avalonia >= 12.2.2` and `OpenCvSharp5 >= 5.1.0.20261220`, the versions we test. An upper limit below the app's Avalonia makes its restore fail with NU1107 until it references `Avalonia` directly (tested).
4. **Remove `ToDrawingPointF(Point2f)` and `ToOpenCvPoint2f(PointF)` from the public API.** Recommend yes. They copy a position without the half-pixel shift, and sit beside the correct methods in the completion list. The spec says the shift is never silent. They can come back later; removing them later would break apps.
5. **Make `PixelValue` read-only to apps, with no public constructor.** Recommend yes. Its constructor lists five values, so 16-bit support would have to break it.
6. **Give `MapImageToDisplay` a default of `DisplayPixelAlign.TopLeft`.** Recommend yes. It is right for every position in this library, and the README always passes it.
7. **The two settings put off in stage 3.** Recommend leaving both out of 0.1. Each can be added later without breaking anything, and the old Playground does not use the scale factor. See "Public API".
8. **Names kept from WinForms** although they are not ideal, such as `TextPanelStdMsgTypes`. Recommend keeping them, so that Playground scripts need little change, as the spec says.
9. **Icon.** Recommend none. No `CDS.*` package has one, and one can be added at any time.
10. **Test the packages on every PR, and require it.** Recommend yes. It adds four jobs, and packaging faults then show before a tag exists.
11. **`global.json` now needs SDK 10.0.400 or later**, but `project-standards.md` gives 10.0.100. Recommend keeping your change and wording the standard as "10.0.100 or later". Anyone building with an older 10.0 SDK must update.
12. **GitHub settings.** May I apply J1 and J5 below with `gh`, or will you? Recommend that I do, when each is due.
13. **How to carry out the plan.** Recommend native execution with one review at the end: the tasks are few, small and build on each other.

## Public API

Reviewed: every public and protected member of both libraries.

**Change before 0.1** (Task 1): decisions 4, 5 and 6, plus three wrong comments:

- `DisplayPixelAlign` says it aligns to a "display pixel". It chooses which part of the *image* pixel a whole-numbered position means: its top-left corner or its centre.
- `BitmapDisplayMode.ActualSizeCentred` says "set to the zoom to 1".
- `BitmapDisplayMode.Free` does not say that the user's zoom or pan also selects it.

**Keep, on purpose**

| Name | Why it was considered |
|---|---|
| `OverlayManager.Enabled` | The tools use `IsVisible` and `IsLocked`. This is the WinForms name. |
| `TextPanelStdMsgTypes` | Plural and abbreviated. This is the WinForms name. |
| `AddEllipse` takes full axes, `AddDonut` takes half axes | Inconsistent, but as in WinForms. Changing one would silently alter ported code. |
| `RegionChanged`, `LineChanged`, `PointsChanged` | Not raised for changes made in code, unlike most .NET `Changed` events. Decided 2026-12-24, and documented. |
| `PixelFormat`, `DashStyle`, `FontStyle` | Same names as Avalonia types. The spec wants the WinForms names; the README explains the last two. |
| `ZoomLimits` are `float` while `Zoom` is `double` | They equal the limits that `Zoom` really reaches. |
| `BitmapDisplayPanel` is not sealed | Normal for an Avalonia control. |

Nothing else needs hiding: the shapes, `VirtualDisplay`, `ImageBuffer` and `MatImageSource` are internal already, and apps cannot derive from `SelectionTool`.

**The two settings put off in stage 3**

| Setting | If added later | Why it can wait |
|---|---|---|
| Turn pixel snapping off | `bool SnapToPixelCentres`, default `true`, an Avalonia property on `LineTool` and `PointsTool`. `RegionTool` always uses whole pixels. | The default keeps today's behaviour. The old Playground's points do not snap, so building the new one will show whether it is needed. |
| The full image's size with `MapImageToDisplayScaleFactor` | `System.Drawing.Size? MappedImageSize` on the panel, default `null`, meaning worked out by division as now | The default keeps today's behaviour. The README shows how to clip a selection meanwhile. |

**Before 1.0:** once 0.1.0 is out, set `PackageValidationBaselineVersion` so that the build reports breaking changes. In 0.x, a breaking change takes a new minor version and is named in the release notes.

## How the packages depend on each other

This is what the packages state, with no extra settings (tested):

| Package | Depends on |
|---|---|
| Control | `Avalonia >= 12.2.2` |
| Bridge | `CDS.ImageDisplay.Avalonia >=` its own version, `OpenCvSharp5 >= 5.1.0.20261220`, `Avalonia >= 12.2.2` |

- The bridge lists Avalonia itself because `CentralPackageTransitivePinningEnabled` is on. It does no harm.
- The minimums come from `Directory.Packages.props`, so a Dependabot update raises them at the next release.
- **OpenCvSharp5's managed and native packages must be exactly the same version.** 5.1.0.20261220 with the native package from one week earlier fails at the first OpenCV call (tested). So when a release raises our OpenCvSharp5 minimum, apps must update their native packages too. The release notes must say so.
- An app that names only the bridge gets the control and the managed OpenCvSharp5 with it, and its XAML compiles (tested).

## Global Constraints

- One tag, such as `v0.1.0`, releases both packages at the same version. Tags are lowercase `v`, annotated, and never moved.
- The bridge depends on the managed `OpenCvSharp5` package only. Apps choose their own native runtime package.
- The control must not reference OpenCvSharp.
- `net10.0` only. No version is written in any project file.
- Every action is pinned to a full commit SHA with its version in a comment.
- No `CHANGELOG.md` and no `PackageReleaseNotes`.
- British English in comments, docs and UI text. XML docs on all public members. Warnings are errors in Release.
- `../CDS.ImageDisplay` is read-only.
- Never push, merge, tag, change a GitHub setting or publish without Jon's approval at that point.

## Review Focus

1. The app's native OpenCvSharp5 package is missing or a different version: the README must name the error and the cure. Task 2.
2. The control is used without OpenCV: it must bring in no OpenCvSharp package. Task 2.
3. The tag and the packed version differ, for example after a shallow checkout: nothing may be published. Tasks 2 and 5.
4. A second local run of the package test must not use an older package of the same version from a NuGet cache. Task 3.
5. Publishing fails after one package: re-running the job must finish the release. Task 5.

---

### Task 1: Public API changes

**Files:**
- Modify: `Display/BitmapDisplayPanel.cs`, `Display/PixelValue.cs`, `Display/DisplayPixelAlign.cs`, `Display/BitmapDisplayMode.cs` in `src/CDS.ImageDisplay.Avalonia/`; `src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/DrawingConversionExtensions.cs`
- Test: `tests/CDS.ImageDisplay.Avalonia.Tests/PublicApiTests.cs`

**Interfaces:**
- Produces:

```csharp
public Point MapImageToDisplay(PointF imagePoint, DisplayPixelAlign align = DisplayPixelAlign.TopLeft);
public Rect MapImageToDisplay(RectangleF imageRect, DisplayPixelAlign align = DisplayPixelAlign.TopLeft);
public readonly record struct PixelValue; // Format, Blue, Green, Red and Alpha are get-only; the constructor is internal
internal static System.Drawing.PointF ToDrawingPointF(this Point2f point);
internal static Point2f ToOpenCvPoint2f(this System.Drawing.PointF point);
```

- [x] **Step 1: Write the tests**, by reflection:
  - `PixelValue_HasNoPublicConstructorOrDeconstruct`: `GetConstructors()` is empty and `GetMethod("Deconstruct")` is null.
  - `UnshiftedPointConversions_AreNotPublic`: `DrawingConversionExtensions` has no public `ToDrawingPointF` or `ToOpenCvPoint2f`.
  - `MapImageToDisplay_AlignDefaultsToTopLeft`: `DefaultValue` of the `align` parameter of both overloads that have one.
  - `Control_DoesNotReferenceOpenCvSharp`: `typeof(BitmapDisplayPanel).Assembly.GetReferencedAssemblies()` has no name starting `OpenCvSharp`.
- [x] **Step 2: Run them.** `dotnet test --project tests/CDS.ImageDisplay.Avalonia.Tests --filter "FullyQualifiedName~PublicApiTests"`. Expected: the first three fail, the last passes.
- [x] **Step 3: Make the changes**, and correct the three comments listed under "Public API". The two conversions stay as internal methods, because `AddText` uses one and the existing tests use both. Remove the links to them from public XML docs.
- [x] **Step 4: Run the whole test project, then `dotnet build -c Release`.** Expected: all pass, no warnings. (Decisions 4 and 6 build without other changes: tested.)
- [x] **Step 5: Remove `DisplayPixelAlign.TopLeft` from the README's examples**, which no longer need it. Commit `feat!: settle the public API before the first release`.

---

### Task 2: Package metadata, READMEs and a package check

**Files:**
- Create: `eng/Test-Packages.ps1`, `src/CDS.ImageDisplay.Avalonia/README.md`, `src/CDS.ImageDisplay.Avalonia.OpenCvSharp5/README.md`
- Modify: `Directory.Build.props`, both library `.csproj` files, `.gitignore` (add `/artifacts/`)

**Interfaces:**
- Produces: `pwsh eng/Test-Packages.ps1 -Folder <path> [-ExpectedVersion <version>]`. It lists every fault and exits 1, or prints the version as its only output and exits 0.

- [x] **Step 1: Write the check.** It reads the packages as zip files and requires:
  - exactly one `.nupkg` and one `.snupkg` for each of the two IDs, nothing else, all at one version, which equals `-ExpectedVersion` if given;
  - licence `MIT`, project URL `https://github.com/nooogle/CDS.ImageDisplay.Avalonia`, tags, a commit in `<repository>`, and a description that is not "Package Description";
  - `README.md` at the root, with no relative links, because nuget.org cannot follow them;
  - the DLL and its XML docs in `lib/net10.0`, and the PDB in the `.snupkg`;
  - the control's dependencies are exactly `Avalonia`; the bridge's are exactly `CDS.ImageDisplay.Avalonia` at the packages' own version, `OpenCvSharp5` and `Avalonia`.
- [x] **Step 2: Run it.** `dotnet pack -c Release -o artifacts && pwsh eng/Test-Packages.ps1 -Folder artifacts`. Expected: it fails, naming the missing symbols, licence, description and README. A solution-wide pack makes only the two libraries' packages (tested).
- [x] **Step 3: Add the metadata.** In `Directory.Build.props`:

```xml
<!-- What nuget.org shows. Each library adds its own description and tags. -->
<PropertyGroup>
  <PackageProjectUrl>https://github.com/nooogle/CDS.ImageDisplay.Avalonia</PackageProjectUrl>
  <PackageLicenseExpression>MIT</PackageLicenseExpression>
  <PackageReadmeFile>README.md</PackageReadmeFile>
  <IncludeSymbols>true</IncludeSymbols>
  <SymbolPackageFormat>snupkg</SymbolPackageFormat>
</PropertyGroup>
```

  In each library's project file, `<None Include="README.md" Pack="true" PackagePath="/" />` and:

| | Control | Bridge |
|---|---|---|
| `Title` | CDS Image Display for Avalonia | CDS Image Display for Avalonia and OpenCvSharp5 |
| `Description` | Avalonia control for showing images, with zoom, pan, greyscale palettes, overlay shapes and text, and tools for selecting a region, a line or points. For imaging and machine-vision apps on macOS, Windows and Linux. | Shows OpenCvSharp5 Mat images on the CDS.ImageDisplay.Avalonia panel, draws OpenCV results as overlays, and converts positions between the two. Apps must also add an OpenCvSharp5 native runtime package. |
| `PackageTags` | avalonia;avaloniaui;image;viewer;zoom;pan;overlay;roi;imaging;machine-vision | avalonia;avaloniaui;opencv;opencvsharp;opencvsharp5;mat;image;overlay;machine-vision |

  Source Link needs nothing more. The SDK adds it, and the PDBs point at the exact commit on GitHub (tested). Do not add `Microsoft.SourceLink.GitHub`.
- [x] **Step 4: Write the two READMEs**, about 60 lines each. All links are absolute, to the repo on GitHub.
  - Both: what it is, `dotnet add package`, one XAML and one C# example that work when pasted into a new Avalonia app, a note that 0.x versions may change the API, and links to the full README, issues and licence.
  - Control: the example loads an Avalonia `Bitmap`. Point to the bridge for OpenCV.
  - Bridge: the native package table from the main README, and these points:
    - The native package must be **exactly** the same version as `OpenCvSharp5`. Add `OpenCvSharp5` to the app as well, so that both versions are written side by side and updated together.
    - `DllNotFoundException` for `OpenCvSharpExtern` means the native package is missing. `NotSupportedException` mentioning "binding ABI" means the versions differ. Both arrive inside a `TypeInitializationException` (tested).
    - Keep both `CDS.ImageDisplay.Avalonia` packages at the same version.
- [x] **Step 5: Run Step 2's command again**, after deleting `artifacts`. Expected: it prints the version. Then run it with `-ExpectedVersion 9.9.9`. Expected: exit code 1.
- [x] **Step 6: Commit** `feat: package metadata, readmes and symbols`.

---

### Task 3: An app that uses the packages

**Files:**
- Create in `tests/PackageTest/`: `PackageTest.csproj`, `Directory.Build.props`, `Directory.Packages.props`, `nuget.config`, `Program.cs`, `App.axaml(.cs)`, `MainWindow.axaml(.cs)`
- Modify: `.gitignore` (add `/tests/PackageTest/feed/` and `/tests/PackageTest/packages/`)

**Interfaces:**
- Consumes: the four files from Task 2, copied to `tests/PackageTest/feed/`.
- Produces: `dotnet run --project tests/PackageTest [-- --stay]`. It exits 0 if the image was drawn correctly and 1 if not. `--stay` leaves the window open to look at.

It is not in the solution, so the ordinary build ignores it (tested). This layout works from a local feed on this Mac (tested), and a publish for Windows and Linux includes their native OpenCV files (tested). It has not been run on those two.

- [x] **Step 1: Set up the project.**
  - `Directory.Build.props` is an empty `<Project />`, so nothing is inherited from the repo.
  - `nuget.config` clears the sources and adds `feed` and nuget.org. Source mapping sends `CDS.ImageDisplay.Avalonia*` to `feed` only, so the test can never use published packages by mistake.
  - `RestorePackagesPath` is `$(MSBuildThisFileDirectory)packages`. Otherwise NuGet would reuse an older package of the same version from its shared cache.
  - `Directory.Packages.props` keeps the repo's versions, so they cannot drift apart, but otherwise acts like an ordinary app:

```xml
<Project>
  <Import Project="../../Directory.Packages.props" />
  <PropertyGroup>
    <CentralPackageTransitivePinningEnabled>false</CentralPackageTransitivePinningEnabled>
    <CentralPackageFloatingVersionsEnabled>true</CentralPackageFloatingVersionsEnabled>
  </PropertyGroup>
  <ItemGroup>
    <GlobalPackageReference Remove="MinVer" />
    <!-- Whichever version is in the feed folder, which holds only one. -->
    <PackageVersion Include="CDS.ImageDisplay.Avalonia" Version="*-*" />
    <PackageVersion Include="CDS.ImageDisplay.Avalonia.OpenCvSharp5" Version="*-*" />
  </ItemGroup>
</Project>
```

  - It references both packages, `Avalonia.Desktop`, `Avalonia.Themes.Fluent` and the same five native packages as the demo.
- [x] **Step 2: Write the app.** A 640 × 480 window whose XAML holds a `BitmapDisplayPanel`. It shows a 64 × 48 `CV_8UC3` `Mat`, left half blue and right half red, with a filled lime `OpenCvSharp.Rect(24, 16, 16, 16)` added through the bridge. One second after `Opened` it:
  - renders the panel to a `RenderTargetBitmap` and checks one pixel in each colour. Read the bitmap's `Format` first: on this Mac it is RGBA, not BGRA (tested);
  - sets `RegionTool.Region`, crops the `Mat` with `ToOpenCvRect()` and checks the size of the result;
  - prints the version of each library and of OpenCV, then `PASS` or what was wrong.

  An exception, or no result within 30 seconds, also exits 1.
- [x] **Step 3: Prove that it can fail.** Change the expected left colour and run. Expected: exit code 1. Change it back.
- [x] **Step 4: Run it properly**, twice, deleting `feed` and `packages` and packing afresh each time:

```bash
rm -rf artifacts tests/PackageTest/feed tests/PackageTest/packages
dotnet pack -c Release -o artifacts && mkdir tests/PackageTest/feed && cp artifacts/*.nupkg tests/PackageTest/feed
dotnet run --project tests/PackageTest
```

  Expected: `PASS`, with the version just packed.
- [x] **Step 5: Follow the bridge README by hand** in a new app in a scratch folder, made with `dotnet new avalonia.app` (from the `Avalonia.Templates` package), using only what the README says plus `--source` for the local feed. Expected: the example runs. Correct the README if anything was missing.
- [x] **Step 6: Commit** `test: app that uses the packed packages`.

---

### Task 4: Pack and test the packages in CI

**Files:**
- Modify: `.github/workflows/ci.yml`

**Interfaces:**
- Produces: an artifact named `packages` holding both `.nupkg`, both `.snupkg` and `bom-<package ID>.json` for each; `ci.yml` callable from another workflow, with an optional string input `expected-version`.

- [x] **Step 1: Extend the triggers and permissions.** Add `workflow_dispatch` and `workflow_call`, and `permissions: contents: read` for the whole file. Leave the `build-and-test` job and its name alone, because branch protection requires those names.
- [x] **Step 2: Add job `pack`, named `Pack`**, on `ubuntu-latest`: check out with `fetch-depth: 0`, set up .NET, pack to `artifacts`, run `eng/Test-Packages.ps1` with the expected version if given, make the SBOMs, and upload `packages`. For the SBOMs, install CycloneDX with `--version 6.3.2`, then for each library:

```bash
Version=$version dotnet-CycloneDX src/$id/$id.csproj -o artifacts -F json -fn bom-$id.json -sv $version -ipr --set-nuget-purl
```

  `-ipr` lists the control in the bridge's SBOM; without it the control is missing. The `Version` variable is needed too, or the control is listed as 1.0.0 (all tested).
- [x] **Step 3: Add job `package-test`, named `Package test (${{ matrix.os }})`**, which needs `pack`, on the same three platforms with `fail-fast: false`: check out, set up .NET, download `packages` into `tests/PackageTest/feed` with `actions/download-artifact@9000827ccba6bdab643e8b6fd33ac0654aef8333 # v8.0.2`, and run the app. On Linux run it under `xvfb-run -a`. Set `timeout-minutes: 10`.
- [x] **Step 4: Check the file parses as YAML**, and commit `ci: pack and test the packages on every platform`.
- [x] **Step 5: With Jon's approval, push and open a draft PR.** Expected: all seven jobs of `ci.yml` pass, plus Dependency Review. A real window on GitHub's machines is the least certain part of this plan. If a platform cannot open one, use `Avalonia.Headless` with Skia for that platform only, and record it here.

---

### Task 5: The release workflow

**Files:**
- Create: `.github/workflows/release.yml`, `.github/release.yml`

**Interfaces:**
- Consumes: `ci.yml` and its `packages` artifact.

- [x] **Step 1: Write `.github/workflows/release.yml`**, triggered only by a push of a tag matching `'v*.*.*'`, which also matches `v0.1.0-rc.1`. The default permission is `contents: read`.

| Job | What it does |
|---|---|
| `version` | Outputs the tag name without its `v` |
| `ci` | Needs `version`. `uses: ./.github/workflows/ci.yml`, with that as `expected-version`. |
| `publish` | Needs `ci`. On `ubuntu-latest`, in `environment: nuget`, with `id-token: write`, `contents: write` and `attestations: write` |

  The steps of `publish`, with the actions and SHAs that `../CDS.ImageDisplay/.github/workflows/release.yml` uses:
  1. Set up .NET, and download `packages`. There is no checkout: this job runs none of our code.
  2. `actions/attest` for build provenance of both `.nupkg` files, then once per package with its own SBOM. Match the control with `CDS.ImageDisplay.Avalonia.[0-9]*.nupkg`, because the bridge's name starts the same.
  3. `softprops/action-gh-release` with all six files, `generate_release_notes: true`, and `prerelease: ${{ contains(github.ref_name, '-') }}`.
  4. `NuGet/login` with `user: ${{ secrets.NUGET_USER }}`.
  5. Push the control's `.nupkg`, then the bridge's, both with `--no-symbols`, then both `.snupkg` files, each with `--skip-duplicate`. The control goes first so that the bridge can always be restored. Re-running the job after a failure finishes what is left.
- [x] **Step 2: Write `.github/release.yml`** exactly as in `CI-CD-STANDARDS.md` under "Group the notes by label".
- [x] **Step 3: Test what can be tested without a tag.** In a scratch clone, tag `v0.1.0-rc.1` locally and run Task 4's pack commands with `CI=true`. Expected: every file is at `0.1.0-rc.1`. Never push that tag. The publish job itself first runs with the real `v0.1.0-rc.1`, which is a reason to have one.
- [x] **Step 4: Commit** `ci: release both packages from one tag`.

---

### Task 6: Docs

**Files:**
- Modify: `README.md`, `CLAUDE.md`, the spec

- [x] **Step 1: `README.md`.**
  - Add the standard badges under the title, with one NuGet badge per package, labelled by package.
  - Replace "Work in progress" with install commands for both packages, and a note that 0.x versions may change the API.
  - "Choosing a native OpenCV package": add an example command and the exact-version rule, errors and advice from Task 2. **Today it lists the packages and says "at the same version", but not how to add one, how to find the version, or what the errors look like.**
- [x] **Step 2: `CLAUDE.md`.** Add `eng/`, `tests/PackageTest/` and the commands from Task 3, how a release works, and that OpenCvSharp5's managed and native versions move together.
- [x] **Step 3: The spec.** Record Jon's answers to the decisions, dated, under "Repo contents" and "Later". Add the package test to "Testing".
- [x] **Step 4: Run the whole test project, the Release build and the package test.** Expected: all pass.
- [x] **Step 5: Commit** `docs: installing and releasing the packages`, then ask Jon to approve the push and mark the PR ready.

---

### Task 7: Release

Each step that pushes a tag needs Jon's approval at that moment. `/nooogle-release` cannot make these first two tags: it works from an earlier tag, and has no pre-release option.

- [ ] **Step 1: Check** that the PR is merged, `master` is green, and J1 to J4 are done.
- [ ] **Step 2: Tag the rehearsal** on an up-to-date `master`: `git tag -a v0.1.0-rc.1 -m "Release 0.1.0-rc.1" && git push origin v0.1.0-rc.1`.
- [ ] **Step 3: Check the result.**
  - Every job of the Release run passed, and the GitHub Release is marked as a pre-release with six files.
  - Both package pages on nuget.org show the README, licence and dependencies, and list no symbol errors. Indexing can take 15 minutes or more.
  - `gh attestation verify <nupkg from the GitHub Release> --repo nooogle/CDS.ImageDisplay.Avalonia` passes. The copy on nuget.org will not match, because NuGet adds its own signature.
  - In a new app outside this repo, with nuget.org as its only source, the bridge README's steps work with `--prerelease`.
- [ ] **Step 4: Jon or the Playground tries it.** A fault means a fix by PR and `v0.1.0-rc.2`. A bad version can be unlisted, but not deleted or replaced.
- [ ] **Step 5: Tag `v0.1.0`** on the commit of the last good rc, in the same way, and repeat Step 3. Check the release notes: GitHub may list only changes since the rc. If so, edit them on GitHub, choosing no previous tag.
- [ ] **Step 6: Update `dev-central`**, by its own PR: this repo's two rows in `repo-compliance-checklist.md`, the `global.json` wording in `project-standards.md`, and this repo's required checks in the table in `cybersecurity-open-source.md`.

## Gaps against the standards

Checked against `project-standards.md`, `CI-CD-STANDARDS.md`, `cybersecurity-open-source.md` and the checklist.

| Gap | Closed by |
|---|---|
| No `release.yml`, SBOM or attestations | Tasks 4 and 5 |
| No badges | Task 6 |
| No `.github/release.yml` to group release notes | Task 5 |
| `ci.yml` has no `workflow_dispatch` and sets no permissions | Task 4 |
| Merged branches are not deleted on GitHub, as they are in the other repos | J1 |
| The labels `dependencies`, `nuget` and `github_actions` do not exist, so Dependabot cannot apply them. Nor do `breaking-change` and `ignore-for-release`. | J1 |
| No `nuget` environment or `NUGET_USER` secret | J2 |
| No trusted publishing policy | J3 |
| `global.json` differs from the standard's 10.0.100 | Decision 11 |

**Deliberate differences from the standard `release.yml`:** it tests on three platforms, not one; packing and publishing are separate jobs, so the job that can publish runs none of our code; and CycloneDX has a fixed version.

**Already in place:** MinVer with prefix `v`, central package management, NuGet audit, SHA-pinned actions, CodeQL, Scorecard, Dependabot, dependency review, the standard `SECURITY.md`, private vulnerability reporting, and branch protection with all three CI checks required, administrators included.

## What only Jon can do

`Docs/trusted-publishing.md` in the `dev-central` root explains J2 and J3 in more detail.

**J1. Repo settings: before the PR is merged. Done 2026-12-26.** By `gh` with approval, or in the browser:
- Settings → General → Pull Requests: tick "Automatically delete head branches".
- Issues → Labels: create `dependencies`, `nuget`, `github_actions`, `breaking-change` and `ignore-for-release`.

**J2. The `nuget` environment: before the first tag.**
1. On GitHub, open the repo's Settings → Environments → New environment. Name it `nuget`.
2. Under "Environment secrets", add `NUGET_USER`. Its value is your nuget.org profile name, not your email address, as in the other repos. Add no protection rules, to match them.

**J3. The trusted publishing policy: in the 7 days before the first tag.** A new policy can start as active for 7 days only, until the first successful publish makes it permanent. If it lapses, restart it on the same page.
1. Sign in to nuget.org, click your username, choose **Trusted Publishing**, and add a policy.
2. Package owner: the account that owns `CDS.ImageDisplay.WinForms`.
3. Repository owner `nooogle`. Repository `CDS.ImageDisplay.Avalonia`. Workflow file `release.yml`, with no path. Environment `nuget`.
4. If the form offers scopes, allow **new packages** as well as new versions, since neither package exists yet. If it asks for a package pattern, use `CDS.ImageDisplay.Avalonia*`, which covers both.

   Microsoft's page does not say what the defaults are, or whether new package IDs are always covered. The rehearsal will show it.

**J4. Review and merge the PR: after Task 6.** Claude never merges.

**J5. Required checks: after the new jobs have first passed on the PR. Done 2026-12-26.** Settings → Branches → `master` → required status checks: add `Pack`, `Package test (macos-latest)`, `Package test (windows-latest)` and `Package test (ubuntu-latest)`. Adding them before the jobs exist would block every PR.

**J6. Approve each tag: Task 7.** First `v0.1.0-rc.1`, then `v0.1.0`.

**Not needed for 0.1:** the check by hand on a real Windows PC, which the spec requires before 1.0.

## Not tested

- `release.yml` has only been linted (with actionlint) and its pack and push commands tried locally. Its `publish` job first runs with the real `v0.1.0-rc.1`.
- Trusted publishing, attestations and nuget.org's own checks cannot be tried without publishing.
