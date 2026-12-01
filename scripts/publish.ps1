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
    $file = $files[0]
    [pscustomobject]@{
        Path = $file.FullName
        Bytes = $file.Length
        SHA256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
    } | Format-List
} finally {
    Pop-Location
}
