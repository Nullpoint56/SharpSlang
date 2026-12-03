<#
.SYNOPSIS
    Packs SharpSlang.Pipeline.NRI of this checkout into a local NuGet folder feed, for a downstream
    project on this machine.

.DESCRIPTION
    For `next` (AGENTS.md#branches): the one package that differs from the published ones, because it
    alone depends on SharpNRI. Everything else the consumer takes from nuget.org, so the script refuses
    a tree whose reader or Descs sources are not the published ones (tools/ci/descs-version.ps1). It
    builds, runs the tests against the pinned SharpNRI and packs. Never pushed anywhere.

    Every pack gets a new version, <major>.0.0-next.N, one above the highest in the feed and in the
    NuGet cache: NuGet keeps a version once restored, so a reused number would give the consumer the
    old build. The package names the commit it was built from; an uncommitted tree is refused.

        pwsh tools/pack-local.ps1                # tests: the whole suite
        pwsh tools/pack-local.ps1 -Class Nri*    # tests: matching classes only
        pwsh tools/pack-local.ps1 -NoTest

    The feed is the folder Directory.Build.props restores SharpNRI from: $env:SHARPNRI_LOCAL_FEED, or
    nuget-local in the user's profile.
#>
[CmdletBinding()]
param(
    [string]$Feed = $(if ($env:SHARPNRI_LOCAL_FEED) { $env:SHARPNRI_LOCAL_FEED } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) 'nuget-local' }),
    [string[]]$Class,
    [switch]$NoTest
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
function Invoke-Step([string]$What, [scriptblock]$Step) {
    Write-Host "==> $What"
    & $Step
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE)" }
}

# Patches applied to slang/ are expected; a staged pointer or any other tracked change is not
$dirty = @(git -C $root status --porcelain --untracked-files=no --ignore-submodules=dirty)
if ($dirty) { throw "uncommitted changes:`n$($dirty -join "`n")" }

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$release = $props.SelectSingleNode('//SharpSlangVersion').InnerText.Trim()
$nri = $props.SelectSingleNode('//SharpNriDescsPackageVersion').InnerText.Trim()
$reader = $props.SelectSingleNode('//SharpSlangPipelineVersion').InnerText.Trim()
$id = 'SharpSlang.Pipeline.NRI'
$prefix = "$($release.Split('.')[0]).0.0-next."
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages' }
New-Item -ItemType Directory -Force $Feed | Out-Null
$used = @(Get-ChildItem $Feed -Filter "$id.$prefix*.nupkg" | ForEach-Object { $_.BaseName.Substring("$id.$prefix".Length) }) +
        @(Get-ChildItem (Join-Path $cache $id.ToLowerInvariant()) -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name.StartsWith($prefix) } | ForEach-Object { $_.Name.Substring($prefix.Length) })
$n = 1 + [int](@($used | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ }) + 0 | Measure-Object -Maximum).Maximum
$version = "$prefix$n"
Write-Host "==> $id $version of $(git -C $root rev-parse --short HEAD), SharpNRI.Descs $nri, SharpSlang.Pipeline $reader"

Invoke-Step 'the reader and Descs are the published ones' { pwsh (Join-Path $root 'tools/ci/descs-version.ps1') }
if (-not $NoTest) {
    Invoke-Step 'build' { dotnet build (Join-Path $root 'SharpSlang.slnx') -c Release -warnaserror --nologo -v quiet }
    $exe = Join-Path $root "tests/SharpSlang.Tests/bin/Release/net11.0/SharpSlang.Tests$(if ($IsWindows) { '.exe' })"
    $filter = @($Class | ForEach-Object { if ($_) { '-class'; "SharpSlang.Tests.$_" } })
    Invoke-Step 'tests' { & $exe @filter }
}

$out = Join-Path ([IO.Path]::GetTempPath()) "sharpslang-pack-$([guid]::NewGuid().ToString('N'))"
try {
    Invoke-Step "pack $id" { dotnet pack (Join-Path $root 'pipeline-nri') -c Release "-p:SharpSlangVersion=$version" -o $out --nologo -v quiet }
    Import-Module (Join-Path $root 'tools/ci/Packages.psm1') -Force
    $package = Read-Nupkg (Join-Path $out "$id.$version.nupkg")
    $dependencies = @(Get-NuspecDependencies $package.Nuspec | ForEach-Object { "$($_.Id) $($_.Version)" } | Sort-Object)
    $expected = @("SharpNRI.Descs [$nri]", "SharpSlang.Pipeline [$reader]")
    if (Compare-Object $dependencies $expected) { throw "$id $version depends on $($dependencies -join ', '); expected $($expected -join ', ')" }
    Copy-Item $package.Path $Feed
} finally { Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue }
Write-Host "==> $version in ${Feed}: $($dependencies -join ', ')"
