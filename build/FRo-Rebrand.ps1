<#
  FRo Rebrand, by F4RIS
  =====================
  Puts the FRo changes on the newest code of an app's original repository.

  1. The FRo patch goes on the commit it was made on (always fits), as a commit.
  2. The original's newest commit is merged in.
  3. Where the original changed the same lines as the patch, its new lines are taken
     and the FRo names are put in them with the app's rules (rebrand\<App>.json).
     A picture both changed keeps the FRo one; a file the original removed goes.
  4. The language files are swept for names the original added since.

  Everything it decided is written to the report, so a person can look at it before
  the build is published.

    pwsh build/FRo-Rebrand.ps1 -App Mods -Dir _src\Mods -Pin <commit> -Patch patches\fro-mods-full.patch -Report out\Mods-report.md
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('TManager', 'Files', 'Photos', 'Notes', 'Player', 'Mods')]
    [string]$App,
    [Parameter(Mandatory = $true)][string]$Dir,     # a clone of the original, with its history
    [Parameter(Mandatory = $true)][string]$Pin,     # the commit the patch was made on
    [Parameter(Mandatory = $true)][string]$Patch,
    [string]$Upstream = 'origin/HEAD',              # what to merge: the original's default branch
    [string]$Report
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$cfg = Get-Content (Join-Path $Root "rebrand\$App.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$lines = New-Object System.Collections.Generic.List[string]
function Note([string]$m) { $lines.Add($m); Write-Host $m }

function Invoke-Git {
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try { $out = & git -C $Dir -c core.autocrlf=false -c core.quotepath=false -c merge.conflictstyle=merge -c user.name=F4RIS -c user.email=fro@f4ris.invalid @args 2>&1 }
    finally { $ErrorActionPreference = $old }
    $script:GitExit = $LASTEXITCODE
    return @($out | ForEach-Object { "$_" })
}

# ------------------------------------------------------------------ the rules
# A rule is a whole token: not part of a longer name (WindhawkMod, argus_core, the
# argus:: of a module), and not a link (windhawk://)
$map = @{}
foreach ($r in $cfg.rules) { $map[$r[0]] = $r[1] }
$alt = ($cfg.rules | ForEach-Object { [regex]::Escape($_[0]) }) -join '|'
$tokenRx = if ($alt) {
    [regex]::new('(?<=^|[^A-Za-z0-9_.\-]|\\[nrt])(?:' + $alt + ')(?![A-Za-z0-9_\-]|\.[A-Za-z0-9_]|://)', 'Compiled')
} else { $null }
# lines that keep the original's name: its copyright and license notices, links to it,
# and notes to translators (<comment> of a .resw), which nobody sees in the app
$keepRx = [regex]::new('copyright|©|licen[cs]e|https?://|<comment>', 'IgnoreCase')

function Convert-FRo([string]$Text) {
    if (-not $tokenRx) { return $Text }
    $parts = [regex]::Split($Text, '(\r?\n)')
    for ($i = 0; $i -lt $parts.Count; $i += 2) {
        if ($parts[$i] -and -not $keepRx.IsMatch($parts[$i])) {
            $parts[$i] = $tokenRx.Replace($parts[$i], { param($m) $map[$m.Value] })
        }
    }
    return -join $parts
}

# files keep their encoding (rsrc.rc is UTF-16) and their BOM
function Read-Text([string]$Path) {
    $b = [IO.File]::ReadAllBytes($Path)
    if ($b.Length -ge 2 -and $b[0] -eq 0xFF -and $b[1] -eq 0xFE) { $e = New-Object Text.UnicodeEncoding($false, $true) }
    elseif ($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF) { $e = New-Object Text.UTF8Encoding($true) }
    else { $e = New-Object Text.UTF8Encoding($false) }
    $skip = $e.GetPreamble().Length
    return @{ Text = $e.GetString($b, $skip, $b.Length - $skip); Encoding = $e }
}
function Write-Text([string]$Path, [string]$Text, $Encoding) {
    $pre = $Encoding.GetPreamble(); $body = $Encoding.GetBytes($Text)
    $all = New-Object byte[] ($pre.Length + $body.Length)
    [Array]::Copy($pre, $all, $pre.Length); [Array]::Copy($body, 0, $all, $pre.Length, $body.Length)
    [IO.File]::WriteAllBytes($Path, $all)
}

# ------------------------------------------------------------------ 1. the patch, as a commit
Invoke-Git checkout -q -f -B fro $Pin | Out-Null
if ($GitExit) { throw "commit $Pin not found" }
$out = Invoke-Git apply --binary --whitespace=nowarn (Resolve-Path $Patch).Path
if ($GitExit) { throw "the patch does not apply on $Pin`n$($out -join "`n")" }
Invoke-Git add -A | Out-Null
Invoke-Git commit -q --no-verify -m 'FRo changes' | Out-Null

# ------------------------------------------------------------------ 2. the original's newest code
$head = @(Invoke-Git rev-parse $Upstream)[0]
$count = @(Invoke-Git rev-list --count "$Pin..$head")[0]
Note "## $App"
Note ''
Note "Original: $(@(Invoke-Git remote get-url origin)[0]) at ``$head`` ($count commits newer than the FRo patch)."
$out = Invoke-Git merge --no-edit --no-ff -m "Original $head" $head
$merged = ($GitExit -eq 0)

# ------------------------------------------------------------------ 3. where both changed the same lines
$resolved = New-Object System.Collections.Generic.List[string]
if (-not $merged) {
    # each path with a conflict, and which sides still have it (stage 2: FRo, stage 3: the original)
    $stages = @{}
    foreach ($l in Invoke-Git ls-files -u) {
        if ($l -match '^\d+ [0-9a-f]+ (\d)\t(.+)$') {
            if (-not $stages.ContainsKey($Matches[2])) { $stages[$Matches[2]] = @() }
            $stages[$Matches[2]] += [int]$Matches[1]
        }
    }
    $blockRx = [regex]::new('(?ms)^<<<<<<< [^\r\n]*\r?\n(.*?)^=======\r?\n(.*?)^>>>>>>> [^\r\n]*(\r?\n|\z)')
    foreach ($path in $stages.Keys) {
        $st = $stages[$path]
        $code = if (($st -contains 2) -and ($st -contains 3)) { 'UU' } elseif ($st -contains 2) { 'UD' } elseif ($st -contains 3) { 'DU' } else { 'DD' }
        $full = Join-Path $Dir $path
        switch ($code) {
            'UD' { Invoke-Git rm -q -- $path | Out-Null; $resolved.Add("``$path``: removed by the original, removed") }
            'DU' { Invoke-Git rm -q -- $path | Out-Null; $resolved.Add("``$path``: removed by FRo, stays removed") }
            'DD' { Invoke-Git rm -q -- $path | Out-Null }
            default {
                $t = if (Test-Path $full) { Read-Text $full } else { $null }
                if ($t -and $blockRx.IsMatch($t.Text)) {
                    # the original's lines, with the FRo names
                    $n = 0
                    $new = $blockRx.Replace($t.Text, { param($m) $script:n++; Convert-FRo $m.Groups[2].Value })
                    Write-Text $full $new $t.Encoding
                    Invoke-Git add -- $path | Out-Null
                    $resolved.Add("``$path``: $n place(s) changed by both: the original's new lines, with FRo names")
                } else {
                    # a picture or other binary file: the FRo one
                    Invoke-Git checkout -q --ours -- $path | Out-Null
                    Invoke-Git add -- $path | Out-Null
                    $resolved.Add("``$path``: changed by both, the FRo version kept")
                }
            }
        }
    }
    $left = Invoke-Git diff --name-only --diff-filter=U
    if ($left | Where-Object { $_ }) { throw "not resolved: $($left -join ', ')" }
    Invoke-Git commit -q --no-verify --no-edit | Out-Null
    if ($GitExit) { throw 'the merge could not be committed' }
}
if ($resolved.Count) {
    Note ''
    Note "Changed by both the original and FRo ($($resolved.Count)): look at these before publishing."
    foreach ($r in $resolved) { Note "- $r" }
} else {
    Note ''
    Note 'The FRo changes fit the new code with no overlap.'
}

# ------------------------------------------------------------------ 4. names the original added since
$swept = New-Object System.Collections.Generic.List[string]
foreach ($glob in $cfg.sweep) {
    $files = Invoke-Git ls-files -- ":(glob)$glob"
    foreach ($f in $files | Where-Object { $_ }) {
        $full = Join-Path $Dir $f
        if (-not (Test-Path $full)) { continue }
        $t = Read-Text $full
        $new = Convert-FRo $t.Text
        if ($new -ne $t.Text) { Write-Text $full $new $t.Encoding; $swept.Add($f) }
    }
}

# In the code, only the lines the original wrote after the FRo patch: an old name the
# patch left on purpose (ImageGlass's .Replace("ImageGlass.exe", ...)) is an old line.
# New code that names argus.exe or dev.argus.taskmanager gets the FRo names, as the
# rest of the app has them.
$codeFiles = New-Object System.Collections.Generic.List[string]
$skipRx = [regex]::new('^(\.github/|vendor/|node_modules/)|\.(md|txt)$|(^|/)(LICENSE|CHANGELOG|NOTICE)[^/]*$', 'IgnoreCase')
foreach ($l in Invoke-Git diff --numstat --diff-filter=AM $Pin $head) {
    $p = $l -split "`t", 3
    if ($p.Count -lt 3 -or $p[0] -eq '-' -or $skipRx.IsMatch($p[2])) { continue }   # '-': a binary file
    $f = $p[2]
    if ($swept -contains $f -or @($cfg.sweep | Where-Object { $f -like ($_ -replace '\*\*/', '*') }).Count) { continue }
    $full = Join-Path $Dir $f
    if (-not (Test-Path $full)) { continue }
    $added = New-Object 'System.Collections.Generic.HashSet[string]'
    foreach ($d in Invoke-Git diff -U0 --no-color $Pin $head -- $f) {
        if ($d.StartsWith('+') -and -not $d.StartsWith('+++')) { [void]$added.Add($d.Substring(1).TrimEnd("`r")) }
    }
    if (-not $added.Count) { continue }
    $t = Read-Text $full
    $parts = [regex]::Split($t.Text, '(\r?\n)')
    $changed = $false
    for ($i = 0; $i -lt $parts.Count; $i += 2) {
        if ($added.Contains($parts[$i])) {
            $c = Convert-FRo $parts[$i]
            if ($c -ne $parts[$i]) { $parts[$i] = $c; $changed = $true }
        }
    }
    if ($changed) { Write-Text $full (-join $parts) $t.Encoding; $codeFiles.Add($f) }
}
if ($codeFiles.Count) {
    Note ''
    Note "FRo names put in new code of the original in $($codeFiles.Count) file(s):"
    foreach ($f in $codeFiles | Select-Object -First 30) { Note "- ``$f``" }
}
if ($swept.Count -or $codeFiles.Count) {
    Invoke-Git add -A | Out-Null
    Invoke-Git commit -q --no-verify -m 'FRo names in new texts of the original' | Out-Null
}
if ($swept.Count) {
    Note ''
    Note "New texts of the original given FRo names in $($swept.Count) language file(s):"
    foreach ($f in $swept | Select-Object -First 30) { Note "- ``$f``" }
}

# FRo lines of the patch no longer anywhere in the code: where both changed the same lines the
# original's were taken, and code the original moved to another file comes without the FRo changes.
# Most are comments the original reworded; one that is code is a FRo change lost: a person looks
$have = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($l in Invoke-Git grep -h -I -F -e FRo -e F4RIS -- .) { [void]$have.Add($l.Trim()) }
$lost = New-Object System.Collections.Generic.List[string]
$file = $null
foreach ($l in [IO.File]::ReadLines((Resolve-Path $Patch).Path)) {
    if ($l.StartsWith('+++ ')) { $file = $l.Substring(4) -replace '^b/', ''; continue }
    if (-not $l.StartsWith('+') -or -not $file -or $file -match '\.(md|txt)$' -or $file -match '(^|/)locales?/') { continue }
    $s = $l.Substring(1).Trim()
    if ($s.Length -gt 12 -and $s -cmatch 'FRo|F4RIS' -and -not $have.Contains($s) -and (Test-Path (Join-Path $Dir $file))) { $lost.Add("``$file``: $s") }
}
if ($lost.Count) {
    Note ''
    Note "FRo lines of the patch not found after the merge ($($lost.Count)): reworded comments, or FRo changes lost. Look at each before publishing (first 40):"
    foreach ($l in $lost | Select-Object -First 40) { Note "- $($l.Substring(0, [Math]::Min(200, $l.Length)))" }
}

# a name of the original left in a language file, for a person to look at
$leftNames = New-Object System.Collections.Generic.List[string]
$oldRx = [regex]::new('(?<![A-Za-z0-9_])(?:' + $cfg.old + ')(?![A-Za-z0-9_])', 'IgnoreCase')
foreach ($glob in $cfg.sweep) {
    foreach ($f in (Invoke-Git ls-files -- ":(glob)$glob") | Where-Object { $_ }) {
        $t = (Read-Text (Join-Path $Dir $f)).Text
        foreach ($l in $t -split "`n") {
            if ($oldRx.IsMatch($l) -and -not $keepRx.IsMatch($l)) { $leftNames.Add("``$f``: $($l.Trim())") }
        }
    }
}
if ($leftNames.Count) {
    Note ''
    Note "The original's name still in $($leftNames.Count) text line(s) (first 10):"
    foreach ($l in $leftNames | Select-Object -First 10) { Note "- $($l.Substring(0, [Math]::Min(160, $l.Length)))" }
}
Note ''

if ($Report) {
    New-Item -ItemType Directory -Force -Path (Split-Path $Report -Parent) | Out-Null
    [IO.File]::WriteAllLines($Report, $lines, (New-Object Text.UTF8Encoding $false))
}
if ($env:GITHUB_STEP_SUMMARY) { Add-Content -Path $env:GITHUB_STEP_SUMMARY -Value ($lines -join "`n") -Encoding UTF8 }
