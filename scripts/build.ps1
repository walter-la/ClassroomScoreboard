$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/dotnet.ps1"
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & $dotnet build ClassroomScoreboard.sln -c Release
    if ($LASTEXITCODE) { throw "Build failed: $LASTEXITCODE" }
} finally {
    Pop-Location
}
