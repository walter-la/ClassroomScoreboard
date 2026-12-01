$localSdk = Join-Path $PSScriptRoot '../.dotnet/dotnet.exe'
$script:dotnet = if (Test-Path $localSdk) { (Resolve-Path $localSdk).Path } else { 'dotnet' }
