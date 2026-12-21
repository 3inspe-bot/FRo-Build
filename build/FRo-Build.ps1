<#
  FRo Build, by F4RIS
  ===================
  Builds one FRo app on a GitHub Windows runner: its original source at the
  pinned commit, the FRo patch (patches\), then the build. The result goes to
  <Out>\<App>, ready for installer\FRo-Install.ps1:

    TManager  FRoTManager-setup.exe
    Files     FRoFiles.exe, FRoLook.exe, frofiles_dialog.dll, FRoFiles-ShellGuard.exe, install.ps1
    Photos    the app folder (FRoPhotos.exe ...)
    Notes     .msixbundle, Dependencies\, F4RIS.cer
    Player    .msixbundle, Dependencies\, F4RIS.cer
    Mods      the FRo Mods folder as installed (FRoMods.exe, Engine\, Compiler\, ModsRuntime\ ...)

    pwsh build/FRo-Build.ps1 -App Photos -Out out

  With -Latest it takes the newest code of the original instead of the pinned commit
  and puts the FRo changes on it with build\FRo-Rebrand.ps1, which writes what it did
  to <Out>\reports\<App>.md.

  With -Stable it takes the original's newest stable release (its newest tag that is a
  plain version: v1.3.2, 10.1.0.1221; no beta, rc or preview), the same way. Only forward:
  when the pinned commit is not older than that release (a pin on a newer beta, say), the
  pinned commit is built as it is.
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('TManager', 'Files', 'Photos', 'Notes', 'Player', 'Mods')]
    [string]$App,
    [string]$Out = 'out',
    [switch]$Latest,
    [switch]$Stable
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$Root = Split-Path -Parent $PSScriptRoot
$Src = Join-Path $Root '_src'
$Tmp = if ($env:RUNNER_TEMP) { $env:RUNNER_TEMP } else { [IO.Path]::GetTempPath() }
$Dest = Join-Path ([IO.Path]::GetFullPath((Join-Path $Root $Out))) $App
if (Test-Path $Dest) { Remove-Item $Dest -Recurse -Force }
New-Item -ItemType Directory -Force -Path $Src, $Dest | Out-Null

$Repos = @{
    TManager = @{ Url = 'https://github.com/Ray-lea/argus.git';         Commit = '6344fdefdf31cf0af6459530de81d8d256bf0b7c'; Patch = 'fro-tmanager-full.patch' }
    Files    = @{ Url = 'https://github.com/gelenmedya/rustyfiles.git';  Commit = 'e8df0b4388445d16aad6bc0143b88ce3465b6105'; Patch = 'fro-files-full.patch' }
    Photos   = @{ Url = 'https://github.com/d2phap/imageglass.git';      Commit = '3e9fe72504852f5c114c5121a3119be29a7f4316'; Patch = 'fro-photos-full.patch' }
    Notes    = @{ Url = 'https://github.com/0x7c13/notepads.git';        Commit = '6ec270c134b115d6bff38bc3966784e8893a419c'; Patch = 'fro-notes-full.patch' }
    Player   = @{ Url = 'https://github.com/huynhsontung/screenbox.git'; Commit = 'e267e22257c66d83c71124b81f23668b2d382b6d'; Patch = 'fro-player-full.patch' }
    Mods     = @{ Url = 'https://github.com/ramensoftware/windhawk.git'; Commit = '929b711c063b7b976b3e1727bde30dd34823e68c'; Patch = 'fro-mods-full.patch' }
}
# The parts of FRo Mods whose source is not public (the compiler, the mod hosts, the mod
# runtime and Microsoft's symbol DLLs) come from the official installer of the same version
$ModsUpstream = 'https://github.com/ramensoftware/windhawk/releases/download/2.0.0-beta.1/windhawk_setup.exe'
if ($Latest -and $App -eq 'Mods') {
    # with the newest code, the parts of the newest official release (beta ones included)
    $h = @{ 'User-Agent' = 'FRo-Build' }
    if ($env:GITHUB_TOKEN) { $h.Authorization = "Bearer $env:GITHUB_TOKEN" }
    $rel = Invoke-RestMethod -Headers $h -Uri 'https://api.github.com/repos/ramensoftware/windhawk/releases?per_page=10' |
        Where-Object { -not $_.draft -and ($_.assets.name -contains 'windhawk_setup.exe') } | Select-Object -First 1
    if ($rel) { $ModsUpstream = ($rel.assets | Where-Object name -eq 'windhawk_setup.exe').browser_download_url }
    Write-Host "Ready-made FRo Mods parts from $ModsUpstream"
}

function Run([string]$Exe, [object[]]$A = @()) {
    Write-Host ("> {0} {1}" -f $Exe, ($A -join ' ')) -ForegroundColor DarkGray
    & $Exe @A
    if ($LASTEXITCODE -ne 0) { throw ("{0} failed with exit code {1}" -f $Exe, $LASTEXITCODE) }
}
function Try-Run([string]$Exe, [object[]]$A = @()) {
    Write-Host ("> {0} {1}" -f $Exe, ($A -join ' ')) -ForegroundColor DarkGray
    & $Exe @A
    return ($LASTEXITCODE -eq 0)
}

# The original's newest stable release: its newest tag that is a plain version number
function Get-StableTag([string]$Dir) {
    $tags = @(& git -C $Dir tag -l | Where-Object { $_ -match '^v?\d+(\.\d+)+$' })
    if (-not $tags.Count) { return $null }
    return ($tags | Sort-Object { [version](($_ -replace '^v', '') -replace '^(\d+)$', '$1.0') } | Select-Object -Last 1)
}

# The original source at the exact commit the FRo changes were made on, with the changes applied
function Get-Source([string]$Key) {
    $r = $Repos[$Key]
    $dir = Join-Path $Src $Key
    if ($Stable) {
        if (-not (Test-Path (Join-Path $dir '.git'))) { Run git @('-c', 'core.autocrlf=false', 'clone', '--no-checkout', $r.Url, $dir) }
        Run git @('-C', $dir, 'config', 'core.autocrlf', 'false')
        $tag = Get-StableTag $dir
        $tagCommit = if ($tag) { (& git -C $dir rev-list -n 1 "refs/tags/$tag") } else { $null }
        & git -C $dir merge-base --is-ancestor $r.Commit "refs/tags/$tag" 2>$null
        $forward = $tag -and ($LASTEXITCODE -eq 0) -and ($tagCommit -ne $r.Commit)
        $reportDir = Join-Path ([IO.Path]::GetFullPath((Join-Path $Root $Out))) 'reports'
        New-Item -ItemType Directory -Force -Path $reportDir | Out-Null
        $report = Join-Path $reportDir "$Key.md"
        if ($forward) {
            Write-Host "Newest stable release of the original: $tag" -ForegroundColor Cyan
            $script:StableTag = $tag
            & (Join-Path $PSScriptRoot 'FRo-Rebrand.ps1') -App $Key -Dir $dir -Pin $r.Commit -Patch (Join-Path $Root "patches\$($r.Patch)") -Upstream "refs/tags/$tag" -Report $report
            return $dir
        }
        Write-Host "Newest stable release of the original: $tag; the pinned commit is not older, so it is built" -ForegroundColor Cyan
        Set-Content -Path $report -Encoding UTF8 -Value @("## $Key", '', "Newest stable release: $tag. The pinned commit ``$($r.Commit)`` is not older than it, so the pinned commit is built with the FRo patch, unchanged.")
        Run git @('-C', $dir, 'checkout', '-q', '-f', '-B', 'fro', $r.Commit)
        Run git @('-C', $dir, 'clean', '-q', '-fd')
        Run git @('-C', $dir, 'apply', '--binary', '--whitespace=nowarn', (Join-Path $Root "patches\$($r.Patch)"))
        return $dir
    }
    if ($Latest) {
        # the whole history: the merge needs the pinned commit and everything after it
        if (-not (Test-Path (Join-Path $dir '.git'))) { Run git @('-c', 'core.autocrlf=false', 'clone', '--no-checkout', $r.Url, $dir) }
        Run git @('-C', $dir, 'config', 'core.autocrlf', 'false')
        $report = Join-Path ([IO.Path]::GetFullPath((Join-Path $Root $Out))) "reports\$Key.md"
        & (Join-Path $PSScriptRoot 'FRo-Rebrand.ps1') -App $Key -Dir $dir -Pin $r.Commit -Patch (Join-Path $Root "patches\$($r.Patch)") -Report $report
        return $dir
    }
    if (-not (Test-Path (Join-Path $dir '.git'))) {
        Run git @('-c', 'core.autocrlf=false', 'clone', '--filter=blob:none', '--no-checkout', $r.Url, $dir)
    }
    Run git @('-C', $dir, 'config', 'core.autocrlf', 'false')
    Run git @('-C', $dir, 'checkout', '-q', '-f', '-B', 'fro', $r.Commit)
    Run git @('-C', $dir, 'clean', '-q', '-fd')
    Run git @('-C', $dir, 'apply', '--binary', '--whitespace=nowarn', (Join-Path $Root "patches\$($r.Patch)"))
    return $dir
}

# The package's version ends in the GitHub run number (1.5.6.0 -> 1.5.6.22): Windows installs a package
# over one of the same version only when it is the very same file, so without this a newer build of
# FRo Notes or FRo Player is refused (0x80073CFB) and they are never updated
function Set-PackageRevision([string]$Manifest) {
    $n = 0
    if (-not [int]::TryParse("$env:GITHUB_RUN_NUMBER", [ref]$n) -or $n -le 0) { return }
    $n = $n % 65536
    $bytes = [IO.File]::ReadAllBytes($Manifest)
    $bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $text = [IO.File]::ReadAllText($Manifest)
    $rx = [regex]'(?s)(<Identity\b[^>]*?\bVersion=")(\d+)\.(\d+)\.(\d+)\.(\d+)(")'
    if (-not $rx.IsMatch($text)) { throw "no package version in $Manifest" }
    $text = $rx.Replace($text, { param($m) $m.Groups[1].Value + $m.Groups[2].Value + '.' + $m.Groups[3].Value + '.' + $m.Groups[4].Value + '.' + $n + $m.Groups[6].Value }, 1)
    [IO.File]::WriteAllText($Manifest, $text, (New-Object Text.UTF8Encoding($bom)))
    Write-Host "  package version: $($rx.Match($text).Groups[2..5].Value -join '.')" -ForegroundColor DarkGray
}

function Get-MSBuild {
    $vw = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $m = & $vw -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\amd64\MSBuild.exe' | Select-Object -First 1
    if (-not $m) { throw 'MSBuild not found' }
    return $m
}

# A global.json that lets the build take the installed .NET 11 SDK, also a preview
function Set-GlobalJson([string]$Dir) {
    $v = (& dotnet --list-sdks | Where-Object { $_ -match '^11\.' } | ForEach-Object { ($_ -split ' ')[0] } | Select-Object -Last 1)
    if (-not $v) { throw '.NET 11 SDK not found' }
    Set-Content -Path (Join-Path $Dir 'global.json') -Encoding ASCII -Value ('{ "sdk": { "version": "' + $v + '", "rollForward": "latestFeature", "allowPrerelease": true } }')
}

# CN=F4RIS, the publisher in the Notes and Player manifests. Only the public .cer ships.
function New-SigningCert {
    $pw = [guid]::NewGuid().ToString('N')
    $c = New-SelfSignedCertificate -Type Custom -Subject 'CN=F4RIS' -KeyUsage DigitalSignature -FriendlyName 'F4RIS package signing' `
        -CertStoreLocation 'Cert:\CurrentUser\My' -NotAfter (Get-Date).AddYears(10) `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
    $pfx = Join-Path $Tmp 'F4RIS.pfx'
    Export-PfxCertificate -Cert $c -FilePath $pfx -Password (ConvertTo-SecureString $pw -AsPlainText -Force) | Out-Null
    Export-Certificate -Cert $c -FilePath (Join-Path $Dest 'F4RIS.cer') | Out-Null
    return @{ Pfx = $pfx; Password = $pw }
}

# Only what installs on x64: the bundle (named FRo...) and its x64 dependencies, next to F4RIS.cer
function Copy-PackageOutput([string]$PkgDir, [string]$Name) {
    $bundle = Get-ChildItem $PkgDir -Recurse -Include *.msixbundle, *.appxbundle | Select-Object -First 1
    if (-not $bundle) { $bundle = Get-ChildItem $PkgDir -Recurse -Include *.msix, *.appx | Where-Object { $_.DirectoryName -notmatch '\\Dependencies' } | Select-Object -First 1 }
    if (-not $bundle) { throw "no package in $PkgDir" }
    Copy-Item $bundle.FullName (Join-Path $Dest ($Name + '_x64' + $bundle.Extension))
    $deps = Join-Path $bundle.DirectoryName 'Dependencies\x64'
    if (Test-Path $deps) {
        $to = Join-Path $Dest 'Dependencies\x64'
        New-Item -ItemType Directory -Force -Path $to | Out-Null
        Get-ChildItem $deps -File -Include *.appx, *.msix -Recurse | Copy-Item -Destination $to
    }
}

# Byte-level edits of the FRo Mods parts that come ready-made from the official installer:
# each text is replaced by one of the same length or shorter, the rest filled with zeros,
# so nothing in the file moves.
function Find-Bytes([byte[]]$Hay, [byte[]]$Needle, [int]$From) {
    $last = $Hay.Length - $Needle.Length
    for ($i = $From; $i -le $last; $i++) {
        $i = [Array]::IndexOf($Hay, $Needle[0], $i, $last - $i + 1)
        if ($i -lt 0) { return -1 }
        $ok = $true
        for ($j = 1; $j -lt $Needle.Length; $j++) { if ($Hay[$i + $j] -ne $Needle[$j]) { $ok = $false; break } }
        if ($ok) { return $i }
    }
    return -1
}

function Edit-Binary([string]$Path, [object[]]$Edits) {
    $b = [IO.File]::ReadAllBytes($Path)
    foreach ($e in $Edits) {
        $enc = if ($e[2] -eq 'utf16') { [Text.Encoding]::Unicode } else { [Text.Encoding]::ASCII }
        $old = $enc.GetBytes($e[0]); $new = $enc.GetBytes($e[1])
        if ($new.Length -gt $old.Length) { throw "replacement longer than '$($e[0])'" }
        $fill = New-Object byte[] $old.Length
        [Array]::Copy($new, $fill, $new.Length)
        $n = 0; $i = 0
        while (($i = Find-Bytes $b $old $i) -ge 0) { [Array]::Copy($fill, 0, $b, $i, $fill.Length); $i += $old.Length; $n++ }
        if ($n -eq 0 -and $e[3] -ne 'optional') { throw "'$($e[0])' not found in $(Split-Path $Path -Leaf)" }
        Write-Host "  $(Split-Path $Path -Leaf): '$($e[0])' x$n" -ForegroundColor DarkGray
    }
    # The publisher's signature no longer matches the edited file: take it out (the Security
    # directory of the PE header) and the signature bytes at the end of the file with it
    $pe = [BitConverter]::ToInt32($b, 0x3C)
    $magic = [BitConverter]::ToUInt16($b, $pe + 24)
    $dir = $pe + 24 + $(if ($magic -eq 0x10B) { 96 } else { 112 }) + 4 * 8
    $off = [BitConverter]::ToInt32($b, $dir); $size = [BitConverter]::ToInt32($b, $dir + 4)
    if ($size -gt 0) {
        for ($k = 0; $k -lt 8; $k++) { $b[$dir + $k] = 0 }
        if ($off + $size -ge $b.Length - 8) { [byte[]]$b = $b[0..($off - 1)] }
    }
    [IO.File]::WriteAllBytes($Path, $b)
}

switch ($App) {
    'TManager' {
        $dir = Get-Source 'TManager'
        Push-Location $dir
        try {
            Run pwsh @('-NoProfile', '-File', 'scripts\install-nsis.ps1')
            Run node @('scripts\build.mjs', '--installer', '--arch', 'x64')
        } finally { Pop-Location }
        $setup = Get-ChildItem (Join-Path $dir 'target\release\bundle\nsis') -Filter '*-setup.exe' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if (-not $setup) { throw 'installer not built' }
        Copy-Item $setup.FullName (Join-Path $Dest 'FRoTManager-setup.exe')
    }
    'Files' {
        $dir = Get-Source 'Files'
        Push-Location $dir
        try { Run cargo @('build', '--release', '-p', 'rf-app', '-p', 'rf-dialog', '-p', 'rf-shellguard') } finally { Pop-Location }
        foreach ($f in 'FRoFiles.exe', 'FRoLook.exe', 'frofiles_dialog.dll', 'FRoFiles-ShellGuard.exe') {
            Copy-Item (Join-Path $dir "target\release\$f") $Dest
        }
        Copy-Item (Join-Path $dir 'scripts\install.ps1') $Dest
    }
    'Photos' {
        $dir = Get-Source 'Photos'
        $s = Join-Path $dir 'source'
        Set-GlobalJson $s
        Run dotnet @('publish', (Join-Path $s 'ImageGlass.Win32\ImageGlass.Win32.csproj'), '-c', 'Release', '-r', 'win-x64', '-p:Platform=x64', '-o', $Dest)
        Copy-Item -Path (Join-Path $s '__assets\__app\*') -Destination $Dest -Recurse -Force
        Get-ChildItem $Dest -Recurse -Filter *.pdb | Remove-Item -Force
        if (-not (Test-Path (Join-Path $Dest 'FRoPhotos.exe'))) { throw 'FRoPhotos.exe not built' }
    }
    'Notes' {
        $dir = Get-Source 'Notes'
        $cert = New-SigningCert
        $msb = Get-MSBuild
        $sln = Join-Path $dir 'src\Notepads.sln'
        $pkg = Join-Path $Tmp 'notes-pkg'
        # Not tied to the original developer's Microsoft Store entry: with it, the build checks
        # the package against that entry (name, publisher) and refuses F4RIS
        Remove-Item (Join-Path $dir 'src\Notepads\Package.StoreAssociation.xml') -Force -ErrorAction SilentlyContinue
        Set-PackageRevision (Join-Path $dir 'src\Notepads\Package.appxmanifest')
        $proj = Join-Path $dir 'src\Notepads\Notepads.csproj'
        (Get-Content $proj -Raw) -replace '\s*<None Include="Package.StoreAssociation.xml" />', '' | Set-Content $proj -NoNewline -Encoding UTF8
        # Production is the configuration Notepads releases with; the others rename the app to Notepads-Dev
        Run nuget @('restore', $sln)
        Run $msb @($sln, '/t:Restore', '/p:Configuration=Production', '/p:Platform=x64', '/v:minimal')
        $props = @('/p:Configuration=Production', '/p:Platform=x64', '/p:UapAppxPackageBuildMode=SideloadOnly', '/p:AppxBundle=Always',
            '/p:AppxBundlePlatforms=x64', "/p:AppxPackageDir=$pkg\", '/p:AppxPackageSigningEnabled=true',
            "/p:PackageCertificateKeyFile=$($cert.Pfx)", "/p:PackageCertificatePassword=$($cert.Password)", '/m', '/v:minimal')
        if (-not (Test-Path (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\Platforms\UAP\10.0.22621.0'))) {
            $newest = Get-ChildItem (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\Platforms\UAP') -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
            if ($newest) { $props += "/p:TargetPlatformVersion=$($newest.Name)" }
        }
        Run $msb (@($sln) + $props)
        Copy-PackageOutput $pkg 'FRoNotes'
    }
    'Player' {
        $dir = Get-Source 'Player'
        $cert = New-SigningCert
        $msb = Get-MSBuild
        Set-GlobalJson $dir
        Set-PackageRevision (Join-Path $dir 'Screenbox\Package.appxmanifest')
        $pkg = Join-Path $Tmp 'player-pkg'
        Run $msb @((Join-Path $dir 'Screenbox\Screenbox.csproj'), '-restore', "-p:RestoreConfigFile=$(Join-Path $dir 'nuget.config')",
            '-p:ContinuousIntegrationBuild=true', '-p:Configuration=Release', '-p:Platform=x64', '-p:UapAppxPackageBuildMode=SideloadOnly',
            '-p:AppxBundlePlatforms=x64', "-p:AppxPackageDir=$pkg\", '-p:AppxPackageSigningEnabled=true',
            "-p:PackageCertificateKeyFile=$($cert.Pfx)", "-p:PackageCertificatePassword=$($cert.Password)", '-m', '-v:minimal')
        Copy-PackageOutput $pkg 'FRoPlayer'
    }
    'Mods' {
        $dir = Get-Source 'Mods'
        $msb = Get-MSBuild

        # The interface: the web part, then the Rust programs (UI, CLI, core DLL) that carry it
        # the shared IPC contract first: the interface takes it as a local package that is
        # compiled when installed, with its own TypeScript
        Push-Location (Join-Path $dir 'src\windhawk-webview-ipc-contract')
        try { Run npm @('ci', '--no-audit', '--no-fund') } finally { Pop-Location }
        $fe = Join-Path $dir 'src\windhawk-frontend'
        Push-Location $fe
        try { Run npm @('ci', '--no-audit', '--no-fund'); Run npm @('run', 'build-tauri') } finally { Pop-Location }
        $core = Join-Path $dir 'src\windhawk-core'
        # (the destination made first: copied into a folder that is not there, Copy-Item flattens the sub-folders, so the
        # interface's locales\en\translation.json landed in en\ and every text showed as its key)
        New-Item -ItemType Directory -Force -Path (Join-Path $core 'ui\assets') | Out-Null
        Copy-Item -Path (Join-Path $fe 'dist\apps\windhawk-frontend\*') -Destination (Join-Path $core 'ui\assets') -Recurse -Force
        Push-Location $core
        try { Run cargo @('build', '--release', '-p', 'windhawk-ui', '-p', 'windhawk-cli', '-p', 'windhawk-core-ffi') } finally { Pop-Location }

        # The app (tray, service) and the engine that goes into programs, 32 and 64 bit
        $sln = Join-Path $dir 'src\windhawk\windhawk.sln'
        Run nuget @('restore', $sln)
        foreach ($t in @(@('app', 'x64'), @('engine', 'Win32'), @('engine', 'x64'))) {
            $a = @($sln, '/m', "/t:$($t[0])", '/p:Configuration=Release', "/p:Platform=$($t[1])", '/v:minimal')
            if (-not (Try-Run $msb $a)) { Run $msb ($a + '/p:PlatformToolset=v145') }
        }
        $wsrc = Join-Path $dir 'src\windhawk'
        $built = @{
            App   = Join-Path $wsrc 'Release\FRoMods.exe'
            Ui    = Join-Path $core 'target\release\windhawk-ui.exe'
            Cli   = Join-Path $core 'target\release\windhawk-cli.exe'
            Core  = Join-Path $core 'target\release\windhawk_core.dll'
            Eng32 = Join-Path $wsrc 'Release\32'
            Eng64 = Join-Path $wsrc 'Release\64'
        }
        foreach ($f in $built.Values) { if (-not (Test-Path $f)) { throw "not built: $f" } }

        # The ready-made parts, read out of the official installer (it is not run)
        $setup = Join-Path $Tmp 'mods-upstream-setup.exe'
        # built on a newer stable release: that release's own installer has the matching parts
        if ($Stable -and $script:StableTag) { $ModsUpstream = "https://github.com/ramensoftware/windhawk/releases/download/$($script:StableTag)/windhawk_setup.exe" }
        Invoke-WebRequest -UseBasicParsing -Uri $ModsUpstream -OutFile $setup
        $up = Join-Path $Tmp 'mods-upstream'
        if (Test-Path $up) { Remove-Item $up -Recurse -Force }
        $7z = (Get-Command 7z.exe -ErrorAction SilentlyContinue).Source
        if (-not $7z) { $7z = Join-Path $env:ProgramFiles '7-Zip\7z.exe' }
        Run $7z @('x', '-y', "-o$up", $setup)
        $upEngine = Get-ChildItem (Join-Path $up 'Engine') -Directory | Select-Object -First 1
        if (-not $upEngine -or -not (Test-Path (Join-Path $up 'Compiler'))) { throw 'the official installer does not have the expected parts' }

        $L = $Dest
        Copy-Item $built.App  (Join-Path $L 'FRoMods.exe')
        Copy-Item $built.Ui   (Join-Path $L 'FRoMods-UI.exe')
        Copy-Item $built.Cli  (Join-Path $L 'FRoMods-CLI.exe')
        Copy-Item $built.Core (Join-Path $L 'FRoMods-Core.dll')
        Copy-Item (Join-Path $up 'Compiler') (Join-Path $L 'Compiler') -Recurse
        # the mod editor (creating and changing mods), as the official installer has it
        if (Test-Path (Join-Path $up 'UI')) { Copy-Item (Join-Path $up 'UI') (Join-Path $L 'UI') -Recurse }

        # The mod hosts: FRo names, and their texts say FRo Mods
        $hostEdits = @(
            @('windhawk-mod.exe', 'FRoMods-Mod.exe', 'utf16'),
            @('Make sure that Windhawk is running', 'Make sure that FRo Mods is running', 'utf16', 'optional'),
            @('is part of Windhawk and', 'is part of FRo Mods and', 'utf16', 'optional'),
            @("Windhawk mod`0", "FRo Mods Mod`0", 'utf16', 'optional'),
            @("Windhawk`0", "FRo Mods`0", 'utf16', 'optional'),
            @('Ramen Software', 'F4RIS', 'utf16', 'optional'))
        foreach ($h in @(@('windhawk-mod.exe', 'FRoMods-Mod.exe'), @('windhawk-mod-elevated.exe', 'FRoMods-Mod-Elevated.exe'), @('windhawk-mod-uiaccess.exe', 'FRoMods-Mod-UIAccess.exe'))) {
            $to = Join-Path $L $h[1]
            Copy-Item (Join-Path $up $h[0]) $to
            Edit-Binary $to $hostEdits
        }

        # The engine: built here, with Microsoft's symbol DLLs beside it
        $ver = (Get-Item (Join-Path $built.Eng64 'FRo-Mods.dll')).VersionInfo.ProductVersion
        if (-not $ver) { $ver = '2.0.0' }
        $ver = ($ver -split '[ +]')[0]
        $engDir = Join-Path $L "Engine\$ver"
        foreach ($arch in '32', '64') {
            $d = Join-Path $engDir $arch
            New-Item -ItemType Directory -Force -Path $d | Out-Null
            $from = if ($arch -eq '32') { $built.Eng32 } else { $built.Eng64 }
            Copy-Item (Join-Path $from 'FRo-Mods.dll'), (Join-Path $from 'FRo-Mods.lib') $d
            $u = Join-Path $upEngine.FullName $arch
            Copy-Item (Join-Path $u 'msdia140_windhawk.dll') (Join-Path $d 'msdia140_fromods.dll')
            Copy-Item (Join-Path $u 'symsrv_windhawk.dll') (Join-Path $d 'symsrv_fromods.dll')
            Copy-Item (Join-Path $u 'symsrv.yes') $d
        }
        [IO.File]::WriteAllLines((Join-Path $engDir 'engine.ini'), @(
            '[Storage]', 'Portable=0', 'AppDataPath=%ProgramData%\FRo Mods\Engine', 'RegistryKey=HKEY_LOCAL_MACHINE\SOFTWARE\FRo Mods\Engine'))

        # The mod runtime: the shim loads the engine by its FRo name
        foreach ($arch in '32', '64', 'arm64') {
            $u = Join-Path $up "ModsRuntime\$arch"
            if (-not (Test-Path $u)) { continue }
            $d = Join-Path $L "ModsRuntime\$arch"
            New-Item -ItemType Directory -Force -Path $d | Out-Null
            Copy-Item (Join-Path $u '*.whl') $d
            Copy-Item (Join-Path $u 'windhawk-mod-shim.dll') (Join-Path $d 'FRoMods-Shim.dll')
            Edit-Binary (Join-Path $d 'FRoMods-Shim.dll') @(, @('windhawk.dll', 'FRo-Mods.dll', 'ascii'))
        }
        [IO.File]::WriteAllLines((Join-Path $L 'FRoMods.ini'), @(
            '[Storage]', 'Portable=0', "EnginePath=Engine\$ver", 'CompilerPath=Compiler',
            'AppDataPath=%ProgramData%\FRo Mods', 'RegistryKey=HKEY_LOCAL_MACHINE\SOFTWARE\FRo Mods'))
        Set-Content -Path (Join-Path $L 'version.txt') -Value $ver -Encoding ASCII
    }
}
Get-ChildItem $Dest -Recurse -File | Select-Object @{ n = 'File'; e = { $_.FullName.Substring($Dest.Length + 1) } }, Length |
    Format-Table -AutoSize | Out-String -Width 200 | Write-Host
