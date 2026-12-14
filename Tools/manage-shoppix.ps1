# Manage Shoppix tool, e.g.  .\Tools\manage-shoppix.ps1 assign-survey   (see: .\Tools\manage-shoppix.ps1 help)
# Builds only when a source file is newer than the exe (saves ~2 s of `dotnet run` per call).
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $PSScriptRoot 'ManageShoppix\ManageShoppix.csproj'
$exe = Join-Path $PSScriptRoot 'ManageShoppix\bin\Debug\net10.0\manage-shoppix.exe'
$dll = [IO.Path]::ChangeExtension($exe, '.dll')
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot 'ManageShoppix') -File -Recurse -Include *.cs, *.csproj |
        Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }) +
    @(Get-ChildItem (Join-Path $root 'Src\ManageShoppix') -File -Filter *.cs)
if (-not (Test-Path $dll) -or ($sources | Where-Object { $_.LastWriteTimeUtc -gt (Get-Item $dll).LastWriteTimeUtc })) {
    dotnet build $project --verbosity quiet --nologo | Out-Host
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Push-Location $root
try {
    # PowerShell turns unquoted a,b into an array; give the tool the comma list it expects.
    $toolArgs = @($args | ForEach-Object { if ($_ -is [array]) { $_ -join ',' } else { $_ } })
    & $exe @toolArgs
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
