<#
.SYNOPSIS
    Fails when a Slang bump is due, for .github/workflows/slang-reminder.yml: GitHub mails the owner
    about a failed scheduled run.

.DESCRIPTION
    Slang's version numbers say when a release was cut, not how much changed (AGENTS.md#branches), so
    the pin moves on a rhythm and early only for a reason. Read-only: the pin and its date from this
    repository, releases, include/slang.h and the linked issues from shader-slang/slang. Due when:

      month     the pin is -Days days old and a newer tag has been out for -Settle days
      year      a newer tag names another year
      encoding  a newer tag has no YYYYRRP encoding (Directory.Build.targets, SHARPSLANG004)
      header    the newest tag's slang.h or slang-deprecated.h lacks or changes a declaration the
                pin's has, or puts a virtual method anywhere but after an interface's last one
      fixed     a Slang issue or PR docs/upstream.json links closed between the pin and the newest
                tag: the tag may carry the fix of a defect recorded here

    It repeats every week until the pin moves or -SnoozeUntil (the repository variable
    SLANG_REMINDER_SNOOZE_UNTIL, yyyy-MM-dd, that day included) silences it; a snoozed run prints the
    reasons and passes. A failure to ask is a failure too: a reminder that cannot check must not
    look like one with nothing to say.

        pwsh tools/ci/slang-reminder.ps1
        pwsh tools/ci/slang-reminder.ps1 -Pin v2026.16.1 -PinDate 2026-08-28 -Today 2026-09-05 -Newest v2026.17

.PARAMETER Pin
    Stand-in for <SlangVersion>; with -PinDate, -Today and -Newest, for checking the rules against
    Slang's history.
#>
[CmdletBinding()]
param(
    [int]$Days = 30,
    [int]$Settle = 7,
    [string]$SnoozeUntil = "",
    [string]$Pin,
    [string]$PinDate,
    [string]$Today,
    [string]$Newest
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 3.0
$PSNativeCommandUseErrorActionPreference = $false

$root = (Resolve-Path (Join-Path $PSScriptRoot ".." "..")).Path
$repo = "shader-slang/slang"
$invariant = [cultureinfo]::InvariantCulture
# Whole UTC days throughout: the schedule starts hours late, and differently each week
function ConvertTo-Day([string]$Text) { [datetime]::Parse($Text, $invariant, 'AdjustToUniversal, AssumeUniversal').Date }
$now = if ($Today) { ConvertTo-Day $Today } else { [datetime]::UtcNow.Date }

$headers = @{ "User-Agent" = "slang-reminder"; "Accept" = "application/vnd.github+json" }
if ($env:GITHUB_TOKEN) { $headers["Authorization"] = "Bearer $env:GITHUB_TOKEN" }
# -MaximumRetryCount retries an HTTP status, not a connection that fails, and either would mail the owner
function Invoke-Retried([scriptblock]$Ask) {
    for ($try = 1; ; $try++) {
        try { return & $Ask }
        catch { if ($try -eq 5) { throw }; Write-Host "  retrying: $($_.Exception.Message)"; Start-Sleep -Seconds (10 * $try) }
    }
}
function Get-Api([string]$Path) {
    Invoke-Retried { Invoke-RestMethod "https://api.github.com/repos/$repo/$Path" -Headers $headers -TimeoutSec 60 }
}
function Get-Header([string]$Tag, [string]$Name) {
    # No token: raw.githubusercontent.com is not the API
    Invoke-Retried { (Invoke-WebRequest "https://raw.githubusercontent.com/$repo/$Tag/include/$Name" -TimeoutSec 60).Content }
}

# ---------------------------------------------------------------- the pin

if (-not $Pin) {
    $props = Get-Content (Join-Path $root "Directory.Build.props") -Raw
    if ($props -notmatch '<SlangVersion>([^<]+)</SlangVersion>') { throw "SlangVersion not found in Directory.Build.props" }
    $Pin = $Matches[1].Trim()
}
if (-not $PinDate) {
    if ((git -C $root rev-parse --is-shallow-repository) -ne 'false') { throw "a shallow clone does not have the commit that moved the pin: fetch the whole history" }
    $PinDate = git -C $root log -1 -G '^ *<SlangVersion>' --format=%cI -- Directory.Build.props
    if ($LASTEXITCODE -ne 0 -or -not $PinDate) { throw "no commit moves <SlangVersion> in Directory.Build.props" }
}
$pinned = ConvertTo-Day $PinDate

# ---------------------------------------------------------------- Slang's releases

# By version, not by date: v2026.12.0.1 was published after v2026.13.1.
$tagShape = '^v(\d{4}(?:\.\d+){1,3})$'
# Assigned first: Invoke-RestMethod hands the array on as one object, which a pipe from it would filter whole
$listed = Get-Api "releases?per_page=100"
$releases = @($listed | Where-Object { -not $_.draft -and -not $_.prerelease -and $_.tag_name -match $tagShape } | ForEach-Object {
        [pscustomobject]@{ Tag = $_.tag_name; Version = [version]($_.tag_name.Substring(1)); Published = ([datetime]$_.published_at).ToUniversalTime().Date }
    } | Sort-Object Version)
# [version] reads v2026.21 as 2026.21.-1.-1, below 2026.21.1: the order Slang means
$pinRelease = @($releases | Where-Object Tag -eq $Pin)
if (-not $pinRelease) { throw "$Pin is not among Slang's latest $($releases.Count) releases" }
$pinRelease = $pinRelease[0]
$newer = @($releases | Where-Object { $_.Version -gt $pinRelease.Version -and $_.Published -le $now })
if ($Newest) { $newer = @($newer | Where-Object { $_.Version -le [version]($Newest.TrimStart('v')) }) }

$age = ($now - $pinned).Days
Write-Host "pin:    $Pin, moved $($pinned.ToString('yyyy-MM-dd')), $age days ago"
Write-Host "newer:  $($newer.Count ? (($newer | ForEach-Object { "$($_.Tag) ($($_.Published.ToString('yyyy-MM-dd')))" }) -join ', ') : 'none')"

$due = [System.Collections.Generic.List[string]]::new()

# ---------------------------------------------------------------- slang.h

# A header as its declarations: comments, line continuations and preprocessor lines out, split at
# ; { } and the commas of a list, whitespace collapsed. Not a parse: enough to say "this
# declaration is not there any more", which is the question.
function Get-Declarations([string]$Text) {
    $t = $Text -replace '(?s)/\*.*?\*/', ' ' -replace '//[^\r\n]*', '' -replace '\\\r?\n', ' ' -replace '(?m)^\s*#.*$', ''
    $t -split '[;{},]' | ForEach-Object { ($_ -replace '\s+', ' ').Trim() } | Where-Object { $_ }
}
# interface -> its virtual methods' names, in order
function Get-Virtuals([string]$Text) {
    $t = $Text -replace '(?s)/\*.*?\*/', ' ' -replace '//[^\r\n]*', ''
    $found = [ordered]@{}
    $current = $null
    foreach ($m in [regex]::Matches($t, '(?m)^[ \t]*(?:struct|class)\s+(?:\w+\s+)*?(?<type>\w+)\s*(?:final\s*)?:\s*(?:public\s+)?[\w:]+\s*\{|\bvirtual\b(?<sig>[^;{]*?)\)\s*(?:const\s*)?=\s*0')) {
        if ($m.Groups['type'].Success) { $current = $m.Groups['type'].Value; if (-not $found.Contains($current)) { $found[$current] = [System.Collections.Generic.List[string]]::new() } }
        elseif ($current -and $m.Groups['sig'].Value -match '(\w+)\s*\([^()]*(?:\([^()]*\)[^()]*)*$') { $found[$current].Add($Matches[1]) }
    }
    $found
}
function Compare-Headers([string]$Old, [string]$New, [string]$Name) {
    $left = [System.Collections.Generic.Dictionary[string, int]]::new([StringComparer]::Ordinal)
    foreach ($d in Get-Declarations $New) { $left[$d] = ($left.ContainsKey($d) ? $left[$d] : 0) + 1 }
    foreach ($d in Get-Declarations $Old) {
        if ($left.ContainsKey($d) -and $left[$d] -gt 0) { $left[$d]-- } else { "${Name}: '$($d.Length -gt 100 ? $d.Substring(0, 100) + '...' : $d)' is gone or changed" }
    }
    $before = Get-Virtuals $Old; $after = Get-Virtuals $New
    foreach ($type in $before.Keys) {
        if ($before[$type].Count -eq 0) { continue }
        $now = $after.Contains($type) ? @($after[$type]) : @()
        $was = @($before[$type])
        if (($now | Select-Object -First $was.Count) -join ',' -cne ($was -join ',')) { "${Name}: ${type}'s virtual methods are not the old ones with any new ones last" }
    }
}

# ---------------------------------------------------------------- what is due

if ($newer.Count) {
    $last = $newer[-1]
    $settled = @($newer | Where-Object { ($now - $_.Published).Days -ge $Settle })
    if ($age -ge $Days -and $settled.Count) {
        $due.Add("month: $Pin has been the pin for $age days, and $($settled[-1].Tag) has been out for $(($now - $settled[-1].Published).Days)")
    }
    foreach ($r in $newer | Where-Object { $_.Version.Major -ne $pinRelease.Version.Major } | Select-Object -First 1) { $due.Add("year: $($r.Tag)") }
    foreach ($r in $newer | Where-Object { $_.Tag -notmatch '^v\d{4}\.\d{1,2}(\.\d)?$' }) { $due.Add("encoding: $($r.Tag) has no YYYYRRP encoding") }

    foreach ($h in 'slang.h', 'slang-deprecated.h') {
        $breaks = @(Compare-Headers (Get-Header $Pin $h) (Get-Header $last.Tag $h) $h)
        foreach ($b in $breaks | Select-Object -First 10) { $due.Add("header ($($last.Tag)): $b") }
        if ($breaks.Count -gt 10) { $due.Add("header ($($last.Tag)): $($breaks.Count - 10) more in $h") }
    }

    $registry = Get-Content (Join-Path $root "docs" "upstream.json") -Raw | ConvertFrom-Json -AsHashtable
    $links = @{}
    foreach ($d in $registry.defects) { foreach ($u in @($d.ContainsKey('upstream') ? $d.upstream : @())) { $links[$u] = @($links[$u]) + $d.id | Where-Object { $_ } } }
    foreach ($u in $links.Keys | Sort-Object) {
        $issue = Get-Api "issues/$($u.TrimStart('#'))"
        if (-not $issue.closed_at) { continue }
        $closed = ([datetime]$issue.closed_at).ToUniversalTime().Date
        if ($closed -ge $pinRelease.Published -and $closed -le $last.Published) { $due.Add("fixed: Slang $u ($($links[$u] -join ', ')) closed $($closed.ToString('yyyy-MM-dd')): $($issue.title)") }
    }
}

# ---------------------------------------------------------------- the answer

$snoozed = $SnoozeUntil -and $now -le (ConvertTo-Day $SnoozeUntil)
$summary = @("## Slang bump", "", "Pin $Pin, $age days; newest $($newer.Count ? $newer[-1].Tag : $Pin).", "")
$summary += $due.Count ? @($due | ForEach-Object { "- $_" }) : "Nothing due."
if ($snoozed -and $due.Count) { $summary += "", "Snoozed until $SnoozeUntil (SLANG_REMINDER_SNOOZE_UNTIL)." }
if ($env:GITHUB_STEP_SUMMARY) { $summary -join "`n" | Add-Content $env:GITHUB_STEP_SUMMARY }
Write-Host ""
$due | ForEach-Object { Write-Host "  $_" }
if (-not $due.Count) { Write-Host "nothing due" }
elseif ($snoozed) { Write-Host "snoozed until $SnoozeUntil" }
else {
    if ($env:GITHUB_ACTIONS) { $due | Select-Object -First 10 | ForEach-Object { Write-Host "::error title=Slang bump due::$_" } }
    Write-Host "A Slang bump is due (AGENTS.md#branches). Bump, or set SLANG_REMINDER_SNOOZE_UNTIL."
    exit 1
}
