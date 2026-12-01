param([switch]$Ui)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/dotnet.ps1"
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & $dotnet test tests/ClassroomScoreboard.Tests -c Release --logger 'trx;LogFileName=core.trx' --results-directory artifacts/test-results
    if ($LASTEXITCODE) { throw "Tests failed: $LASTEXITCODE" }
    if ($Ui) {
        & "$PSScriptRoot/ui-test.ps1"
    }
} finally {
    Pop-Location
}
