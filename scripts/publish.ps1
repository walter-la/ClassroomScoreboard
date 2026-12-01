$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/dotnet.ps1"
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $output = Join-Path (Get-Location) 'artifacts/publish'
    & $dotnet publish src/ClassroomScoreboard -c Release -r win-x64 --self-contained true -o $output -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE) { throw "Publish failed: $LASTEXITCODE" }
    $files = @(Get-ChildItem -LiteralPath $output -Force)
    if ($files.Count -ne 1 -or $files[0].Name -ne 'ClassroomScoreboard.exe') {
        throw 'Publish directory must contain exactly ClassroomScoreboard.exe.'
    }
    $files[0] | Select-Object Name, Length
    Get-FileHash -LiteralPath $files[0].FullName -Algorithm SHA256
} finally {
    Pop-Location
}
