<#
Keeps artifacts\ small without losing work (agreed with the user 31/12/2026).

Default is a DRY RUN: it only lists what it would do. Nothing changes without -Apply.
With -Apply everything removed goes to the Windows Recycle Bin (restore from there); nothing is deleted for good.

Touches only artifacts\ and only these three kinds, older than -Days (default 2):
  1. build_* folders (build output; every run script builds them again). build_sanity* are kept (sanity_report.py reads them).
  2. Old reports: *.html / *.pdf in artifacts\runs, artifacts\sanity, artifacts\reports.
  3. Old *_appium.log in artifacts\runs: zipped (<name>_appium.log.zip), the zip checked by SHA256 against the original,
     and only then the original goes to the Recycle Bin.
Never touched: state, figma, discovery, screenshots, apk, test logs, .trx, .json, videos, .md, anything newer than -Days,
and every artifacts path named in Docs, .github, Tools (incl. Tools\Cleanup\keep.md) or README (evidence).
It stops when a test run (testhost / dotnet test) is active.

Usage:
  .\Tools\Cleanup\clean_artifacts.ps1               # dry run: list + sizes (artifacts\cleanup_dryrun.csv)
  .\Tools\Cleanup\clean_artifacts.ps1 -Apply        # do it (Recycle Bin), log in artifacts\cleanup_applied.csv
  .\Tools\Cleanup\clean_artifacts.ps1 -Days 7
  .\Tools\Cleanup\clean_artifacts.ps1 -SizeCheck    # only a one-line warning when artifacts\ is over -WarnGB (used by the run scripts)
#>
param(
    [int]$Days = 2,
    [switch]$Apply,
    [switch]$SizeCheck,
    [double]$WarnGB = 7
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$art = Join-Path $root 'artifacts'

function Get-FolderBytes([string]$path) {
    $sum = [long]0
    foreach ($f in ([IO.DirectoryInfo]$path).EnumerateFiles('*', [IO.SearchOption]::AllDirectories)) { $sum += $f.Length }
    $sum
}

if ($SizeCheck) {
    try {
        $gb = (Get-FolderBytes $art) / 1GB
        if ($gb -gt $WarnGB) {
            Write-Host ("`nartifacts\ is {0:N1} GB (over {1} GB): run .\Tools\Cleanup\clean_artifacts.ps1 (dry run first)" -f $gb, $WarnGB) -ForegroundColor Yellow
        }
    } catch { }
    return
}

$running = @(Get-CimInstance Win32_Process | Where-Object {
    $_.Name -like 'testhost*' -or ($_.Name -eq 'dotnet.exe' -and $_.CommandLine -match '\stest(\s|$)')
})
if ($running.Count) {
    Write-Host "A test run is active (PID $($running.ProcessId -join ', ')). Run the cleanup after it ends." -ForegroundColor Red
    exit 1
}

$cut = (Get-Date).AddDays(-$Days)

# Evidence named anywhere in the repository's notes and tools is never touched.
$protected = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
$sources = @(Get-ChildItem (Join-Path $root 'Docs'), (Join-Path $root '.github'), (Join-Path $root 'Tools') -Recurse -File -Include *.md, *.ps1, *.py -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' })
$readme = Join-Path $root 'README.md'; if (Test-Path $readme) { $sources += Get-Item $readme }
foreach ($s in $sources) {
    foreach ($m in [regex]::Matches([IO.File]::ReadAllText($s.FullName), 'artifacts[\\/](runs|screenshots|discovery|sanity|reports|build_\w+)[\\/][\w\.\-]+')) {
        [void]$protected.Add(($m.Value -replace '/', '\').TrimEnd('.'))
    }
}
function Test-Protected([string]$full) {
    $rel = $full.Substring($root.Length + 1)
    foreach ($p in $protected) { if ($rel -like "$p*" -or $p -like "$rel\*") { return $true } }
    $false
}

$plan = New-Object System.Collections.Generic.List[object]
foreach ($d in Get-ChildItem $art -Directory -Filter 'build_*') {
    if ($d.Name -like 'build_sanity*' -or (Test-Protected $d.FullName)) { continue }
    $files = @(Get-ChildItem $d.FullName -Recurse -File -ErrorAction SilentlyContinue)
    # DLL / runtime dates come from NuGet packages; the run's own files tell when the folder was last used.
    $own = $files | Where-Object { $_.Extension -ne '.dll' -and $_.FullName -notmatch '\\(\.playwright|runtimes)\\' }
    $last = ($own | Sort-Object LastWriteTime -Descending | Select-Object -First 1).LastWriteTime
    if (-not $last -or $last -ge $cut) { continue }
    $plan.Add([pscustomobject]@{ Action = 'RECYCLE-BUILD'; Path = $d.FullName; MB = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 1) })
}
foreach ($sub in 'runs', 'sanity', 'reports') {
    $dir = Join-Path $art $sub; if (-not (Test-Path $dir)) { continue }
    foreach ($f in Get-ChildItem $dir -Recurse -File -Include *.html, *.pdf) {
        if ($f.LastWriteTime -ge $cut -or (Test-Protected $f.FullName)) { continue }
        $plan.Add([pscustomobject]@{ Action = 'RECYCLE-REPORT'; Path = $f.FullName; MB = [math]::Round($f.Length / 1MB, 2) })
    }
}
$runs = Join-Path $art 'runs'
if (Test-Path $runs) {
    foreach ($f in Get-ChildItem $runs -File -Filter '*_appium.log') {
        if ($f.LastWriteTime -ge $cut -or (Test-Protected $f.FullName) -or (Test-Path -LiteralPath "$($f.FullName).zip")) { continue }
        $plan.Add([pscustomobject]@{ Action = 'ZIP-APPIUM-LOG'; Path = $f.FullName; MB = [math]::Round($f.Length / 1MB, 2) })
    }
}

$before = Get-FolderBytes $art
Write-Host ("artifacts\ now {0:N2} GB; items older than {1} days ({2:dd-MMM-yyyy HH:mm}); protected evidence paths: {3}" -f ($before / 1GB), $Days, $cut, $protected.Count)
$plan | Group-Object Action | ForEach-Object {
    [pscustomobject]@{ Action = $_.Name; Items = $_.Count; GB = [math]::Round(($_.Group | Measure-Object MB -Sum).Sum / 1024, 2) }
} | Format-Table -AutoSize | Out-Host

if (-not $Apply) {
    $plan | Export-Csv (Join-Path $art 'cleanup_dryrun.csv') -NoTypeInformation -Encoding UTF8
    Write-Host "DRY RUN: nothing changed. Full list: artifacts\cleanup_dryrun.csv. Apply with -Apply (Recycle Bin)."
    return
}

Add-Type -AssemblyName Microsoft.VisualBasic
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$vb = [Microsoft.VisualBasic.FileIO.FileSystem]
$ui = [Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs
$bin = [Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin
$sha = [Security.Cryptography.SHA256]::Create()
function Get-StreamSha($stream) { [BitConverter]::ToString($sha.ComputeHash($stream)) }

$log = New-Object System.Collections.Generic.List[object]
foreach ($item in $plan) {
    $p = $item.Path
    try {
        if (-not $p.StartsWith("$art\", [StringComparison]::OrdinalIgnoreCase)) { throw 'outside artifacts' }
        switch ($item.Action) {
            'RECYCLE-BUILD' { $vb::DeleteDirectory($p, $ui, $bin) }
            'RECYCLE-REPORT' { $vb::DeleteFile($p, $ui, $bin) }
            'ZIP-APPIUM-LOG' {
                $f = Get-Item -LiteralPath $p
                $zip = "$p.zip"
                $za = [IO.Compression.ZipFile]::Open($zip, 'Create')
                try { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($za, $p, $f.Name, 'Optimal') } finally { $za.Dispose() }
                $za = [IO.Compression.ZipFile]::OpenRead($zip)
                try { $e = $za.Entries[0]; $len = $e.Length; $s = $e.Open(); try { $zipSha = Get-StreamSha $s } finally { $s.Dispose() } } finally { $za.Dispose() }
                $s = [IO.File]::OpenRead($p); try { $origSha = Get-StreamSha $s } finally { $s.Dispose() }
                if ($zipSha -ne $origSha -or $len -ne $f.Length) { Remove-Item -LiteralPath $zip; throw 'zip check failed, original kept' }
                (Get-Item -LiteralPath $zip).LastWriteTime = $f.LastWriteTime
                $vb::DeleteFile($p, $ui, $bin)
            }
        }
        $log.Add([pscustomobject]@{ Action = $item.Action; Path = $p; Result = 'OK' })
    } catch {
        $log.Add([pscustomobject]@{ Action = $item.Action; Path = $p; Result = "SKIPPED: $($_.Exception.Message)" })
    }
}
$log | Export-Csv (Join-Path $art 'cleanup_applied.csv') -NoTypeInformation -Encoding UTF8
$log | Group-Object Action, { if ($_.Result -eq 'OK') { 'OK' } else { 'SKIPPED' } } | Select-Object Count, Name | Format-Table -AutoSize | Out-Host
$after = Get-FolderBytes $art
Write-Host ("artifacts\ {0:N2} GB -> {1:N2} GB. Removed items are in the Recycle Bin (log: artifacts\cleanup_applied.csv)." -f ($before / 1GB), ($after / 1GB))
