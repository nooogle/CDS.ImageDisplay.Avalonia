<#
.SYNOPSIS
    Checks the NuGet packages that `dotnet pack` made, before anything uses or publishes them.

.DESCRIPTION
    Lists every fault and exits with 1, or writes the packages' version as its only output and exits with 0.
    Files of other types in the folder are ignored.

.PARAMETER Folder
    The folder that holds the packages.

.PARAMETER ExpectedVersion
    The version that the packages must have. Leave out, or pass an empty string, to accept any.

.EXAMPLE
    dotnet pack -c Release -o artifacts && pwsh eng/Test-Packages.ps1 -Folder artifacts
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Folder,
    [string] $ExpectedVersion
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$control = 'CDS.ImageDisplay.Avalonia'
$bridge = 'CDS.ImageDisplay.Avalonia.OpenCvSharp5'
$projectUrl = 'https://github.com/nooogle/CDS.ImageDisplay.Avalonia'
$dependencies = @{
    $control = @('Avalonia')
    $bridge  = @('Avalonia', $control, 'OpenCvSharp5')
}

$faults = [System.Collections.Generic.List[string]]::new()
$versions = [System.Collections.Generic.List[string]]::new()


function Read-Entry([System.IO.Compression.ZipArchive] $Zip, [string] $Name) {
    $entry = $Zip.GetEntry($Name)
    if (-not $entry) { return $null }

    $reader = [System.IO.StreamReader]::new($entry.Open())
    try { return $reader.ReadToEnd() } finally { $reader.Dispose() }
}


# The text of one element of the package's metadata, or an empty string.
function Get-Metadata([xml] $Nuspec, [string] $Name) {
    $node = $Nuspec.SelectSingleNode("/*/*[local-name()='metadata']/*[local-name()='$Name']")
    if ($node) { return $node.InnerText.Trim() }
    return ''
}


# nuget.org cannot follow a link to another file in the repo, or to a heading.
function Get-RelativeLinks([string] $Markdown) {
    $text = $Markdown -replace '(?ms)^\s*```.*?^\s*```', '' -replace '`[^`\r\n]*`', ''
    $patterns = '\]\(\s*<?([^)\s>]+)', '(?m)^\s*\[[^\]]+\]:\s*<?([^\s>]+)', '(?:href|src)\s*=\s*["'']([^"'']+)'

    foreach ($pattern in $patterns) {
        foreach ($match in [regex]::Matches($text, $pattern)) {
            $target = $match.Groups[1].Value
            if ($target -notmatch '^(https?://|mailto:)') { $target }
        }
    }
}


function Test-Nuspec([string] $Id, [xml] $Nuspec, [string] $Label) {
    $version = Get-Metadata $Nuspec 'version'
    $versions.Add($version)

    if ((Get-Metadata $Nuspec 'id') -cne $Id) { $faults.Add("${Label}: the ID is not $Id.") }
    if ($ExpectedVersion -and $version -cne $ExpectedVersion) {
        $faults.Add("${Label}: the version is $version, not $ExpectedVersion.")
    }
}


function Test-Package([string] $Id, [string] $Path) {
    $label = Split-Path $Path -Leaf
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Path)

    try {
        [xml] $nuspec = Read-Entry $zip "$Id.nuspec"
        if (-not $nuspec) { $faults.Add("${label}: no $Id.nuspec."); return }

        Test-Nuspec $Id $nuspec $label

        $license = $nuspec.SelectSingleNode("//*[local-name()='license' and @type='expression']")
        if (-not $license -or $license.InnerText -cne 'MIT') { $faults.Add("${label}: the licence is not MIT.") }

        if ((Get-Metadata $nuspec 'projectUrl') -cne $projectUrl) {
            $faults.Add("${label}: the project URL is not $projectUrl.")
        }

        if (-not (Get-Metadata $nuspec 'tags')) { $faults.Add("${label}: no tags.") }

        $description = Get-Metadata $nuspec 'description'
        if (-not $description -or $description -eq 'Package Description') { $faults.Add("${label}: no description.") }

        $repository = $nuspec.SelectSingleNode("//*[local-name()='repository']")
        if (-not $repository -or $repository.GetAttribute('commit') -notmatch '^[0-9a-f]{40}$') {
            $faults.Add("${label}: the repository has no commit.")
        }

        $readme = Read-Entry $zip 'README.md'
        if (-not $readme -or (Get-Metadata $nuspec 'readme') -cne 'README.md') {
            $faults.Add("${label}: no README.md.")
        }
        else {
            foreach ($link in @(Get-RelativeLinks $readme)) { $faults.Add("${label}: README.md has a relative link, $link.") }
        }

        foreach ($file in "lib/net10.0/$Id.dll", "lib/net10.0/$Id.xml") {
            if (-not $zip.GetEntry($file)) { $faults.Add("${label}: no $file.") }
        }

        $found = @($nuspec.SelectNodes("//*[local-name()='dependency']"))
        $names = @($found | ForEach-Object { $_.GetAttribute('id') } | Sort-Object)
        $wanted = @($dependencies[$Id] | Sort-Object)
        if (($names -join ', ') -cne ($wanted -join ', ')) {
            $faults.Add("${label}: depends on '$($names -join ', ')', not '$($wanted -join ', ')'.")
        }

        $version = Get-Metadata $nuspec 'version'
        foreach ($dependency in $found) {
            if ($dependency.GetAttribute('id') -ceq $control -and $dependency.GetAttribute('version') -cne $version) {
                $faults.Add("${label}: depends on $control $($dependency.GetAttribute('version')), not $version.")
            }
        }
    }
    finally {
        $zip.Dispose()
    }
}


function Test-SymbolPackage([string] $Id, [string] $Path) {
    $label = Split-Path $Path -Leaf
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Path)

    try {
        [xml] $nuspec = Read-Entry $zip "$Id.nuspec"
        if (-not $nuspec) { $faults.Add("${label}: no $Id.nuspec."); return }

        Test-Nuspec $Id $nuspec $label
        if (-not $zip.GetEntry("lib/net10.0/$Id.pdb")) { $faults.Add("${label}: no lib/net10.0/$Id.pdb.") }
    }
    finally {
        $zip.Dispose()
    }
}


Add-Type -AssemblyName System.IO.Compression.ZipFile

if (-not (Test-Path $Folder -PathType Container)) {
    Write-Host "There is no folder $Folder."
    exit 1
}

$files = @(Get-ChildItem $Folder -File | Where-Object Extension -in '.nupkg', '.snupkg')
$known = [System.Collections.Generic.List[string]]::new()

foreach ($id in $control, $bridge) {
    foreach ($extension in '.nupkg', '.snupkg') {
        # The version starts with a digit, which keeps the bridge's files out of the control's.
        $pattern = "^$([regex]::Escape($id))\.\d.*$([regex]::Escape($extension))$"
        $matching = @($files | Where-Object { $_.Name -cmatch $pattern })
        foreach ($file in $matching) { $known.Add($file.Name) }

        if ($matching.Count -ne 1) {
            $faults.Add("There are $($matching.Count) $extension files for $id, not 1.")
        }

        foreach ($file in $matching) {
            if ($extension -eq '.nupkg') { Test-Package $id $file.FullName } else { Test-SymbolPackage $id $file.FullName }
        }
    }
}

foreach ($file in $files) {
    if ($file.Name -cnotin $known) { $faults.Add("$($file.Name) should not be here.") }
}

$distinct = @($versions | Sort-Object -Unique)
if ($distinct.Count -gt 1) { $faults.Add("The packages have different versions: $($distinct -join ', ').") }

if ($faults.Count -gt 0) {
    $faults | ForEach-Object { Write-Host $_ }
    exit 1
}

Write-Output $distinct[0]
