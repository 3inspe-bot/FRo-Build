<#
    FRo Windows Update, by F4RIS
    FRo-WindowsUpdate.ps1 -On    Windows Update works again: you check for updates in Settings,
                                 nothing is installed by itself
    FRo-WindowsUpdate.ps1 -Off   locked again, as the FRo playbook set it
#>
param([switch]$On, [switch]$Off)

if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    if ($On) { $a += '-On' }; if ($Off) { $a += '-Off' }
    Start-Process powershell.exe -ArgumentList $a -Verb RunAs
    exit
}
if (-not $On -and -not $Off) {
    Write-Host 'FRo Windows Update'
    Write-Host '  1  on   (you check for updates yourself in Settings)'
    Write-Host '  2  off  (locked)'
    $c = Read-Host '1 or 2'
    if ($c -eq '1') { $On = $true } elseif ($c -eq '2') { $Off = $true } else { exit }
}

$pol = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate'
$vis = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer'
$pages = 'windowsupdate', 'windowsupdate-action', 'windowsupdate-history', 'windowsupdate-options',
         'windowsupdate-restartoptions', 'windowsupdate-activehours', 'delivery-optimization'
$tasks = '\Microsoft\Windows\UpdateOrchestrator\', '\Microsoft\Windows\WindowsUpdate\', '\Microsoft\Windows\InstallService\'

$cur = [string](Get-ItemProperty $vis -Name SettingsPageVisibility -ErrorAction SilentlyContinue).SettingsPageVisibility
$list = @(($cur -replace '^hide:', '') -split ';' | Where-Object { $_ -and $pages -notcontains $_ })

if ($On) {
    & sc.exe config wuauserv start= demand | Out-Null
    & sc.exe config UsoSvc start= delayed-auto | Out-Null
    & sc.exe config uhssvc start= delayed-auto 2>$null | Out-Null
    Remove-ItemProperty $pol -Name DoNotConnectToWindowsUpdateInternetLocations, SetDisableUXWUAccess -ErrorAction SilentlyContinue
    Remove-ItemProperty "$pol\AU" -Name NoAutoUpdate -ErrorAction SilentlyContinue
    foreach ($p in $tasks) { Get-ScheduledTask -TaskPath $p -ErrorAction SilentlyContinue | Enable-ScheduledTask -ErrorAction SilentlyContinue | Out-Null }
    if ($list.Count) { Set-ItemProperty $vis SettingsPageVisibility ('hide:' + ($list -join ';')) }
    else { Remove-ItemProperty $vis -Name SettingsPageVisibility -ErrorAction SilentlyContinue }
    Start-Service wuauserv -ErrorAction SilentlyContinue
    Write-Host 'Windows Update is on. Settings > Windows Update > Check for updates.' -ForegroundColor Green
    Start-Process 'ms-settings:windowsupdate'
} else {
    Stop-Service wuauserv, UsoSvc -Force -ErrorAction SilentlyContinue
    & sc.exe config wuauserv start= disabled | Out-Null
    & sc.exe config UsoSvc start= disabled | Out-Null
    & sc.exe config uhssvc start= disabled 2>$null | Out-Null
    # (made only when missing: New-Item -Force on a key that exists wipes its other values)
    if (-not (Test-Path -LiteralPath "$pol\AU")) { New-Item -Path "$pol\AU" -Force | Out-Null }
    Set-ItemProperty $pol DoNotConnectToWindowsUpdateInternetLocations 1 -Type DWord
    Set-ItemProperty $pol SetDisableUXWUAccess 1 -Type DWord
    Set-ItemProperty "$pol\AU" NoAutoUpdate 1 -Type DWord
    foreach ($p in $tasks) { Get-ScheduledTask -TaskPath $p -ErrorAction SilentlyContinue | Disable-ScheduledTask -ErrorAction SilentlyContinue | Out-Null }
    Set-ItemProperty $vis SettingsPageVisibility ('hide:' + (($list + $pages) -join ';'))
    Write-Host 'Windows Update is locked.' -ForegroundColor Green
}
Start-Sleep -Seconds 3
