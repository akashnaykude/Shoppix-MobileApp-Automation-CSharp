# Manage Shoppix tool, e.g.  .\Tools\manage-shoppix.ps1 assign-survey   (see: .\Tools\manage-shoppix.ps1 help)
$project = Join-Path $PSScriptRoot 'ManageShoppix\ManageShoppix.csproj'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    dotnet run --project $project --verbosity quiet -- @args
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
