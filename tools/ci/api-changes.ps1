<#
.SYNOPSIS
    The release body's "API changes": this pack's packages against a baseline's, through tools/apidiff.

.DESCRIPTION
    The baseline is one of:

      -Baseline <dir>        a folder of .nupkg files (a previous release's assets, a local pack)
      -BaselineRef <ref>     a git ref: its tree is exported (git archive, no checkout touched) and
                             its solution packed into a temporary folder; no native payload is needed
                             for the API
      (neither)              nuget.org: the SharpSlang version just before -Version, with the
                             versions its nuspec depends on for the independently versioned packages
                             and the same version for the rest (tools/ci/packages.psd1)

    tools/apidiff compares every package's public types and members (signatures and values) and
    writes Markdown for release-body.ps1. -Package Old=New and -Rename Old=New carry a rename or a
    split across the comparison (PrismSlang.Runtime=SharpSlang.Pipeline, PrismSlang=SharpSlang).

        pwsh tools/ci/api-changes.ps1 -New nupkg -Out api-changes.md -BaselineRef v2026210.0.0-beta.1
        pwsh tools/ci/api-changes.ps1 -New nupkg -Out api-changes.md -Version 2026210.0.0-beta.2
#>
param(
    [Parameter(Mandatory)] [string]$New,
    [Parameter(Mandatory)] [string]$Out,
    [string]$Baseline,
    [string]$BaselineRef,
    [string]$Version,
    [string[]]$Package = @(),
    [string[]]$Rename = @(),
    [string]$Feed = "https://api.nuget.org/v3-flatcontainer",
    [string]$Spec
)

$ErrorActionPreference = "Stop"
Import-Module (Join-Path $PSScriptRoot "Packages.psm1") -Force
$root = Get-RepoRoot
$data = Import-PackageSpec $Spec
$temp = Join-Path ([System.IO.Path]::GetTempPath()) "apidiff-baseline-$PID"

if ($BaselineRef) {
    $sha = (git -C $root rev-parse --verify "$BaselineRef^{commit}").Trim()
    $tree = Join-Path $temp "tree"
    New-Item -ItemType Directory -Force $tree | Out-Null
    $tar = Join-Path $temp "tree.tar"
    git -C $root archive --format=tar -o $tar $sha
    if ($LASTEXITCODE -ne 0) { throw "git archive $BaselineRef failed" }
    tar -xf $tar -C $tree
    if ($LASTEXITCODE -ne 0) { throw "extracting $BaselineRef failed" }
    $solution = @(Get-ChildItem $tree -Filter *.slnx) + @(Get-ChildItem $tree -Filter *.sln) | Select-Object -First 1
    if (-not $solution) { throw "$BaselineRef has no solution at its root" }
    $Baseline = Join-Path $temp "nupkg"
    Write-Host "baseline: $BaselineRef ($($sha.Substring(0, 12))), packing $($solution.Name)"
    dotnet pack $solution.FullName -c Release -o $Baseline --nologo -v q "-p:SourceRevisionId=$sha" | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "packing $BaselineRef failed" }
    $label = $sha.StartsWith($BaselineRef, [StringComparison]::OrdinalIgnoreCase) ? $sha.Substring(0, 7) : "$BaselineRef ($($sha.Substring(0, 7)))"
}
elseif ($Baseline) {
    $label = Split-Path (Resolve-Path $Baseline) -Leaf
}
else {
    if (-not $Version) { throw "give -Baseline, -BaselineRef, or -Version (the release being made, to find the one before it on $Feed)" }
    $main = @($data.Packages | Where-Object { $_.Version -eq 'Version' -and $_.Assemblies })[0].Id
    $lower = $main.ToLowerInvariant()
    # A package never published has no version list: the feed answers 404.
    [string[]]$published = @()
    try { $published = @((Invoke-RestMethod "$Feed/$lower/index.json").versions) }
    catch { if ($_.Exception.Response.StatusCode.value__ -ne 404) { throw } }
    [string[]]$earlier = @($published | Where-Object { $_ -and $_ -ne $Version.ToLowerInvariant() })
    if ($earlier.Count -eq 0) {
        # The first release: nothing to compare with, which the release body says rather than fails on.
        $text = "## API changes`n`nFirst release: no earlier $main on $(([Uri]$Feed).Host) to compare with.`n"
        if ($Out) { Set-Content -Path $Out -Value $text -NoNewline -Encoding utf8NoBOM }
        Write-Host $text.TrimEnd()
        if (Test-Path $temp) { Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue }
        return
    }
    $previous = $earlier[-1]
    $Baseline = Join-Path $temp "nupkg"
    New-Item -ItemType Directory -Force $Baseline | Out-Null
    function Get-Package([string]$id, [string]$v) {
        $l = $id.ToLowerInvariant(); $lv = $v.ToLowerInvariant()
        $file = Join-Path $Baseline "$id.$v.nupkg"
        try { Invoke-WebRequest "$Feed/$l/$lv/$l.$lv.nupkg" -OutFile $file; $file } catch { Write-Warning "$id $v is not on $Feed"; $null }
    }
    $mainFile = Get-Package $main $previous
    $deps = @(Get-NuspecDependencies (Read-Nupkg $mainFile).Nuspec)
    foreach ($p in $data.Packages | Where-Object { $_.Id -ne $main -and $_.Assemblies }) {
        $dep = @($deps | Where-Object Id -eq $p.Id)[0]
        $v = if ($p.Version -ne 'Version' -and $dep) { $dep.Version.Trim('[', ']').Split(',')[0].Trim() } else { $previous }
        Get-Package $p.Id $v | Out-Null
    }
    $label = "v$previous"
}

# The packages each side's signatures name from outside the side (SharpNRI.Descs for the NRI
# projection), at the version its nuspec names. The build restored only the current pin, so a
# baseline from before a pin moved names one the global packages folder does not hold: it is
# fetched from $Feed into a folder laid out like the global packages folder.
$cache = $env:NUGET_PACKAGES ? $env:NUGET_PACKAGES : (Join-Path ([Environment]::GetFolderPath('UserProfile')) ".nuget" "packages")
$dependencies = Join-Path $temp "packages"
foreach ($side in @($Baseline, $New)) {
    $packed = Get-PackedPackages $side
    # Only a package with assemblies has signatures to resolve (SharpSlang.Dxc's dxc package is not one)
    foreach ($p in $packed.Values | ForEach-Object { $_ } | Where-Object { $_.Entries -match '^lib/.*\.dll$' }) {
        foreach ($d in Get-NuspecDependencies $p.Nuspec) {
            if ($packed.ContainsKey($d.Id)) { continue }
            $l = $d.Id.ToLowerInvariant(); $lv = $d.Version.Trim('[', ']', '(', ')').Split(',')[0].Trim().ToLowerInvariant()
            if ((Test-Path (Join-Path $cache $l $lv "lib")) -or (Test-Path (Join-Path $dependencies $l $lv "lib"))) { continue }
            $into = Join-Path $dependencies $l $lv
            New-Item -ItemType Directory -Force $into | Out-Null
            $file = Join-Path $into "$l.$lv.nupkg"
            Write-Host "dependency: $($d.Id) $lv from $Feed"
            Invoke-WebRequest "$Feed/$l/$lv/$l.$lv.nupkg" -OutFile $file
            Expand-Archive $file -DestinationPath $into -Force
        }
    }
}

# "A=B,C=D" from pwsh -File, or an array
$Package = @($Package | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$Rename = @($Rename | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$diffArgs = @($Baseline, $New, $Out, $label)
foreach ($p in $Package) { $diffArgs += "--package", $p }
foreach ($r in $Rename) { $diffArgs += "--rename", $r }
if (Test-Path $dependencies) { $diffArgs += "--packages", $dependencies }
dotnet run --project (Join-Path $root "tools" "apidiff") -c Release -- @diffArgs
$code = $LASTEXITCODE
if (Test-Path $temp) { Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue }
if ($code -ne 0) { throw "tools/apidiff failed ($code)" }
