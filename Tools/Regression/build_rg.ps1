<#
.SYNOPSIS
  Builds the regression build: every @ignore removed from the feature files (except the Continue with email known-defects
  rule), built into -Out, then the feature files are put back byte for byte and the normal code is generated again.
.EXAMPLE
  .\Tools\Regression\build_rg.ps1 -Out artifacts\build_rg_L
#>
param([Parameter(Mandatory)][string]$Out)
$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path "$PSScriptRoot\..\..")
$files = Get-ChildItem Features -Recurse -Filter *.feature
$backup = @{}
foreach ($f in $files) { $backup[$f.FullName] = [IO.File]::ReadAllBytes($f.FullName) }
try {
    foreach ($f in $files) {
        $t = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8)
        $nl = if ($t.Contains("`r`n")) { "`r`n" } else { "`n" }
        $lines = $t -split "\r?\n"
        $changed = $false
        for ($i = 0; $i -lt $lines.Count; $i++) {
            $l = $lines[$i]
            # Continue with email known defects stay ignored: each registers a Facebook-only account that is never deleted.
            if ($l -match '^\s*@' -and $l -match '(^|\s)@ignore(\s|$)' -and $l -notmatch '@continue_with_email @known_defects') {
                $lines[$i] = ($l -replace '(^|\s)@ignore(?=\s|$)', '$1').TrimEnd()
                $changed = $true
            }
        }
        if ($changed) { [IO.File]::WriteAllText($f.FullName, ($lines -join $nl), (New-Object Text.UTF8Encoding($false))) }
    }
    dotnet build --nologo -v q -o $Out
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    $left = (Select-String -Path Features\*.feature.cs, Features\*\*.feature.cs -Pattern 'NUnit.Framework.IgnoreAttribute').Count
    Write-Host "Regression build in $Out ($left ignored scenarios left: the Continue with email known defects)"
}
finally {
    foreach ($k in $backup.Keys) { [IO.File]::WriteAllBytes($k, $backup[$k]) }
    dotnet build --nologo -v q | Out-Null
}
