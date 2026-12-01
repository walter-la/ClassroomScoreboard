$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/dotnet.ps1"
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $exe = (Resolve-Path artifacts/publish/ClassroomScoreboard.exe).Path
    $evidence = (New-Item -ItemType Directory -Force artifacts/ui).FullName
    & $dotnet run --project tests/ClassroomScoreboard.UITests -c Release -- $exe $evidence
    if ($LASTEXITCODE) { throw "UI tests failed: $LASTEXITCODE" }
} finally {
    Pop-Location
}
