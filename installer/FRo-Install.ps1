<#
  FRo Install, by F4RIS
  =====================
  Installs the FRo apps and puts them in place of the Windows programs they
  replace. The apps are built on GitHub from each app's original source with
  the FRo changes (https://github.com/3inspe-bot/FRo-Build), and this script
  downloads the latest build:

    FRo TManager  Task Manager           Ctrl+Shift+Esc, the taskbar menu, taskmgr
    FRo Files     File Explorer windows  folders, Win+E, This PC, Open/Save, archives
    FRo Photos    Photos                 default for pictures
    FRo Notes     Notepad                default for text files, notepad.exe
    FRo Player    Media Player           default for video and music, wmplayer.exe
    FRo Mods      mods for Windows

    powershell -ExecutionPolicy Bypass -File FRo-Install.ps1
    ... -Apps Notes,Player     only these apps
    ... -NoMods                every app but FRo Mods
    ... -NoApps                no FRo app, FRo Mods alone (with -NoMods: only the Windows parts)
    ... -From C:\builds        use FRo-<App>.zip files from a folder instead of downloading
    ... -Tag test-12 -Update   (FRo Update) the FRo build being installed; no retry at sign-in
    ... -NoUpdates             (FRo Strong) kept for the playbooks that pass it: no app updates itself anyway

  FRo Update, the program that updates the FRo apps, is not installed: it is FRo-Update.exe on the
  FRo releases page, run when you want to update.

  Needs internet (about 400 MB) unless -From is given. Log: C:\FRo\logs
#>
param(
    # TManager, Files, Photos, Notes, Player, Mods
    [string[]]$Apps,
    [switch]$NoMods,
    [switch]$NoApps,
    [string]$From,
    [string]$Release = 'https://github.com/3inspe-bot/FRo-Build/releases/latest/download',
    [string]$Tag,
    [switch]$Update,
    [switch]$NoUpdates
)

# 64-bit Windows: FRo Install runs in the 64-bit PowerShell. The 32-bit one, "Windows PowerShell (x86)",
# sees C:\Program Files (x86) as Program Files and another part of the registry, so the apps went to
# the wrong place and some did not install: it starts this again in the 64-bit one, and waits
if ([Environment]::Is64BitOperatingSystem -and -not [Environment]::Is64BitProcess) {
    $ps64 = Join-Path $env:WINDIR 'SysNative\WindowsPowerShell\v1.0\powershell.exe'
    $again = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $PSCommandPath)
    foreach ($k in $PSBoundParameters.Keys) {
        $v = $PSBoundParameters[$k]
        if ($v -is [System.Management.Automation.SwitchParameter]) { if ($v.IsPresent) { $again += "-$k" } }
        elseif ($v -is [array]) { $again += "-$k"; $again += ($v -join ',') }
        else { $again += "-$k"; $again += "$v" }
    }
    Write-Host 'FRo Install: starting again in the 64-bit PowerShell...' -ForegroundColor DarkGray
    & $ps64 @again
    exit $LASTEXITCODE
}

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$Here = $PSScriptRoot
$Root = 'C:\FRo'
$Logs = Join-Path $Root 'logs'
$Bin  = Join-Path $Root 'bin'
$Work = Join-Path $Root 'download'
foreach ($d in $Logs, $Bin, $Work) { New-Item -ItemType Directory -Force -Path $d | Out-Null }
Start-Transcript -Path (Join-Path $Logs ('install-{0:yyyyMMdd-HHmmss}.log' -f (Get-Date))) | Out-Null

$Names = [ordered]@{ TManager = 'FRo TManager'; Files = 'FRo Files'; Photos = 'FRo Photos'; Notes = 'FRo Notes'; Player = 'FRo Player'; Mods = 'FRo Mods' }
$ModsHome   = Join-Path $env:ProgramFiles 'FRo Mods'
$ModsData   = Join-Path $env:ProgramData 'FRo Mods'
$PhotosHome = Join-Path $env:ProgramFiles 'FRo Photos'
$WebView2Online = 'https://go.microsoft.com/fwlink/p/?LinkId=2124703'

$ImageExts = '.jpg', '.jpeg', '.jpe', '.jfif', '.png', '.gif', '.bmp', '.dib', '.webp', '.tif', '.tiff', '.ico', '.heic', '.heif', '.avif', '.jxl', '.svg'
$TextExts  = '.txt', '.log', '.ini', '.cfg', '.conf', '.md', '.markdown', '.json', '.xml', '.csv', '.yml', '.yaml', '.toml'
$MediaExts = '.mp4', '.mkv', '.avi', '.mov', '.wmv', '.webm', '.m4v', '.mpg', '.mpeg', '.ts', '.3gp', '.flv',
             '.mp3', '.flac', '.wav', '.m4a', '.aac', '.ogg', '.oga', '.opus', '.wma'
$ArchiveExts = '.zip', '.7z', '.rar', '.tar', '.tgz', '.txz', '.tzst', '.tbz2', '.tbz', '.gz', '.bz2', '.xz', '.zst'

# Which apps: -Apps, else apps.txt written by the playbook, else all. "-Apps Files,Notes" given to
# powershell -File arrives as one text "Files,Notes" (FRo Update starts it so): it is split here
if ($Apps) {
    $Apps = @($Apps | ForEach-Object { $_ -split '[,;\s]+' } | Where-Object { $_ })
    foreach ($a in $Apps) { if (-not $Names.Contains($a)) { throw "-Apps: '$a' is not an FRo app (TManager, Files, Photos, Notes, Player, Mods)" } }
}
if (-not $Apps) {
    $list = Join-Path $Here 'apps.txt'
    if (Test-Path $list) { $Apps = @(Get-Content $list | ForEach-Object { $_.Trim() } | Where-Object { $Names.Contains($_) } | Select-Object -Unique) }
    else { $Apps = @($Names.Keys) }
}
$Apps = @($Names.Keys | Where-Object { $Apps -contains $_ })   # fixed order
# -NoMods: FRo Mods left out (the playbook's FRo Mods box unticked, e.g. a Windows with StartAllBack)
if ($NoMods) { $Apps = @($Apps | Where-Object { $_ -ne 'Mods' }) }
# -NoApps: the FRo apps left out (the playbook's FRo apps box unticked): FRo Mods alone, unless
# -NoMods too, and the Windows parts below (Narrator and the rest off) all the same
if ($NoApps) { $Apps = @($Apps | Where-Object { $_ -eq 'Mods' }) }

# ------------------------------------------------------------------ helpers
function Say([string]$m, [string]$c = 'Gray') { Write-Host $m -ForegroundColor $c }

# A folder made the same as the build (robocopy /MIR). A file that is in use cannot be written over,
# like FRo Mods' engine, which stays loaded in Explorer and other programs after FRo Mods stops; but it
# can be renamed: such a file is set aside as <name>.fro-old-<n>, the new one goes in its place, and
# what was set aside is deleted at a later install (or after a restart, when nothing holds it).
function Copy-Mirror([string]$From, [string]$To) {
    New-Item -ItemType Directory -Force -Path $To | Out-Null
    Get-ChildItem $To -Recurse -Force -Filter '*.fro-old-*' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    & robocopy.exe $From $To /MIR /XF '*.fro-old-*' /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -lt 8) { return }
    $set = 0
    $base = (Get-Item -LiteralPath $From).FullName.TrimEnd('\')
    foreach ($f in Get-ChildItem -LiteralPath $base -Recurse -File -Force) {
        $dest = Join-Path $To $f.FullName.Substring($base.Length + 1)
        if (-not (Test-Path -LiteralPath $dest)) { continue }
        try { $h = [IO.File]::Open($dest, 'Open', 'ReadWrite', 'None'); $h.Close(); continue } catch { }
        try { Rename-Item -LiteralPath $dest -NewName ((Split-Path $dest -Leaf) + '.fro-old-' + [DateTime]::Now.Ticks) -Force -ErrorAction Stop; $set++ }
        catch { Say "      [in use] ${dest}: $($_.Exception.Message)" 'Yellow' }
    }
    & robocopy.exe $From $To /MIR /XF '*.fro-old-*' /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "copy failed ($LASTEXITCODE)" }
    if ($set) { Say "      $set file(s) in use were set aside; they go at a later install or restart" 'DarkGray' }
}

# A registry key, made only when it is missing. (New-Item -Force on a key that exists deletes it with
# all its values and makes it again: it wiped the build records of the other FRo apps, the playbook's
# policies, FRo Mods' settings, other programs' startup entries and Open with lists.)
function New-Key([string[]]$Path) {
    foreach ($p in $Path) { if (-not (Test-Path -LiteralPath $p)) { New-Item -Path $p -Force | Out-Null } }
}

function Run([string]$Exe, [object[]]$A = @()) {
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try { & $Exe @A 2>&1 | ForEach-Object { if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.Exception.Message } else { $_ } } | Out-Host }
    finally { $ErrorActionPreference = $old }
    if ($LASTEXITCODE -ne 0) { throw ("{0} failed with exit code {1}" -f (Split-Path $Exe -Leaf), $LASTEXITCODE) }
}

function Get-File([string]$Url, [string]$Dest) {
    for ($i = 1; $i -le 4; $i++) {
        & curl.exe -fsSL --retry 3 -o $Dest $Url
        if ($LASTEXITCODE -eq 0 -and (Test-Path $Dest)) { return }
        Start-Sleep -Seconds (5 * $i)
    }
    throw "Download failed: $Url"
}

# The app's build: FRo-<App>.zip from the latest release (or -From), unpacked
function Get-Build([string]$App) {
    $zip = Join-Path $Work "FRo-$App.zip"
    if ($From) { Copy-Item (Join-Path $From "FRo-$App.zip") $zip -Force }
    else { Get-File "$Release/FRo-$App.zip" $zip }
    $dir = Join-Path $Work $App
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    & tar.exe -xf $zip -C $dir 2>$null
    if ($LASTEXITCODE -ne 0) { Expand-Archive -Path $zip -DestinationPath $dir -Force }
    Remove-Item $zip -Force
    return $dir
}

function Get-InstalledApp([string]$Pattern) {
    $roots = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall',
             'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall'
    foreach ($r in $roots) {
        Get-ChildItem $r -ErrorAction SilentlyContinue | ForEach-Object {
            $p = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue
            if ($p.DisplayName -like $Pattern -or $_.PSChildName -like $Pattern) { [pscustomobject]@{ Key = $_.PSPath; Props = $p } }
        }
    }
}

# Apps & features: made by F4RIS, no links to other sites
function Set-FRoUninstallEntry($Entry, [string]$Name) {
    if (-not $Entry) { return }
    Set-ItemProperty $Entry.Key 'DisplayName' $Name
    Set-ItemProperty $Entry.Key 'Publisher' 'F4RIS'
    foreach ($v in 'URLInfoAbout', 'URLUpdateInfo', 'HelpLink', 'HelpTelephone', 'Contact', 'Comments', 'Readme') {
        Remove-ItemProperty $Entry.Key -Name $v -ErrorAction SilentlyContinue
    }
}

function New-Shortcut([string]$Lnk, [string]$Target, [string]$Dir) {
    $s = (New-Object -ComObject WScript.Shell).CreateShortcut($Lnk)
    $s.TargetPath = $Target; $s.WorkingDirectory = $Dir; $s.IconLocation = "$Target,0"; $s.Save()
}

# Default apps, two ways. PS-SFTA (MIT) writes the per-user choice with its hash, at once; newer Windows
# (UserChoiceLatest) no longer takes that hash and asks which app to use instead. So each default is also
# written to C:\FRo\DefaultApps.xml, Windows' own default associations file, which Group Policy has
# Windows apply at every sign-in, writing the choice itself
. (Join-Path $Here 'lib\SFTA.ps1')
$DefaultApps = [ordered]@{}
$DefaultAppsXml = Join-Path $Root 'DefaultApps.xml'
function Set-Default([string]$ProgId, [string[]]$Exts) {
    foreach ($e in $Exts) {
        $DefaultApps[$e] = $ProgId
        try { Set-FTA $ProgId $e } catch { Say "      could not set $e : $($_.Exception.Message)" 'Yellow' }
    }
}

function Save-DefaultApps {
    if (-not $DefaultApps.Count) { return }
    # what an earlier run set (other apps) stays
    $all = [ordered]@{}
    if (Test-Path $DefaultAppsXml) {
        try {
            foreach ($n in ([xml](Get-Content $DefaultAppsXml -Raw)).DefaultAssociations.Association) { $all[$n.Identifier] = $n.ProgId }
        } catch { }
    }
    foreach ($k in $DefaultApps.Keys) { $all[$k] = $DefaultApps[$k] }
    $x = New-Object System.Text.StringBuilder
    [void]$x.AppendLine('<?xml version="1.0" encoding="UTF-8"?>')
    [void]$x.AppendLine('<DefaultAssociations>')
    foreach ($k in $all.Keys) {
        $id = [Security.SecurityElement]::Escape($k); $pg = [Security.SecurityElement]::Escape($all[$k])
        [void]$x.AppendLine("  <Association Identifier=`"$id`" ProgId=`"$pg`" ApplicationName=`"FRo`" />")
    }
    [void]$x.AppendLine('</DefaultAssociations>')
    [IO.File]::WriteAllText($DefaultAppsXml, $x.ToString(), (New-Object Text.UTF8Encoding($false)))
    $pol = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\System'
    New-Key $pol
    Set-ItemProperty $pol 'DefaultAssociationsConfiguration' $DefaultAppsXml
    # and for users who sign in for the first time
    & dism.exe /Online /Import-DefaultAppAssociations:"$DefaultAppsXml" /Quiet /NoRestart | Out-Null
    Say "  Default apps: $($all.Count) file types, applied by Windows at every sign-in" 'Green'
}

# Defaults of an installed packaged app, read from what its manifest registered
function Set-PackageDefaults([string]$PackageName, [string[]]$Exts) {
    $pkg = Get-AppxPackage -Name $PackageName | Select-Object -First 1
    if (-not $pkg) { throw "$PackageName is not installed" }
    $base = "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages\$($pkg.PackageFullName)"
    # written by Windows a moment after the package is added: waited for, up to 30 seconds
    $fa = $null
    for ($i = 0; $i -lt 30 -and -not $fa; $i++) {
        $fa = Get-ChildItem $base -ErrorAction SilentlyContinue | ForEach-Object { Join-Path $_.PSPath 'Capabilities\FileAssociations' } |
            Where-Object { Test-Path $_ } | Select-Object -First 1
        if (-not $fa) { Start-Sleep -Seconds 1 }
    }
    if (-not $fa) { throw "no file associations registered for $PackageName" }
    $map = Get-ItemProperty $fa
    $n = 0
    foreach ($e in $Exts) {
        $prog = $map.$e
        if ($prog) { Set-Default $prog @($e); $n++ }
    }
    Say "      default for $n file types"
}

# A package signed with the F4RIS certificate that came with it
function Install-Package([string]$Dir) {
    $cer = Join-Path $Dir 'F4RIS.cer'
    if (Test-Path $cer) { Import-Certificate -FilePath $cer -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null }
    $pkg = Get-ChildItem $Dir -Recurse -Include *.msixbundle, *.appxbundle, *.msix, *.appx |
        Where-Object { $_.DirectoryName -notmatch '\\Dependencies(\\|$)' } |
        Sort-Object { if ($_.Extension -match 'bundle') { 0 } else { 1 } }, LastWriteTime -Descending | Select-Object -First 1
    if (-not $pkg) { throw "no package in $Dir" }
    $deps = @(Get-ChildItem $Dir -Recurse -Include *.appx, *.msix -ErrorAction SilentlyContinue |
        Where-Object { $_.DirectoryName -match '\\Dependencies(\\x64)?$' } | ForEach-Object { $_.FullName })
    $unlock = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock'
    New-Key $unlock
    Set-ItemProperty -Path $unlock -Name 'AllowAllTrustedApps' -Value 1 -Type DWord
    $add = @{ Path = $pkg.FullName; ForceApplicationShutdown = $true; ForceUpdateFromAnyVersion = $true }
    if ($deps.Count) { $add.DependencyPath = $deps }
    Add-AppxPackage @add
    try {
        $prov = @{ Online = $true; PackagePath = $pkg.FullName; SkipLicense = $true }
        if ($deps.Count) { $prov.DependencyPackagePath = $deps }
        Add-AppxProvisionedPackage @prov | Out-Null
    } catch { Say "      (not provisioned for new users: $($_.Exception.Message))" 'Yellow' }
    Say "      installed $($pkg.Name)"
}

Add-Type -Namespace FRo -Name Native -MemberDefinition @'
[DllImport("kernel32.dll", SetLastError = true)]
public static extern bool GetProcessTimes(IntPtr h, out long creation, out long exit, out long kernel, out long user);
'@
# The exact creation time FRo TManager checks (GetProcessTimes), not the rounded StartTime
function Get-CreationTime([System.Diagnostics.Process]$P) {
    $c = 0L; $e = 0L; $k = 0L; $u = 0L
    if ([FRo.Native]::GetProcessTimes($P.Handle, [ref]$c, [ref]$e, [ref]$k, [ref]$u)) { return [uint64]$c }
    return [uint64]$P.StartTime.ToFileTimeUtc()
}

$WebView2Guid = '{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'
function Test-WebView2 {
    foreach ($k in "HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\$WebView2Guid", "HKCU:\Software\Microsoft\EdgeUpdate\Clients\$WebView2Guid") {
        $pv = (Get-ItemProperty $k -ErrorAction SilentlyContinue).pv
        if (-not $pv -or $pv -eq '0.0.0.0') { continue }
        foreach ($base in "${env:ProgramFiles(x86)}\Microsoft\EdgeWebView\Application", "$env:LOCALAPPDATA\Microsoft\EdgeWebView\Application") {
            if (Test-Path (Join-Path $base "$pv\msedgewebview2.exe")) { return $true }
        }
    }
    return $false
}

# FRo Photos and FRo Mods draw parts of their windows with WebView2; the playbook's Edge removal takes it away
# WebView2 brings Edge Update with it (two services, scheduled tasks, MicrosoftEdgeUpdate.exe
# running after every start). WebView2 works without it; it is only not updated by itself.
function Disable-EdgeUpdate {
    foreach ($n in 'edgeupdate', 'edgeupdatem', 'MicrosoftEdgeElevationService') {
        if (Get-Service $n -ErrorAction SilentlyContinue) {
            Stop-Service $n -Force -ErrorAction SilentlyContinue
            Set-Service $n -StartupType Disabled -ErrorAction SilentlyContinue
        }
    }
    Get-ScheduledTask -TaskName 'MicrosoftEdgeUpdate*' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue
    Get-Process MicrosoftEdgeUpdate -ErrorAction SilentlyContinue | Stop-Process -Force
}

function Install-WebView2 {
    if (Test-WebView2) { Disable-EdgeUpdate; return }
    $setup = Join-Path $Here 'webview2\MicrosoftEdgeWebview2Setup.exe'
    # with -From: the standalone installer in that folder installs with no internet
    if ($From -and (Test-Path (Join-Path $From 'MicrosoftEdgeWebView2RuntimeInstallerX64.exe'))) { $setup = Join-Path $From 'MicrosoftEdgeWebView2RuntimeInstallerX64.exe' }
    if (-not (Test-Path $setup)) { $setup = Join-Path $Work 'MicrosoftEdgeWebview2Setup.exe'; Get-File $WebView2Online $setup }
    # an entry left by the Edge removal (files gone) makes the installer think it is there
    Remove-Item "HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\$WebView2Guid" -Recurse -Force -ErrorAction SilentlyContinue
    Remove-ItemProperty 'HKLM:\SOFTWARE\Microsoft\EdgeUpdate', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate' -Name 'IsEdgeStableUninstalled' -ErrorAction SilentlyContinue
    $p = Start-Process $setup -ArgumentList '/silent /install' -Wait -PassThru
    if (Test-WebView2) { Say '      WebView2 installed' }
    else { throw "WebView2 setup exit code $($p.ExitCode), runtime still missing" }
    Disable-EdgeUpdate
}

# Top-level keys of a TOML file, written before its first [table] (keys after one would belong to it)
function Set-TomlTop([string]$Path, [System.Collections.IDictionary]$Values) {
    $lines = @(); if (Test-Path $Path) { $lines = @(Get-Content $Path -Encoding UTF8) }
    $first = $lines.Count
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -match '^\s*\[') { $first = $i; break } }
    $out = New-Object System.Collections.Generic.List[string]
    foreach ($k in $Values.Keys) { $out.Add("$k = $($Values[$k])") }
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($i -lt $first -and @($Values.Keys | Where-Object { $line -match ('^\s*' + [regex]::Escape($_) + '\s*=') }).Count) { continue }
        $out.Add($line)
    }
    New-Item -ItemType Directory -Force -Path (Split-Path $Path -Parent) | Out-Null
    [IO.File]::WriteAllLines($Path, $out, (New-Object Text.UTF8Encoding $false))
}

# The small FRo tools in lib\*.cs (FRo Redirect, FRo Snip), built with the C# compiler of the
# .NET Framework that every Windows has
function Get-CsTool([string]$Name) {
    $exe = Join-Path $Bin "$Name.exe"
    $src = Join-Path $Here "lib\$Name.cs"
    if ((Test-Path $exe) -and (Get-Item $exe).LastWriteTime -ge (Get-Item $src).LastWriteTime) { return $exe }
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
    if (-not (Test-Path $csc)) { throw 'the .NET Framework C# compiler is missing' }
    # A program that is running cannot be written over, but it can be
    # renamed: the old one is set aside and removed at a later run
    Get-ChildItem $Bin -Filter "$Name.exe.old-*" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    if (Test-Path $exe) {
        try { Remove-Item $exe -Force -ErrorAction Stop }
        catch { Move-Item $exe ("$exe.old-" + [DateTime]::Now.Ticks) -Force }
    }
    Run $csc @('/nologo', '/codepage:65001', '/target:winexe', '/optimize+', '/r:System.Web.Extensions.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', "/out:$exe", $src)
    if (-not (Test-Path $exe)) { throw "$Name.exe was not compiled" }
    return $exe
}

# Windows starts FRo Redirect in place of a Windows program (Image File Execution Options),
# which opens the FRo app: Start menu, Run, links and other programs that start that program
function Set-Redirect([string]$Image, [string]$Mode, [string]$Target) {
    $exe = Get-CsTool 'FRo-Redirect'
    $key = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\$Image"
    New-Key $key
    Set-ItemProperty $key 'Debugger' "`"$exe`" $Mode $Target"
    Say "      $Image opens $Target"
}

# FRo Mods' engine is FRo-Mods.dll; a mod DLL downloaded by an FRo Mods before 3.6 imports it as
# windhawk.dll (the repository's name), which no program has, so it never loaded. The two names
# are the same length: the name is changed in place and nothing else in the file moves.
function Repair-ModImports([string]$Dir) {
    if (-not (Test-Path $Dir)) { return }
    $latin = [Text.Encoding]::GetEncoding(28591)
    foreach ($f in Get-ChildItem $Dir -Recurse -Filter '*.dll' -File -ErrorAction SilentlyContinue) {
        try {
            $bytes = [IO.File]::ReadAllBytes($f.FullName)
            $text = $latin.GetString($bytes)
            $changed = $false
            foreach ($from in "windhawk.dll`0", "WINDHAWK.DLL`0", "Windhawk.dll`0") {
                $at = 0
                while (($at = $text.IndexOf($from, $at, [StringComparison]::Ordinal)) -ge 0) {
                    $latin.GetBytes("FRo-Mods.dll`0").CopyTo($bytes, $at)
                    $at += $from.Length; $changed = $true
                }
            }
            if ($changed) { [IO.File]::WriteAllBytes($f.FullName, $bytes); Say "      mod repaired: $($f.Name)" }
        } catch { Say "      [mod] $($f.Name): $($_.Exception.Message)" 'Yellow' }
    }
}

# The black Windows taskbar: Windows 11 Taskbar Styler, installed with FRoMods-CLI and set up
# FRo Start (mods\fro-start.wh.cpp): the Start menu of FRo, a mod of FRo Mods in a process of its own.
# Compiled here by FRo Mods' compiler and stored as local@fro-start; its look and theme are its settings
# in FRo Mods. Installed again each time, so that a newer FRo Start replaces the older; the settings the
# user gave it stay.
$StartModKey = 'HKLM:\SOFTWARE\FRo Mods\Engine\Mods\local@fro-start'

# FRo Mods compiles mods (FRo Start, and the user's own) with LLVM MinGW, which its installer, like the
# official one, does not carry: Compiler\ has only FRo Mods' own part of it. The official LLVM MinGW
# release (Apache-2.0 with LLVM exception) of the version FRo Mods is built for is added beside that part,
# which stays as it is. Python, LLDB and the 32-bit ARM target, which FRo Mods never uses, are left out
$LlvmMingw = @{
    Url    = 'https://github.com/mstorsjo/llvm-mingw/releases/download/20250417/llvm-mingw-20250417-msvcrt-x86_64.zip'
    Sha256 = '3ebf0e9bdaefe98d24c80eee7ea64824a9a9f93a89843eee97c0d40624acb511'
    Root   = 'llvm-mingw-20250417-msvcrt-x86_64'
}
function Install-ModsCompiler {
    $dest = Join-Path $ModsHome 'Compiler'
    if (Test-Path (Join-Path $dest 'bin\clang++.exe')) { return }
    Say '      the compiler for FRo Mods (LLVM MinGW, about 150 MB)...' 'DarkGray'
    $zip = Join-Path $Work 'llvm-mingw.zip'
    # with -From: the same release in that folder (llvm-mingw.zip), used in place: no download
    $local = if ($From) { Join-Path $From 'llvm-mingw.zip' }
    if ($local -and (Test-Path $local) -and (Get-FileHash $local -Algorithm SHA256).Hash -eq $LlvmMingw.Sha256) { $zip = $local }
    if (-not (Test-Path $zip) -or (Get-FileHash $zip -Algorithm SHA256).Hash -ne $LlvmMingw.Sha256) { Get-File $LlvmMingw.Url $zip }
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $LlvmMingw.Sha256) { throw 'the LLVM MinGW download is not the expected file' }
    $tmp = Join-Path $Work 'llvm-mingw'
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null
    $r = $LlvmMingw.Root
    & "$env:SystemRoot\System32\tar.exe" -xf $zip -C $tmp --exclude "$r/python" --exclude "$r/armv7-w64-mingw32" `
        --exclude "$r/bin/lldb*" --exclude "$r/bin/liblldb*" --exclude "$r/bin/libpython*"
    if ($LASTEXITCODE -ne 0) { throw "tar failed with exit code $LASTEXITCODE" }
    # files FRo Mods already has there are its own: kept (/XC /XN /XO copy only what is missing)
    & robocopy.exe (Join-Path $tmp $r) $dest /E /XC /XN /XO /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed with exit code $LASTEXITCODE" }
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    if ($zip -ne $local) { Remove-Item $zip -Force -ErrorAction SilentlyContinue }
    if (-not (Test-Path (Join-Path $dest 'bin\clang++.exe'))) { throw 'clang++.exe is missing after the compiler was added' }
    Say '      compiler: LLVM MinGW 20250417' 'Green'
}

# Whether Windows' own Start menu is gone: the playbook's option (it leaves HKLM\SOFTWARE\FRo
# NoWindowsStart=1), or its program missing
function Test-WindowsStartGone {
    if ((Get-ItemProperty 'HKLM:\SOFTWARE\FRo' -ErrorAction SilentlyContinue).NoWindowsStart -eq 1) { return $true }
    $exe = Join-Path $env:SystemRoot 'SystemApps\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\StartMenuExperienceHost.exe'
    return -not (Test-Path $exe)
}

function Test-StartModOn {
    if (-not (Test-Path $StartModKey)) { return $false }
    return (Get-ItemProperty $StartModKey -ErrorAction SilentlyContinue).Disabled -ne 1
}

# With Windows' Start menu gone FRo Start is always on: there is no other, and the Windows key would show
# "Critical Error". With it there, FRo Start stays as the user left it, and starts off, so that two Start
# menus never open at once.
function Set-StartMod {
    $src = Join-Path $Here 'mods\fro-start.wh.cpp'
    if (-not (Test-Path $src)) { throw 'mods\fro-start.wh.cpp is missing' }
    $cli = Join-Path $ModsHome 'FRoMods-CLI.exe'
    if (-not (Test-Path $cli)) { throw 'FRoMods-CLI.exe is missing from the build' }
    $a = @('--quiet', 'mod', 'install', '--file', $src)
    if (-not (Test-WindowsStartGone)) {
        # Windows' Start menu and Search are kept: FRo Start is not needed, and neither is its compiler,
        # unless the user had it on before
        if (-not (Test-StartModOn)) { Say '      FRo Start: not installed (the Windows Start menu and Search are kept)' 'DarkGray'; return }
    }
    Install-ModsCompiler
    Run $cli $a
    if (-not (Test-Path $StartModKey)) { throw 'FRoMods-CLI did not install it' }
    if ($a -contains '--disabled') {
        Say '      FRo Start: installed, off (Windows Start menu is still there); turn it on in FRo Mods' 'Green'
        return
    }
    # On, FRo Start takes Win+Shift+S too: FRo Snip, a process of its own, is not needed
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' 'FRo Snip' -ErrorAction SilentlyContinue
    Get-Process 'FRo-Snip' -ErrorAction SilentlyContinue | Stop-Process -Force
    Say '      FRo Start: on (Start button, Windows key, Win+S, Win+Shift+S)' 'Green'
}

# --------------------------------------------------------------------- apps
$Install = @{}

$Install.TManager = {
    $b = Get-Build 'TManager'
    $setup = Join-Path $b 'FRoTManager-setup.exe'
    Get-Process FRoTManager -ErrorAction SilentlyContinue | Stop-Process -Force
    $p = Start-Process $setup -ArgumentList '/S' -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "installer exit code $($p.ExitCode)" }

    $exe = $null
    foreach ($a in @(Get-InstalledApp '*FRo TManager*')) {
        $cands = @($a.Props.InstallLocation)
        if ($a.Props.UninstallString) { $cands += Split-Path (($a.Props.UninstallString -split '"' | Where-Object { $_ -match '\.exe' } | Select-Object -First 1)) -Parent }
        foreach ($c in $cands) {
            if ($c -and (Test-Path (Join-Path $c.Trim('"') 'FRoTManager.exe'))) { $exe = Join-Path $c.Trim('"') 'FRoTManager.exe'; break }
        }
        if ($exe) { break }
    }
    if (-not $exe) { $exe = Get-ChildItem $env:ProgramFiles, $env:LOCALAPPDATA -Filter FRoTManager.exe -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName }
    if (-not $exe) { throw 'FRoTManager.exe not found after install' }
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $ifeo = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\taskmgr.exe'

    # 1) its service: Task Manager may be replaced only once the service has recorded who owns it
    $p = Start-Process $exe -ArgumentList @('--argus-service-manage', 'install', $sid) -Wait -PassThru
    Say "      service install exit $($p.ExitCode)" 'DarkGray'
    # 2) the switch of its Settings page (Replace Task Manager), asked for by a running FRo TManager of this user
    if (-not (Get-ItemProperty $ifeo -ErrorAction SilentlyContinue).Debugger) {
        $ui = Start-Process $exe -PassThru
        Start-Sleep -Seconds 6
        $created = Get-CreationTime $ui
        $p = Start-Process $exe -ArgumentList @('--argus-taskmgr-manage', 'enable', $sid, "$($ui.Id)", "$created") -Wait -PassThru
        Say "      Task Manager switch exit $($p.ExitCode)" 'DarkGray'
    }
    # 3) else Windows starts FRoTManager.exe in place of taskmgr.exe directly
    if (-not (Get-ItemProperty $ifeo -ErrorAction SilentlyContinue).Debugger) {
        New-Key $ifeo
        Set-ItemProperty $ifeo 'Debugger' "`"$exe`""
    }
    Get-Process Taskmgr, FRoTManager -ErrorAction SilentlyContinue | Stop-Process -Force
    foreach ($a in @(Get-InstalledApp '*FRo TManager*')) { Set-FRoUninstallEntry $a 'FRo TManager' }
    Say '      Task Manager is FRo TManager (Ctrl+Shift+Esc)' 'Green'
}

$Install.Files = {
    $b = Get-Build 'Files'
    # install.ps1 of FRo Files: for you, Start menu + Desktop, and the file manager (folders, Win+E, This PC, Recycle Bin)
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $b 'install.ps1') -NoBuild -Desktop -Default
    if ($LASTEXITCODE -ne 0) { throw "install.ps1 failed ($LASTEXITCODE)" }
    $dest = Join-Path $env:LOCALAPPDATA 'Programs\FRo Files'
    $app = Join-Path $dest 'FRoFiles.exe'
    if (-not (Test-Path $app)) { throw "FRoFiles.exe is not in $dest" }
    Get-Process FRoFiles -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500

    # Quick setup, already answered: all black, Explorer windows open in FRo Files, it waits in
    # the background. The Windows taskbar stays (FRo Mods makes it black), so the Dock is off;
    # Win+Shift+S belongs to FRo Snip, which works with FRo Files closed too
    Set-TomlTop (Join-Path $env:APPDATA 'FRo Files\settings.toml') ([ordered]@{
        theme                  = '"black"'
        catch_explorer_windows = 'true'
        dock_enabled           = 'false'
        run_in_background      = 'true'
        quick_setup_closed     = 'true'
        quick_setup_clicked    = '["archives"]'
        snip_win_shift_s       = 'false'
    })

    # Open / Save windows of other programs: the dialog DLL in its own folder (as the app keeps it), readable by packaged apps
    $dll = Join-Path $dest 'frofiles_dialog.dll'
    if (Test-Path $dll) {
        $dlgDir = Join-Path $env:LOCALAPPDATA 'FRo Files\dialog\fro'
        New-Item -ItemType Directory -Force -Path $dlgDir | Out-Null
        Copy-Item $dll $dlgDir -Force
        & icacls.exe $dlgDir /grant '*S-1-15-2-1:(OI)(CI)RX' /grant '*S-1-15-2-2:(OI)(CI)RX' | Out-Null
        [IO.File]::WriteAllText((Join-Path $dlgDir 'frofiles-exe.txt'), $app)
        $dlgDll = Join-Path $dlgDir 'frofiles_dialog.dll'
        foreach ($c in '{DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7}', '{C0B4E2F3-BA21-4773-8DBA-335EC946EB8B}') {
            $k = "HKCU:\Software\Classes\CLSID\$c\InprocServer32"
            New-Item -Path $k -Force | Out-Null
            Set-ItemProperty $k '(default)' $dlgDll
            Set-ItemProperty $k 'ThreadingModel' 'Apartment'
        }
    }

    # Archives open in FRo Files
    $cls = 'HKCU:\Software\Classes'
    $prog = 'FRoFiles.Archive'
    New-Item -Path "$cls\$prog\shell\open\command" -Force | Out-Null
    Set-ItemProperty "$cls\$prog" '(default)' 'Compressed archive'
    New-Item -Path "$cls\$prog\DefaultIcon" -Force | Out-Null
    Set-ItemProperty "$cls\$prog\DefaultIcon" '(default)' '%SystemRoot%\system32\zipfldr.dll'
    Set-ItemProperty "$cls\$prog\shell\open\command" '(default)' "`"$app`" `"%1`""
    New-Item -Path "$cls\$prog\Application" -Force | Out-Null
    Set-ItemProperty "$cls\$prog\Application" 'ApplicationName' 'FRo Files'
    Set-ItemProperty "$cls\$prog\Application" 'ApplicationIcon' "`"$app`",0"
    Set-ItemProperty "$cls\$prog\Application" 'ApplicationCompany' 'F4RIS'
    $caps = 'HKCU:\Software\FRo Files\Capabilities'
    New-Item -Path "$caps\FileAssociations" -Force | Out-Null
    Set-ItemProperty $caps 'ApplicationName' 'FRo Files'
    Set-ItemProperty $caps 'ApplicationDescription' 'FRo Files'
    New-Key 'HKCU:\Software\RegisteredApplications'
    Set-ItemProperty 'HKCU:\Software\RegisteredApplications' 'FRoFiles' 'Software\FRo Files\Capabilities'
    foreach ($e in $ArchiveExts) {
        New-Key "$cls\$e\OpenWithProgids"
        New-ItemProperty -Path "$cls\$e\OpenWithProgids" -Name $prog -Value '' -PropertyType String -Force | Out-Null
        Set-ItemProperty "$caps\FileAssociations" $e $prog
    }
    Set-Default $prog $ArchiveExts

    # Starts with Windows, in the background
    $run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    New-Key $run
    Set-ItemProperty $run 'FRo Files' "`"$app`" --background"
    # FRo Look is not started with Windows: FRo Files starts it when a file is previewed (one process less)
    Remove-ItemProperty $run 'FRo Look' -ErrorAction SilentlyContinue
    Get-Process FRoLook -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Process $app -ArgumentList '--background'

    # FRo Snip (lib\FRo-Snip.cs): its own small program, from sign-in; Win+Shift+S starts the
    # screen snip of FRo Files whether FRo Files is open or not. It keeps one FRoFiles.exe
    # --snip-wait in the background (started, no window) so the snip comes at once
    try {
        if (Test-StartModOn) { throw 'not needed: FRo Start takes Win+Shift+S' }
        $snip = Get-CsTool 'FRo-Snip'
        Get-Process 'FRo-Snip' -ErrorAction SilentlyContinue | Stop-Process -Force
        Set-ItemProperty $run 'FRo Snip' "`"$snip`""
        # started through Explorer, so it runs as the user and not with this installer's rights
        Start-Process explorer.exe -ArgumentList "`"$snip`""
        Say '      Win+Shift+S: FRo Snip' 'Green'
    } catch { Say "      [FRo Snip] $($_.Exception.Message)" 'Yellow' }
    Say '      FRo Files: folders, Win+E, Explorer windows, Open/Save, archives, starts with Windows' 'Green'
}

$Install.Photos = {
    try { Install-WebView2 } catch { Say "      [WebView2] $($_.Exception.Message)" 'Yellow' }
    $pub = Get-Build 'Photos'
    $dest = $PhotosHome
    Get-Process FRoPhotos -ErrorAction SilentlyContinue | Stop-Process -Force
    Copy-Mirror $pub $dest
    $exe = Join-Path $dest 'FRoPhotos.exe'
    if (-not (Test-Path $exe)) { throw 'FRoPhotos.exe is missing from the build' }
    New-Shortcut (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\FRo Photos.lnk') $exe $dest

    # Settings > Apps entry
    $un = Join-Path $dest 'Uninstall-FRo.ps1'
    Copy-Item (Join-Path $Here 'Uninstall-FRo.ps1') $un -Force
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\FRo.Photos'
    New-Key $key
    Set-ItemProperty $key DisplayName 'FRo Photos'; Set-ItemProperty $key Publisher 'F4RIS'
    Set-ItemProperty $key DisplayIcon "$exe,0"; Set-ItemProperty $key InstallLocation $dest
    Set-ItemProperty $key UninstallString "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$un`" -App Photos"
    $ver = (Get-Item $exe).VersionInfo.ProductVersion; if ($ver) { Set-ItemProperty $key DisplayVersion $ver }

    # Registered as a photo viewer (Default apps), then made the default
    $cls = 'HKLM:\SOFTWARE\Classes'
    $cap = 'HKLM:\SOFTWARE\FRoPhotos\Capabilities'
    New-Item -Path "$cap\FileAssociations" -Force | Out-Null
    Set-ItemProperty $cap ApplicationName 'FRo Photos'; Set-ItemProperty $cap ApplicationDescription 'FRo Photos image viewer'
    New-Key 'HKLM:\SOFTWARE\RegisteredApplications'
    Set-ItemProperty 'HKLM:\SOFTWARE\RegisteredApplications' 'FRoPhotos' 'SOFTWARE\FRoPhotos\Capabilities'
    foreach ($e in $ImageExts) {
        $prog = 'FRoPhotos.AssocFile.' + $e.TrimStart('.').ToUpperInvariant()
        $icon = Join-Path $dest ('_ext_icons\' + $e.TrimStart('.').ToUpperInvariant() + '.ico')
        if (-not (Test-Path $icon)) { $icon = "$exe,0" }
        New-Item -Path "$cls\$prog\shell\open\command" -Force | Out-Null
        Set-ItemProperty "$cls\$prog" '(default)' ($e.TrimStart('.').ToUpperInvariant() + ' image')
        Set-ItemProperty "$cls\$prog" 'FriendlyAppName' 'FRo Photos'
        New-Item -Path "$cls\$prog\DefaultIcon" -Force | Out-Null
        Set-ItemProperty "$cls\$prog\DefaultIcon" '(default)' $icon
        Set-ItemProperty "$cls\$prog\shell\open\command" '(default)' "`"$exe`" `"%1`""
        New-Key "$cls\$e\OpenWithProgids"
        New-ItemProperty -Path "$cls\$e\OpenWithProgids" -Name $prog -Value '' -PropertyType String -Force | Out-Null
        Set-ItemProperty "$cap\FileAssociations" $e $prog
        Set-Default $prog @($e)
    }
    Say '      FRo Photos is the default for pictures' 'Green'
}

$Install.Notes = {
    Install-Package (Get-Build 'Notes')
    # Windows' Notepad (Store app and the notepad.exe of Windows) goes first: removing the
    # Windows one takes away C:\Windows\notepad.exe and System32\notepad.exe
    Get-AppxPackage -AllUsers 'Microsoft.WindowsNotepad*' -ErrorAction SilentlyContinue | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue
    Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -like 'Microsoft.WindowsNotepad*' } | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null
    try {
        Get-WindowsCapability -Online -ErrorAction Stop | Where-Object { $_.Name -like 'Microsoft.Windows.Notepad*' -and $_.State -eq 'Installed' } |
            ForEach-Object { Remove-WindowsCapability -Online -Name $_.Name -ErrorAction Stop | Out-Null; Say "      removed $($_.Name)" }
    } catch { Say "      [Notepad] $($_.Exception.Message)" 'Yellow' }

    # In their place a notepad.exe of FRo (FRo Redirect under that name) that opens FRo Notes:
    # "notepad file.txt" in cmd, Run, links and other programs. A real file, the same for every
    # user, so it does not matter who runs this setup.
    $redirect = Get-CsTool 'FRo-Redirect'
    $stub = Join-Path $env:WINDIR 'System32\notepad.exe'
    foreach ($d in (Join-Path $env:WINDIR 'System32'), $env:WINDIR, (Join-Path $env:WINDIR 'SysWOW64')) {
        if (-not (Test-Path $d)) { continue }
        try { Copy-Item $redirect (Join-Path $d 'notepad.exe') -Force -ErrorAction Stop }
        catch { Say "      [notepad.exe] ${d}: $($_.Exception.Message)" 'Yellow' }
    }
    Set-Redirect 'notepad.exe' 'exe' 'FRoNotes.exe'
    $ap = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\notepad.exe'
    New-Item -Path $ap -Force | Out-Null
    Set-ItemProperty $ap '(default)' $stub
    $open = "`"$stub`" `"%1`""

    # the text types Windows keeps for Notepad (.ini, .inf, .log, the Edit of scripts) open in FRo Notes
    foreach ($cls in 'HKLM:\SOFTWARE\Classes', 'HKCU:\Software\Classes') {
        foreach ($k in 'txtfilelegacy\Shell\Open\Command', 'inifile\Shell\Open\Command', 'inifile\Shell\Edit\Command',
                       'inffile\Shell\Open\Command', 'txtfile\Shell\Open\Command', 'txtfile\Shell\Edit\Command',
                       'Microsoft.PowerShellScript.1\Shell\Edit\Command', 'batfile\Shell\Edit\Command', 'cmdfile\Shell\Edit\Command',
                       'regfile\Shell\Edit\Command', 'VBSFile\Shell\Edit\Command', 'JSFile\Shell\Edit\Command') {
            New-Item -Path "$cls\$k" -Force | Out-Null
            Set-ItemProperty "$cls\$k" '(default)' $open
        }
    }
    Remove-Item 'Registry::HKEY_CLASSES_ROOT\*\OpenWithList\notepad.exe' -Recurse -Force -ErrorAction SilentlyContinue

    # Text files: a file type of FRo Notes that opens it through that notepad.exe. It is there for
    # every user from the first sign-in, before Windows has added the packaged app for them, so
    # the default is never dropped for want of the app.
    $cls = 'HKLM:\SOFTWARE\Classes'
    $cap = 'HKLM:\SOFTWARE\FRoNotes\Capabilities'
    New-Item -Path "$cap\FileAssociations" -Force | Out-Null
    Set-ItemProperty $cap ApplicationName 'FRo Notes'; Set-ItemProperty $cap ApplicationDescription 'FRo Notes text editor'
    New-Key 'HKLM:\SOFTWARE\RegisteredApplications'
    Set-ItemProperty 'HKLM:\SOFTWARE\RegisteredApplications' 'FRoNotes' 'SOFTWARE\FRoNotes\Capabilities'
    foreach ($e in $TextExts) {
        $up = $e.TrimStart('.').ToUpperInvariant()
        $prog = 'FRoNotes.AssocFile.' + $up
        New-Item -Path "$cls\$prog\shell\open\command" -Force | Out-Null
        Set-ItemProperty "$cls\$prog" '(default)' "$up file"
        Set-ItemProperty "$cls\$prog" 'FriendlyAppName' 'FRo Notes'
        New-Item -Path "$cls\$prog\DefaultIcon" -Force | Out-Null
        Set-ItemProperty "$cls\$prog\DefaultIcon" '(default)' '%SystemRoot%\System32\imageres.dll,-102'
        Set-ItemProperty "$cls\$prog\shell\open\command" '(default)' $open
        New-Key "$cls\$e\OpenWithProgids"
        New-ItemProperty -Path "$cls\$e\OpenWithProgids" -Name $prog -Value '' -PropertyType String -Force | Out-Null
        Set-ItemProperty "$cap\FileAssociations" $e $prog
        Set-Default $prog @($e)
    }
    Say "      FRo Notes is the default for $($TextExts.Count) text types; notepad opens FRo Notes" 'Green'
}

$Install.Player = {
    Install-Package (Get-Build 'Player')
    # Media Player out, FRo Player in
    Get-AppxPackage -AllUsers 'Microsoft.ZuneMusic*' -ErrorAction SilentlyContinue | Remove-AppxPackage -AllUsers -ErrorAction SilentlyContinue
    Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -like 'Microsoft.ZuneMusic*' } | Remove-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Out-Null
    Set-PackageDefaults 'FRo.Player' $MediaExts
    # the old Windows Media Player (wmplayer.exe) opens its files in FRo Player
    $pkg = Get-AppxPackage -Name 'FRo.Player' | Select-Object -First 1
    $appId = ($pkg | Get-AppxPackageManifest).Package.Applications.Application | Select-Object -First 1 -ExpandProperty Id
    Set-Redirect 'wmplayer.exe' 'open' "$($pkg.PackageFamilyName)!$appId"
    Say '      FRo Player is the default for video and music' 'Green'
}

$Install.Mods = {
    try { Install-WebView2 } catch { Say "      [WebView2] $($_.Exception.Message)" 'Yellow' }
    $L = Get-Build 'Mods'
    $ver = (Get-Content (Join-Path $L 'version.txt') -ErrorAction SilentlyContinue | Select-Object -First 1)
    Remove-Item (Join-Path $L 'version.txt') -ErrorAction SilentlyContinue
    $exe = Join-Path $ModsHome 'FRoMods.exe'

    # stop a running copy, then the FRo Mods folder as it was built
    if (Test-Path $exe) { & $exe -exit -wait 2>$null }
    Stop-Service -Name 'FRoMods' -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    Get-Process FRoMods, FRoMods-UI -ErrorAction SilentlyContinue | Stop-Process -Force
    New-Item -ItemType Directory -Force -Path $ModsHome, $ModsData | Out-Null
    Copy-Mirror $L $ModsHome
    if (-not (Test-Path $exe)) { throw 'FRoMods.exe is missing from the build' }

    $reg = 'HKLM:\SOFTWARE\FRo Mods'
    New-Key "$reg\Settings", "$reg\Engine"
    # no update check: an official update would put the original program back
    Set-ItemProperty "$reg\Settings" 'DisableUpdateCheck' 1 -Type DWord

    # its service, named FRoMods as the program expects (it runs as LocalSystem and starts with Windows)
    $svcCmd = "`"$exe`" -service"
    if (-not (Get-Service FRoMods -ErrorAction SilentlyContinue)) {
        New-Service -Name 'FRoMods' -BinaryPathName $svcCmd -DisplayName 'FRo Mods' -StartupType Automatic `
            -Description 'Applies the mods of FRo Mods to programs.' | Out-Null
    } else {
        Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Services\FRoMods' 'ImagePath' $svcCmd
        Set-Service -Name 'FRoMods' -StartupType Automatic -DisplayName 'FRo Mods'
    }
    & sc.exe failure FRoMods reset= 86400 actions= restart/5000/restart/5000//0 | Out-Null
    Start-Service -Name 'FRoMods'

    # Settings > Apps entry
    $un = Join-Path $ModsHome 'Uninstall-FRo.ps1'
    Copy-Item (Join-Path $Here 'Uninstall-FRo.ps1') $un -Force
    $key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\FRo.Mods'
    New-Key $key
    Set-ItemProperty $key DisplayName 'FRo Mods'; Set-ItemProperty $key Publisher 'F4RIS'
    Set-ItemProperty $key DisplayIcon "$exe,0"; Set-ItemProperty $key InstallLocation $ModsHome
    if ($ver) { Set-ItemProperty $key DisplayVersion $ver }
    Set-ItemProperty $key UninstallString "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$un`" -App Mods"

    New-Shortcut (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\FRo Mods.lnk') $exe $ModsHome

    # Mods that an earlier FRo Mods downloaded still name the engine windhawk.dll and never loaded
    Repair-ModImports (Join-Path $ModsData 'Engine\Mods')

    # no mods are added here: F4RIS picks and sets the mods in FRo Mods
    # FRo Start, the Start menu of FRo
    try { Set-StartMod } catch { Say "      [FRo Start] $($_.Exception.Message)" 'Yellow' }
    Start-Process $exe -ArgumentList '-tray-only'
    Say "      FRo Mods installed in $ModsHome" 'Green'
}

# The exe of an installed FRo app (none for the Store-style packages, FRo Notes and FRo Player)
function Get-MainExe([string]$App) {
    $p = switch ($App) {
        'Files'    { Join-Path $env:LOCALAPPDATA 'Programs\FRo Files\FRoFiles.exe' }
        'Photos'   { Join-Path $PhotosHome 'FRoPhotos.exe' }
        'Mods'     { Join-Path $ModsHome 'FRoMods.exe' }
        'TManager' {
            @((Join-Path $env:ProgramFiles 'FRo TManager\FRoTManager.exe'), (Join-Path $env:LOCALAPPDATA 'Programs\FRo TManager\FRoTManager.exe'),
              (Join-Path $env:ProgramFiles 'FRoTManager\FRoTManager.exe'), (Join-Path $env:LOCALAPPDATA 'Programs\FRoTManager\FRoTManager.exe')) |
                Where-Object { Test-Path $_ } | Select-Object -First 1
        }
    }
    if ($p -and (Test-Path $p)) { return $p }
}

# --------------------------------------------------------------------- main
# The FRo build installed (test-12, build-12), kept per app in HKLM\SOFTWARE\FRo\Apps: FRo Update
# (FRo-Update.exe from the releases page) compares it with the newest published build
if (-not $Tag -and -not $From) {
    if ($Release -match '/releases/download/([^/]+)/?$') { $Tag = $Matches[1] }
    elseif ($Release -match '/releases/latest/download') {
        try { $Tag = [string](Invoke-RestMethod -Uri 'https://api.github.com/repos/3inspe-bot/FRo-Build/releases/latest' -Headers @{ 'User-Agent' = 'FRo-Install' } -TimeoutSec 30).tag_name }
        catch { Say "  [build] $($_.Exception.Message)" 'DarkGray' }
    }
}
# FRo Update is a program of its own now (FRo-Update.exe on the releases page): the copy that earlier
# FRo builds put in C:\FRo, its Start shortcut and the Strong mark (Updates = 0) are taken away.
# (A copy that is running, the one updating, is left, and goes at a later run.)
if ($Apps.Count) { try {
    Remove-Item (Join-Path $Root 'FRo-Update.ps1') -Force -ErrorAction SilentlyContinue
    Get-ChildItem $Bin -Filter 'FRo-Update.exe*' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\FRo Update.lnk') -Force -ErrorAction SilentlyContinue
    Remove-ItemProperty 'HKLM:\SOFTWARE\FRo' -Name 'Updates' -ErrorAction SilentlyContinue
} catch { Say "  [FRo Update] $($_.Exception.Message)" 'Yellow' } }

Say "FRo Install, by F4RIS: $(($Apps | ForEach-Object { $Names[$_] }) -join ', ')$(if ($Tag) { " (FRo build $Tag)" })" 'White'
$failed = @()
foreach ($app in $Apps) {
    Say "  $($Names[$app])..." 'White'
    try {
        & $Install[$app]
        if ($Tag) {
            New-Key 'HKLM:\SOFTWARE\FRo\Apps'
            Set-ItemProperty 'HKLM:\SOFTWARE\FRo\Apps' $app $Tag
            # FRo Update's check-up: the app's exe as installed, which it compares with the one on disk
            $main = Get-MainExe $app
            if ($main) {
                Set-ItemProperty 'HKLM:\SOFTWARE\FRo\Apps' "$app.Exe" $main
                Set-ItemProperty 'HKLM:\SOFTWARE\FRo\Apps' "$app.Sha256" (Get-FileHash $main -Algorithm SHA256).Hash.ToLowerInvariant()
            }
        }
    }
    catch { $failed += $app; Say "    [failed] $($Names[$app]): $($_.Exception.Message)" 'Red' }
}
try { Save-DefaultApps } catch { Say "  [default apps] $($_.Exception.Message)" 'Yellow' }

# Windows programs a gaming PC does not use: Narrator, Magnifier, Voice access, Live captions.
# They stay on disk (Windows updates expect them) but do not start, from Start, Run or their
# keys (Win+Ctrl+Enter, Win+Plus, Win+Ctrl+S, Win+Ctrl+L) in the middle of a game.
try {
    $redirect = Get-CsTool 'FRo-Redirect'
    foreach ($p in 'Narrator.exe', 'Magnify.exe', 'VoiceAccess.exe', 'LiveCaptions.exe') {
        $key = "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\$p"
        New-Key $key
        Set-ItemProperty $key 'Debugger' "`"$redirect`" block"
    }
    Say '  Narrator, Magnifier, Voice access, Live captions: off'
} catch { Say "  [accessibility] $($_.Exception.Message)" 'Yellow' }
Remove-Item $Work -Recurse -Force -ErrorAction SilentlyContinue

if ($Update) {
    # FRo Update says itself what was updated; nothing is tried again at sign-in
} elseif ($failed.Count) {
    # what did not install (no internet, for example) is tried again at the next sign-in
    Set-Content -Path (Join-Path $Here 'apps.txt') -Value $failed
    $user = "$env:USERDOMAIN\$env:USERNAME"
    $cmd = "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $Here 'FRo-Install.ps1')`""
    # the builds come from a folder (the playbook's own copy): the next try takes them from there too
    if ($From) { $cmd += " -From `"$((Resolve-Path $From).Path)`"" }
    if ($Tag) { $cmd += " -Tag $Tag" }
    $action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $cmd
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
    $trigger.Delay = 'PT30S'
    $principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew
    Register-ScheduledTask -TaskName 'FRo Install' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force | Out-Null
    Say "  Not installed: $(($failed | ForEach-Object { $Names[$_] }) -join ', '). Tried again at the next sign-in." 'Yellow'
} else {
    Unregister-ScheduledTask -TaskName 'FRo Install' -Confirm:$false -ErrorAction SilentlyContinue
    if ($Apps.Count) { Say '  All FRo apps are installed.' 'Green' } else { Say '  No FRo app was chosen: only the Windows parts were set.' 'Green' }
}
Stop-Transcript | Out-Null
