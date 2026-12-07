<#
.SYNOPSIS
    Packs this checkout's packages into a local NuGet folder feed, for a downstream project on this
    machine.

.DESCRIPTION
    For `next` (AGENTS.md#branches): every package of the release version, because each depends on the
    others exactly: SharpSlang, SharpSlang.Dxc, SharpSlang.Pipeline.Bake, .CodeGen and .NRI. SharpSlang
    carries this machine's native library only. The reader (SharpSlang.Pipeline) and SharpSlang.Descs
    come from nuget.org where their pinned versions are published, and the script refuses a tree whose
    sources of either are not the published ones (tools/ci/descs-version.ps1). A pin nuget.org does not
    have, as after a Slang bump, is packed here too, at the same version as the rest. It builds, runs
    the tests against the pinned SharpNRI and the staged payload, and packs. Never pushed anywhere.

    The payload has to be this tree's: built from slang/ with exactly patches/
    (tools/build-native.ps1), which is checked before anything is packed.

    Every pack gets a new version, <major>.0.0-next.N, one above the highest in the feed and in the
    NuGet cache: NuGet keeps a version once restored, so a reused number would give the consumer the
    old build. The packages name the commit they were built from; an uncommitted tree is refused.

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
Import-Module (Join-Path $root 'tools/ci/Packages.psm1') -Force
function Invoke-Step([string]$What, [scriptblock]$Step) {
    Write-Host "==> $What"
    & $Step
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE)" }
}

# Patches applied to slang/ are expected; a staged pointer or any other tracked change is not
$dirty = @(git -C $root status --porcelain --untracked-files=no --ignore-submodules=dirty)
if ($dirty) { throw "uncommitted changes:`n$($dirty -join "`n")" }

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
function Get-Prop([string]$Name) { $props.SelectSingleNode("//$Name").InnerText.Trim() }
function Test-Published([string]$Id, [string]$Version) {
    try { $index = Invoke-RestMethod "https://api.nuget.org/v3-flatcontainer/$($Id.ToLowerInvariant())/index.json" }
    catch { if ($_.Exception.Response.StatusCode -eq 404) { return $false }; throw }
    return @($index.versions) -contains $Version.ToLowerInvariant()
}

# The packages of the release version, as tools/ci/packages.psd1 lists them, and what each must depend
# on; Descs and the reader too where nuget.org does not have their pins
$local = @{ Version = $true }
$local.DescsVersion = -not (Test-Published 'SharpSlang.Descs' (Get-Prop 'SharpSlangDescsVersion'))
$local.PipelineVersion = -not (Test-Published 'SharpSlang.Pipeline' (Get-Prop 'SharpSlangPipelineVersion'))
$packages = @((Import-PackageSpec).Packages | Where-Object { $local[$_.Version] })
$prefix = "$((Get-Prop 'SharpSlangVersion').Split('.')[0]).0.0-next."
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages' }
New-Item -ItemType Directory -Force $Feed | Out-Null
$used = foreach ($p in $packages) {
    Get-ChildItem $Feed -Filter "$($p.Id).$prefix*.nupkg" | ForEach-Object { $_.BaseName.Substring("$($p.Id).$prefix".Length) }
    Get-ChildItem (Join-Path $cache $p.Id.ToLowerInvariant()) -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name.StartsWith($prefix) } | ForEach-Object { $_.Name.Substring($prefix.Length) }
}
$n = 1 + [int](@($used | Where-Object { $_ -match '^\d+$' } | ForEach-Object { [int]$_ }) + 0 | Measure-Object -Maximum).Maximum
$version = "$prefix$n"
$rid = (dotnet msbuild (Join-Path $root 'dotnet/SharpSlang.csproj') -getProperty:SharpSlangRid -nologo).Trim()
Write-Host "==> $version of $(git -C $root rev-parse --short HEAD), $rid, SharpNRI.Descs $(Get-Prop 'SharpNriDescsPackageVersion')"

$payloadFile = Join-Path $root "runtimes/$rid/payload.json"
$payload = if (Test-Path $payloadFile) { Get-Content $payloadFile -Raw | ConvertFrom-Json } else { $null }
$staged = @($payload.patches | ForEach-Object { "$($_.file) $($_.sha256)" }) | Sort-Object
$wanted = @(Get-ChildItem (Join-Path $root 'patches') -Filter *.patch | ForEach-Object { "$($_.Name) $((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())" }) | Sort-Object
if (-not $payload -or $payload.source -ne 'build' -or $payload.slang -ne (Get-Prop 'SlangVersion') -or (Compare-Object @($staged | ForEach-Object { $_.ToLowerInvariant() }) @($wanted | ForEach-Object { $_.ToLowerInvariant() }))) {
    throw "runtimes/$rid is not Slang $(Get-Prop 'SlangVersion') built with patches/ as they are: pwsh tools/build-native.ps1 -Rid $rid"
}

Invoke-Step 'a published Descs or reader pin names this source' { pwsh (Join-Path $root 'tools/ci/descs-version.ps1') }
if (-not $NoTest) {
    Invoke-Step 'build' { dotnet build (Join-Path $root 'SharpSlang.slnx') -c Release -warnaserror --no-incremental --nologo -v quiet }
    $exe = Join-Path $root "tests/SharpSlang.Tests/bin/Release/net11.0/SharpSlang.Tests$(if ($IsWindows) { '.exe' })"
    $filter = @($Class | ForEach-Object { if ($_) { '-class'; "SharpSlang.Tests.$_" } })
    Invoke-Step 'tests' { & $exe @filter }
}

$work = Join-Path ([IO.Path]::GetTempPath()) "sharpslang-pack-$([guid]::NewGuid().ToString('N'))"
try {
    # Only this machine's payload: SharpSlang packs every one under runtimes/, and the others staged
    # here may be of any age.
    $runtimes = Join-Path $work 'runtimes'
    New-Item -ItemType Directory -Force $runtimes | Out-Null
    Copy-Item (Join-Path $root "runtimes/$rid") $runtimes -Recurse
    $out = Join-Path $work 'out'
    $pins = @{
        Version = $version
        DescsVersion = if ($local.DescsVersion) { $version } else { Get-Prop 'SharpSlangDescsVersion' }
        PipelineVersion = if ($local.PipelineVersion) { $version } else { Get-Prop 'SharpSlangPipelineVersion' }
        Dxc = Get-Prop 'DxcPackageVersion'; SharpNriDescs = Get-Prop 'SharpNriDescsPackageVersion'
    }
    foreach ($p in $packages) {
        Invoke-Step "pack $($p.Id)" {
            dotnet pack (Join-Path $root $p.Project) -c Release "-p:SharpSlangVersion=$version" "-p:SharpSlangDescsVersion=$($pins.DescsVersion)" "-p:SharpSlangPipelineVersion=$($pins.PipelineVersion)" "-p:_SharpSlangRuntimes=$runtimes$([IO.Path]::DirectorySeparatorChar)" -o $out --nologo -v quiet
        }
    }

    foreach ($p in $packages) {
        $packed = Read-Nupkg (Join-Path $out "$($p.Id).$version.nupkg")
        $have = @(Get-NuspecDependencies $packed.Nuspec | ForEach-Object { "$($_.Id) $($_.Version)" } | Sort-Object)
        $want = @($p.Dependencies.GetEnumerator() | ForEach-Object { "$($_.Key) $([regex]::Replace($_.Value, '\{(\w+)\}', { param($m) $pins[$m.Groups[1].Value] }))" } | Sort-Object)
        if (Compare-Object $have $want) { throw "$($p.Id) $version depends on $($have -join ', '); expected $($want -join ', ')" }
        $rids = @($packed.Entries | Where-Object { $_ -match '^runtimes/([^/]+)/' } | ForEach-Object { $_.Split('/')[1] } | Sort-Object -Unique)
        if ($p.Id -eq 'SharpSlang' -and ($rids -join ',') -ne $rid) { throw "SharpSlang $version carries $($rids -join ', '); expected $rid" }
    }

    Copy-Item (Join-Path $out '*.nupkg') $Feed
} finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
Write-Host "==> $version in ${Feed}:"
$packages | ForEach-Object { Write-Host "    $($_.Id)" }
