# Packing and releasing

## Testing the packages

Pack, check the packages, and use them in an app. It must print `PASS`; add `-- --stay` to keep its window open:

```bash
rm -rf artifacts tests/PackageTest/feed tests/PackageTest/packages
dotnet pack -c Release -o artifacts && pwsh eng/Test-Packages.ps1 -Folder artifacts
mkdir tests/PackageTest/feed && cp artifacts/*.nupkg tests/PackageTest/feed
dotnet run --project tests/PackageTest
```

`tests/PackageTest/` uses the packed packages as any app would. It is not in the solution, and inherits nothing from the
repo except package versions. Always delete `feed` and `packages` first, or it may test an old build.

## Releasing

- An annotated tag, such as `v0.1.0` or `v0.1.0-rc.1`, on `master` releases both packages at that version. Only Jon
  decides to push one. `release.yml` runs all of `ci.yml`, then publishes the very files that were tested. Never publish
  from a computer.
- If publishing fails part way, re-run the failed job. It skips what is already on NuGet. A version can never be reused.

## OpenCvSharp5 versions

The managed and native OpenCvSharp5 packages must be exactly the same version, so update them together in
`Directory.Packages.props`. When a release raises that version, its notes must tell apps to update their native packages.

## Breaking API changes

Packing fails on a breaking API change since `PackageValidationBaselineVersion` in `Directory.Build.props`. After each
release is on NuGet, raise it to that release. If Jon approves a break, record it with
`dotnet pack -c Release -p:ApiCompatGenerateSuppressionFile=true` and commit the `CompatibilitySuppressions.xml` files.
Delete them when raising the version.
