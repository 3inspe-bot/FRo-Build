<#
  FRo Update, by F4RIS: updates an FRo app to the newest FRo build
  (https://github.com/3inspe-bot/FRo-Build/releases), the original app's code with the
  FRo changes, so that the app stays FRo. The apps' own update buttons run it: their original
  updaters would install the original app (Argus, rustyfiles...) over the FRo one.

    powershell -ExecutionPolicy Bypass -File C:\FRo\FRo-Update.ps1 -App TManager
    ... -App Files -Force      install the newest FRo build even when it is the one installed

  A new FRo build is published from GitHub: Actions > Build FRo apps (latest), then
  Actions > Publish FRo test build. Until then there is nothing newer to update to.
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('TManager', 'Files', 'Photos', 'Notes', 'Player', 'Mods')]
    [string]$App,
    [switch]$Force
)

# FRo Update is a program now (C:\FRo\bin\FRo-Update.exe, from lib\FRo-Update.cs): it is opened when it is
# there. This script stays for the apps of the first FRo Update builds, which run it, and as the fallback
$exe = Join-Path $env:SystemDrive 'FRo\bin\FRo-Update.exe'
if (-not $Force -and (Test-Path $exe)) {
    Start-Process $exe -ArgumentList '--app', $App
    exit 0
}

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$Repo  = '3inspe-bot/FRo-Build'
$Names = @{ TManager = 'FRo TManager'; Files = 'FRo Files'; Photos = 'FRo Photos'; Notes = 'FRo Notes'; Player = 'FRo Player'; Mods = 'FRo Mods' }
$Name  = $Names[$App]
$Host.UI.RawUI.WindowTitle = "FRo Update: $Name"

function Say([string]$m, [string]$c = 'Gray') { Write-Host $m -ForegroundColor $c }
function Done([int]$code, [int]$wait = 6) { Say ''; Say "This window closes in $wait seconds." 'DarkGray'; Start-Sleep -Seconds $wait; exit $code }

# FRo Strong keeps every app on the version it installed (HKLM\SOFTWARE\FRo, Updates = 0)
if ((Get-ItemProperty 'HKLM:\SOFTWARE\FRo' -Name Updates -ErrorAction SilentlyContinue).Updates -eq 0) {
    Say 'Updates are off in FRo Strong: every FRo app stays on the version you installed.' 'Yellow'
    Say 'To move to a newer FRo build, install a newer FRo playbook.'
    Done 0 8
}

# As administrator (the installers write to Program Files and HKLM)
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-App', $App)
    if ($Force) { $a += '-Force' }
    Start-Process powershell.exe -Verb RunAs -ArgumentList $a
    exit 0
}

# The number of an FRo build: test-12 and build-12 are both run 12 of the build
function Get-BuildNumber([string]$Tag) {
    if ($Tag -match '^(test|build|auto)-(\d+)$') { return [int]$Matches[2] }
    return -1
}

Say "FRo Update, by F4RIS: $Name" 'White'
Say ''
# The newest FRo build with this app: the highest-numbered build-N, test-N or auto-N (GitHub's run
# numbers), from test-10 on, the first with FRo Update (an older FRo Install cannot record a build)
try {
    $all = Invoke-RestMethod -Uri "https://api.github.com/repos/$Repo/releases?per_page=100" -Headers @{ 'User-Agent' = 'FRo-Update'; 'Accept' = 'application/vnd.github+json' } -TimeoutSec 30
} catch {
    Say "Could not reach GitHub: $($_.Exception.Message)" 'Red'
    Done 1 10
}
$rel = @($all | Where-Object {
        -not $_.draft -and (Get-BuildNumber ([string]$_.tag_name)) -ge 10 -and
        @($_.assets.name) -contains "FRo-$App.zip" -and @($_.assets.name) -contains 'FRo-Installer.zip' -and @($_.assets.name) -contains 'SHA256SUMS.txt'
    } | Sort-Object { Get-BuildNumber ([string]$_.tag_name) } -Descending)[0]
if (-not $rel) {
    Say "No FRo build has $Name yet." 'Yellow'
    Done 0 5
}
$tag = [string]$rel.tag_name
$date = ([datetime]$rel.published_at).ToLocalTime().ToString('yyyy-MM-dd')
$installed = (Get-ItemProperty 'HKLM:\SOFTWARE\FRo\Apps' -ErrorAction SilentlyContinue).$App

Say "  Newest FRo build:    $tag ($date)"
Say "  Installed FRo build: $(if ($installed) { $installed } else { 'not known (installed before FRo Update)' })"
Say ''

if (-not $Force) {
    if ($installed -and $installed -eq $tag) {
        Say "$Name is up to date." 'Green'
        Done 0
    }
    if ($installed -and (Get-BuildNumber $installed) -gt (Get-BuildNumber $tag)) {
        Say "$Name is newer than the newest FRo build: nothing to update." 'Green'
        Done 0
    }
    if (-not $installed) {
        $answer = Read-Host "Install $Name from FRo build $tag? (Y/N)"
        if ($answer -notmatch '^(y|yes)$') { Say 'Nothing changed.'; Done 0 3 }
    }
}

$work = Join-Path $env:TEMP ("FRo-Update-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force -Path $work | Out-Null
$code = 1
try {
    $base = "https://github.com/$Repo/releases/download/$tag"
    $zip = Join-Path $work 'FRo-Installer.zip'
    Say "Downloading FRo Install of $tag..."
    Invoke-WebRequest -Uri "$base/FRo-Installer.zip" -OutFile $zip -UseBasicParsing -TimeoutSec 300
    # The same file as the release lists in SHA256SUMS.txt
    $sums = (Invoke-WebRequest -Uri "$base/SHA256SUMS.txt" -UseBasicParsing -TimeoutSec 60).Content
    if ($sums -is [byte[]]) { $sums = [Text.Encoding]::UTF8.GetString($sums) }
    $want = ($sums -split "`n" | Where-Object { $_ -match '\sFRo-Installer\.zip\s*$' } | Select-Object -First 1) -replace '\s.*$', ''
    $have = (Get-FileHash $zip -Algorithm SHA256).Hash
    if (-not $want -or $want.Trim().ToLowerInvariant() -ne $have.ToLowerInvariant()) { throw 'FRo-Installer.zip does not match SHA256SUMS.txt' }
    $dir = Join-Path $work 'installer'
    Expand-Archive -Path $zip -DestinationPath $dir -Force

    $wasRunning = ($App -eq 'TManager') -and [bool](Get-Process FRoTManager -ErrorAction SilentlyContinue)
    Say "Installing $Name from $tag..."
    Say ''
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $dir 'FRo-Install.ps1') -Apps $App -Release $base -Tag $tag -Update
    $ok = (Get-ItemProperty 'HKLM:\SOFTWARE\FRo\Apps' -ErrorAction SilentlyContinue).$App -eq $tag
    Say ''
    if ($ok) {
        Say "$Name is updated to FRo build $tag." 'Green'
        # FRo TManager was closed for its update: it is opened again, as this user (through Explorer)
        if ($wasRunning) {
            $exe = Get-ChildItem $env:ProgramFiles, $env:LOCALAPPDATA -Filter FRoTManager.exe -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
            if ($exe) { Start-Process explorer.exe -ArgumentList "`"$exe`"" }
        }
        $code = 0
    } else {
        Say "$Name was not updated: see C:\FRo\logs." 'Red'
    }
} catch {
    Say "Update failed: $($_.Exception.Message)" 'Red'
} finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
if ($code -eq 0) { Done 0 } else { Done 1 15 }
