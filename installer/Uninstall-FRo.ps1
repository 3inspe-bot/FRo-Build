<#
  Removes FRo Photos or FRo Mods, which FRo Setup put in Program Files.
  Settings > Apps runs this; it can also be run by hand:
    Uninstall-FRo.ps1 -App Photos
    Uninstall-FRo.ps1 -App Mods
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Photos', 'Mods')]
    [string]$App
)

$names = @{ Photos = 'FRo Photos'; Mods = 'FRo Mods' }
$name = $names[$App]
$dest = Join-Path $env:ProgramFiles $name

# Settings > Apps starts this script from the folder it removes: work from a copy in TEMP
if ($PSScriptRoot -and $PSScriptRoot.StartsWith($dest, [StringComparison]::OrdinalIgnoreCase)) {
    $copy = Join-Path $env:TEMP 'Uninstall-FRo.ps1'
    Copy-Item $PSCommandPath $copy -Force
    Start-Process powershell.exe -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$copy`"", '-App', $App) -Verb RunAs
    return
}

if ($App -eq 'Mods') {
    $exe = Join-Path $dest 'FRoMods.exe'
    if (Test-Path $exe) { & $exe -exit -wait 2>$null }
    Stop-Service -Name 'FRoMods' -Force -ErrorAction SilentlyContinue
    & sc.exe delete FRoMods | Out-Null
}

Get-Process | Where-Object { $_.Path -and $_.Path.StartsWith($dest, [StringComparison]::OrdinalIgnoreCase) } | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800
Remove-Item -Path $dest -Recurse -Force -ErrorAction SilentlyContinue

$startMenu = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs'
Remove-Item -Path (Join-Path $startMenu "$name.lnk") -Force -ErrorAction SilentlyContinue
foreach ($desk in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('CommonDesktopDirectory'))) {
    if ($desk) { Remove-Item -Path (Join-Path $desk "$name.lnk") -Force -ErrorAction SilentlyContinue }
}
Remove-Item -Path "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\FRo.$App" -Recurse -Force -ErrorAction SilentlyContinue

if ($App -eq 'Photos') {
    # its "Default apps" registration
    Remove-ItemProperty -Path 'HKLM:\SOFTWARE\RegisteredApplications' -Name 'FRoPhotos' -ErrorAction SilentlyContinue
    Remove-Item -Path 'HKLM:\SOFTWARE\FRoPhotos' -Recurse -Force -ErrorAction SilentlyContinue
    Get-ChildItem 'HKLM:\SOFTWARE\Classes' -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -like 'FRoPhotos.AssocFile.*' } |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
}
if ($App -eq 'Mods') {
    # its settings and mods (kept by the program in ProgramData and the registry)
    Remove-Item -Path (Join-Path $env:ProgramData 'FRo Mods') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -Path 'HKLM:\SOFTWARE\FRo Mods' -Recurse -Force -ErrorAction SilentlyContinue
}
