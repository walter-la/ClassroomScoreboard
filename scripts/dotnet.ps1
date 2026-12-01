$localSdk = Join-Path $PSScriptRoot '../.dotnet/dotnet.exe'
$script:dotnet = if (Test-Path $localSdk) { (Resolve-Path $localSdk).Path } else { 'dotnet' }

if ((Test-Path $localSdk) -and !$env:DOTNET_CLI_HOME) {
    $env:DOTNET_CLI_HOME = Split-Path $dotnet -Parent
}